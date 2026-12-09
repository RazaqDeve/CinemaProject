using System.Data;
using BookingService.Context;
using BookingService.DTOs.Booking;
using BookingService.DTOs.ShowtimeSeat;
using BookingService.Entities.Entity;
using BookingService.Entities.Enum;
using BookingService.Services.Interfaces;
using Microsoft.EntityFrameworkCore;
using PaymentService.Dtos;

namespace BookingService.Services.Serivce
{
    public class BokingService : IBookingService
    {
        private readonly BookingDbContext _context;
        private readonly ICatalogClient _catalogClient;
        private readonly ILogger<BokingService> _logger;
        private static readonly TimeSpan SeatLockDuration = TimeSpan.FromMinutes(10);

        public BokingService(
            BookingDbContext context,
            ICatalogClient catalogClient,
            ILogger<BokingService> logger
        )
        {
            _context = context;
            _catalogClient = catalogClient;
            _logger = logger;
        }

        public async Task<BookingDto> CreateAsync(
            Guid userId,
            CreateBookingDto dto,
            CancellationToken cancellationToken = default
        )
        {
            if (userId == Guid.Empty)
                throw new ArgumentException("Invalid UserId.");

            if (dto.SeatIds == null || dto.SeatIds.Count == 0)
                throw new ArgumentException("At least one seat must be selected.");

            if (dto.SeatIds.Any(id => id == Guid.Empty))
                throw new ArgumentException("Invalid SeatId.");

            if (dto.SeatIds.Distinct().Count() != dto.SeatIds.Count)
                throw new ArgumentException("Duplicate seats are not allowed.");

            var showtime = await _catalogClient.GetShowtimeByIdAsync(
                dto.ShowtimeId,
                cancellationToken
            );

            if (showtime == null)
                throw new KeyNotFoundException("Showtime not found.");

            // 2. Validate selected seats against the Showtime hall
            foreach (var seatId in dto.SeatIds)
            {
                var seat = await _catalogClient.GetSeatByIdAsync(seatId, cancellationToken);

                if (seat == null)
                    throw new KeyNotFoundException($"Seat {seatId} not found.");

                var row = await _catalogClient.GetRowByIdAsync(seat.RowId, cancellationToken);

                if (row == null)
                    throw new KeyNotFoundException($"Row for seat {seatId} not found.");

                if (row.HallId != showtime.HallId)
                    throw new InvalidOperationException(
                        $"Seat {seatId} does not belong to this show's hall."
                    );
            }

            var now = DateTime.UtcNow;
            var bookingId = Guid.NewGuid();

            // 3. Start database transaction
            await using var transaction = await _context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken
            );

            try
            {
                // Release expired temporary reservations
                await ReleaseExpiredHoldsAsync(dto.ShowtimeId, dto.SeatIds, now, cancellationToken);

                // 4. Get existing ShowtimeSeat records
                var seatStates = await _context
                    .ShowtimeSeats.Where(s =>
                        s.ShowtimeId == dto.ShowtimeId && dto.SeatIds.Contains(s.SeatId)
                    )
                    .ToListAsync(cancellationToken);

                // 5. Check seat availability
                foreach (var seatId in dto.SeatIds)
                {
                    var seatState = seatStates.FirstOrDefault(s => s.SeatId == seatId);

                    if (seatState != null && seatState.Status != SeatStatus.Available)
                    {
                        throw new InvalidOperationException($"Seat {seatId} is not available.");
                    }
                }

                // 6. Create Booking
                var booking = new Booking
                {
                    Id = bookingId,
                    UserId = userId,
                    ShowtimeId = dto.ShowtimeId,
                    TotalPrice = showtime.Price * dto.SeatIds.Count,
                    Status = BookingStatus.Pending,
                    CreatedAt = now,
                    BookingSeats = new List<BookingSeat>(),
                };

                // 7. Create BookingSeat records
                foreach (var seatId in dto.SeatIds)
                {
                    booking.BookingSeats.Add(
                        new BookingSeat
                        {
                            Id = Guid.NewGuid(),
                            BookingId = bookingId,
                            SeatId = seatId,
                            Price = showtime.Price,
                            Booking = booking,
                        }
                    );
                }
                // 8. Lock selected seats
                foreach (var seatId in dto.SeatIds)
                {
                    var seatState = seatStates.FirstOrDefault(s => s.SeatId == seatId);

                    if (seatState == null)
                    {
                        seatState = new ShowtimeSeat
                        {
                            Id = Guid.NewGuid(),
                            ShowtimeId = dto.ShowtimeId,
                            SeatId = seatId,
                        };

                        _context.ShowtimeSeats.Add(seatState);
                    }

                    seatState.Status = SeatStatus.Selecting;
                    seatState.BookingId = bookingId;
                    seatState.LockedUntil = now.Add(SeatLockDuration);
                    seatState.Booking = booking;
                }

                // 9. Save changes
                _context.Bookings.Add(booking);

                await _context.SaveChangesAsync(cancellationToken);
                await transaction.CommitAsync(cancellationToken);
                return MapToDto(booking);
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                throw;
            }
        }

