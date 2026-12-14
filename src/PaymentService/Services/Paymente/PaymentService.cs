using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using PaymentService.Context;
using PaymentService.Dtos;
using PaymentService.Entities.Entity;
using PaymentService.Entities.Enum;
using PaymentService.Services.BookingClient;

namespace PaymentService.Services;

public class PaymentService : IPaymentService
{
    private readonly PaymentDbContext _context;
    private readonly IBookingClient _bookingClient;
    private readonly IZibalGateway _zibalGateway;
    private readonly ZibalOptions _zibalOptions;

    private const int BookingPendingStatus = 1;

    private const string ZibalProvider = "Zibal";

    private const string ZibalPaymentUrl = "https://gateway.zibal.ir/start/";

    public PaymentService(
        PaymentDbContext context,
        IBookingClient bookingClient,
        IZibalGateway zibalGateway,
        IOptions<ZibalOptions> zibalOptions
    )
    {
        _context = context;
        _bookingClient = bookingClient;
        _zibalGateway = zibalGateway;
        _zibalOptions = zibalOptions.Value;
    }

    // 1. Create Payment
    public async Task<CreatePaymentResponseDto> CreatePaymentAsync(Guid userId, CreatePaymentRequestDto dto, CancellationToken cancellationToken = default)
    {
        if (userId == Guid.Empty)
            throw new ArgumentException("Invalid UserId.");

        if (dto.BookingId == Guid.Empty)
            throw new ArgumentException("Invalid BookingId.");

        // Get booking information
        var booking = await _bookingClient.GetBookingInfoAsync(dto.BookingId, cancellationToken);

        if (booking == null)
            throw new KeyNotFoundException("Booking not found.");

        // Check ownership
        if (booking.UserId != userId)
            throw new UnauthorizedAccessException("You cannot pay for another user's booking.");

        // Only Pending bookings can be paid
        if (booking.Status != BookingPendingStatus)
            throw new InvalidOperationException("Booking is not in Pending status.");

        if (booking.TotalPrice <= 0)
            throw new InvalidOperationException("Booking amount is invalid.");

        // Prevent another payment after successful payment
        var successfulPayment = await _context.payments.AnyAsync(
            p => p.BookingId == dto.BookingId && p.Status == PaymentStatus.Succeeded,
            cancellationToken
        );

        if (successfulPayment)
            throw new InvalidOperationException("This booking has already been paid.");

        // Reuse an existing pending payment when it already has a trackId
        var payment = await _context
            .payments.Where(p => p.BookingId == dto.BookingId && p.Status == PaymentStatus.Pending)
            .OrderByDescending(p => p.CreatedAt)
            .FirstOrDefaultAsync(cancellationToken);

        if (payment != null && !string.IsNullOrWhiteSpace(payment.Authority))
        {
            if (!long.TryParse(payment.Authority, out var existingTrackId))
            {
                throw new InvalidOperationException("Stored Zibal trackId is invalid.");
            }

            return MapToCreateResponse(payment, existingTrackId);
        }

        // Create payment record if one does not exist
        if (payment == null)
        {
            payment = new Payment
            {
                Id = Guid.NewGuid(),
                BookingId = booking.Id,
                Amount = booking.TotalPrice,
                Status = PaymentStatus.Pending,
                Provider = ZibalProvider,
                CreatedAt = DateTime.UtcNow,
            };

            _context.payments.Add(payment);

            await _context.SaveChangesAsync(cancellationToken);
        }

        // Convert Toman to Rial
        var amountInRialsDecimal = payment.Amount * _zibalOptions.AmountToRialMultiplier;

        if (amountInRialsDecimal != decimal.Truncate(amountInRialsDecimal))
            throw new InvalidOperationException(
                "Payment amount cannot be converted to an integer Rial amount."
            );

        var amountInRials = checked((long)amountInRialsDecimal);

        // Request payment from Zibal
        var zibalResponse = await _zibalGateway.RequestPaymentAsync(
            amountInRials,
            payment.Id.ToString(),
            cancellationToken
        );

        // Zibal result 100 means request was successfully created
        if (zibalResponse.Result != 100 || zibalResponse.TrackId <= 0)
        {
            payment.Status = PaymentStatus.Failed;

            await _context.SaveChangesAsync(cancellationToken);

            throw new InvalidOperationException(
                $"Zibal payment request failed: {zibalResponse.Message}"
            );
        }

        // Store Zibal trackId
        payment.Authority = zibalResponse.TrackId.ToString();

        await _context.SaveChangesAsync(cancellationToken);

        return MapToCreateResponse(payment, zibalResponse.TrackId);
    }