        public async Task<BookingDto?> GetByIdAsync(
            Guid bookingId,
            CancellationToken cancellationToken = default
        )
        {
            var booking = await _context
                .Bookings.AsNoTracking()
                .Include(b => b.BookingSeats)
                .FirstOrDefaultAsync(b => b.Id == bookingId, cancellationToken);

            return booking == null ? null : MapToDto(booking);
        }

        public async Task<List<BookingDto>> GetByUserIdAsync(
            Guid userId,
            CancellationToken cancellationToken = default
        )
        {
            var booking = await _context
                .Bookings.AsNoTracking()
                .Include(b => b.BookingSeats)
                .Where(b => b.UserId == userId)
                .OrderByDescending(b => b.CreatedAt)
                .ToListAsync(cancellationToken);

            return booking.Select(MapToDto).ToList();
        }

        public async Task<List<ShowtimeSeatDto>> GetSeatsByShowtimeAsync(
            Guid showtimeId,
            CancellationToken cancellationToken = default
        )
        {
            return await _context
                .ShowtimeSeats.AsNoTracking()
                .Where(s => s.ShowtimeId == showtimeId)
                .Select(s => new ShowtimeSeatDto { SeatId = s.SeatId, Status = s.Status })
                .ToListAsync(cancellationToken);
        }

        public async Task<bool> CancelAsync(
            Guid bookingId,
            Guid userId,
            CancellationToken cancellationToken = default
        )
        {
            await using var transaction = await _context.Database.BeginTransactionAsync(
                cancellationToken
            );

            var booking = await _context.Bookings.FirstOrDefaultAsync(
                b => b.Id == bookingId && b.UserId == userId,
                cancellationToken
            );

            if (booking == null || booking.Status != BookingStatus.Pending)
            {
                await transaction.RollbackAsync(cancellationToken);
                return false;
            }

            booking.Status = BookingStatus.Cancelled;

            var seats = await _context
                .ShowtimeSeats.Where(s => s.BookingId == bookingId)
                .ToListAsync(cancellationToken);

            foreach (var seat in seats)
            {
                if (seat.Status == SeatStatus.Selecting)
                {
                    seat.Status = SeatStatus.Available;
                    seat.BookingId = null;
                    seat.LockedUntil = null;
                    seat.Booking = null;
                }
            }

            await _context.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            return true;
        }

        // Release expired seat holds
        private async Task ReleaseExpiredHoldsAsync(
            Guid showtimeId,
            List<Guid> seatIds,
            DateTime now,
            CancellationToken cancellationToken
        )
        {
            var expiredSeats = await _context
                .ShowtimeSeats.Where(s =>
                    s.ShowtimeId == showtimeId
                    && seatIds.Contains(s.SeatId)
                    && s.Status == SeatStatus.Selecting
                    && s.LockedUntil != null
                    && s.LockedUntil <= now
                )
                .ToListAsync(cancellationToken);

            var expiredBookingIds = expiredSeats
                .Where(s => s.BookingId.HasValue)
                .Select(s => s.BookingId!.Value)
                .Distinct()
                .ToList();

            if (expiredBookingIds.Count > 0)
            {
                var expiredBookings = await _context
                    .Bookings.Where(b =>
                        expiredBookingIds.Contains(b.Id) && b.Status == BookingStatus.Pending
                    )
                    .ToListAsync(cancellationToken);

                foreach (var booking in expiredBookings)
                    booking.Status = BookingStatus.Expired;

                var allBookingSeats = await _context
                    .ShowtimeSeats.Where(s =>
                        s.BookingId.HasValue
                        && expiredBookingIds.Contains(s.BookingId.Value)
                        && s.Status == SeatStatus.Selecting
                    )
                    .ToListAsync(cancellationToken);

                foreach (var seat in allBookingSeats)
                {
                    seat.Status = SeatStatus.Available;
                    seat.BookingId = null;
                    seat.LockedUntil = null;
                    seat.Booking = null;
                }
            }

            // Also release expired records that have no BookingId
            foreach (var seat in expiredSeats)
            {
                if (seat.Status == SeatStatus.Selecting && seat.LockedUntil <= now)
                {
                    seat.Status = SeatStatus.Available;
                    seat.BookingId = null;
                    seat.LockedUntil = null;
                    seat.Booking = null;
                }
            }
        }

        public async Task ConfirmPaymentAsync(
            Guid bookingId,
            ConfirmBookingPaymentDto dto,
            CancellationToken cancellationToken = default
        )
        {
            if (bookingId == Guid.Empty)
                throw new ArgumentException("Invalid BookingId.");

            if (dto.PaymentId == Guid.Empty)
                throw new ArgumentException("Invalid PaymentId.");

            if (dto.Amount <= 0)
                throw new ArgumentException("Invalid payment amount.");

            await using var transaction = await _context.Database.BeginTransactionAsync(
                IsolationLevel.Serializable,
                cancellationToken
            );

            try
            {
                // 1. Find booking
                var booking = await _context.Bookings.FirstOrDefaultAsync(
                    b => b.Id == bookingId,
                    cancellationToken
                );

                if (booking == null)
                    throw new KeyNotFoundException("Booking not found.");

                // 2. Handle duplicate confirmation
                if (booking.Status == BookingStatus.Confirmed && booking.PaymentId == dto.PaymentId)
                {
                    await transaction.CommitAsync(cancellationToken);
                    return;
                }

                // 3. Check booking status
                if (booking.Status != BookingStatus.Pending)
                    throw new InvalidOperationException("Booking is not in Pending status.");

                // 4. Verify payment amount
                if (booking.TotalPrice != dto.Amount)
                    throw new InvalidOperationException(
                        "Payment amount does not match booking total."
                    );

                // 5. Get reserved seats
                var seats = await _context
                    .ShowtimeSeats.Where(s => s.BookingId == bookingId)
                    .ToListAsync(cancellationToken);

                // 6. Check all booking seats have valid active locks
                var expectedSeatCount = await _context.BookingSeats.CountAsync(
                    s => s.BookingId == bookingId,
                    cancellationToken
                );

                var now = DateTime.UtcNow;

                if (
                    expectedSeatCount == 0
                    || seats.Count != expectedSeatCount
                    || seats.Any(s =>
                        s.Status != SeatStatus.Selecting
                        || s.LockedUntil == null
                        || s.LockedUntil <= now
                    )
                )
                {
                    throw new InvalidOperationException(
                        "One or more reserved seats are no longer available."
                    );
                }

                // 7. Confirm booking
                booking.Status = BookingStatus.Confirmed;
                booking.PaymentId = dto.PaymentId;

                // 8. Mark seats as purchased
                foreach (var seat in seats)
                {
                    seat.Status = SeatStatus.Purchased;
                    seat.LockedUntil = null;
                }

                // 9. Save changes
                await _context.SaveChangesAsync(cancellationToken);

                await transaction.CommitAsync(cancellationToken);
            }
            catch
            {
                await transaction.RollbackAsync(cancellationToken);
                throw;
            }
        }

        // Map Entity to DTO
        private static BookingDto MapToDto(Booking booking)
        {
            return new BookingDto
            {
                Id = booking.Id,
                UserId = booking.UserId,
                ShowtimeId = booking.ShowtimeId,
                TotalPrice = booking.TotalPrice,
                Status = booking.Status,
                CreatedAt = booking.CreatedAt,

                BookingSeats = booking
                    .BookingSeats.Select(s => new BookingSeatDto
                    {
                        SeatId = s.SeatId,
                        Price = s.Price,
                    })
                    .ToList(),
            };
        }
    }
}