    // 2. Process Zibal Callback
    public async Task<PaymentDetailsDto> ProcessCallbackAsync(long trackId, CancellationToken cancellationToken = default)
    {
        if (trackId <= 0)
            throw new ArgumentException("Invalid Zibal trackId.");

        var authority = trackId.ToString();

        var payment = await _context.payments.FirstOrDefaultAsync(
            p => p.Provider == ZibalProvider && p.Authority == authority,
            cancellationToken
        );

        if (payment == null)
            throw new KeyNotFoundException("Payment not found.");

        // If payment was already verified, retry booking confirmation.
        if (payment.Status == PaymentStatus.Succeeded)
        {
            await _bookingClient.ConfirmPaymentAsync(
                payment.BookingId,
                payment.Id,
                payment.Amount,
                cancellationToken
            );

            return MapToDetailsDto(payment);
        }

        if (payment.Status != PaymentStatus.Pending)
            throw new InvalidOperationException("Payment is not in Pending status.");

        // Never trust the callback success parameter.
        // Verify the transaction directly with Zibal.
        var verifyResponse = await _zibalGateway.VerifyPaymentAsync(trackId, cancellationToken);

        // Result 201 means already verified.
        // It needs reconciliation if local payment is still Pending.
        if (verifyResponse.Result == 201)
        {
            throw new InvalidOperationException(
                "Payment was already verified by Zibal. Reconciliation is required."
            );
        }

        // Result 100 means successful verification
        if (verifyResponse.Result != 100)
        {
            payment.Status = PaymentStatus.Failed;

            await _context.SaveChangesAsync(cancellationToken);

            throw new InvalidOperationException(
                $"Zibal verification failed: {verifyResponse.Message}"
            );
        }

        // Compare verified Rial amount with expected Rial amount
        var expectedAmountInRials = checked(payment.Amount * _zibalOptions.AmountToRialMultiplier);

        if (verifyResponse.Amount == null || verifyResponse.Amount.Value != expectedAmountInRials)
        {
            payment.Status = PaymentStatus.Failed;

            await _context.SaveChangesAsync(cancellationToken);

            throw new InvalidOperationException("Verified amount does not match payment amount.");
        }

        // Update payment status
        payment.Status = PaymentStatus.Succeeded;

        payment.TransactionId = verifyResponse.RefNumber?.ToString();

        payment.PaidAt = verifyResponse.PaidAt ?? DateTime.UtcNow;

        await _context.SaveChangesAsync(cancellationToken);

        // Confirm booking in BookingService
        await _bookingClient.ConfirmPaymentAsync(
            payment.BookingId,
            payment.Id,
            payment.Amount,
            cancellationToken
        );

        return MapToDetailsDto(payment);
    }

    // 3. Get Payment By Id
    public async Task<PaymentDetailsDto?> GetByIdAsync(Guid paymentId, Guid userId, CancellationToken cancellationToken = default)
    {
        var payment = await _context
            .payments.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == paymentId, cancellationToken);

        if (payment == null)
            return null;

        var booking = await _bookingClient.GetBookingInfoAsync(
            payment.BookingId,
            cancellationToken
        );

        if (booking == null || booking.UserId != userId)
            return null;

        return MapToDetailsDto(payment);
    }

    // Mapping methods
    private static CreatePaymentResponseDto MapToCreateResponse(Payment payment, long trackId)
    {
        return new CreatePaymentResponseDto
        {
            PaymentId = payment.Id,
            BookingId = payment.BookingId,
            Amount = payment.Amount,
            Status = payment.Status,
            PaymentUrl = ZibalPaymentUrl + trackId,
        };
    }

    private static PaymentDetailsDto MapToDetailsDto(Payment payment)
    {
        return new PaymentDetailsDto
        {
            Id = payment.Id,
            BookingId = payment.BookingId,
            Amount = payment.Amount,
            Status = payment.Status,
            Provider = payment.Provider,
            TransactionId = payment.TransactionId,
            CreatedAt = payment.CreatedAt,
            PaidAt = payment.PaidAt,
        };
    }
}
