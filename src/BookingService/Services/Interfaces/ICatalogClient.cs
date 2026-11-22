

using BookingService.DTOs.Catalog;

namespace BookingService.Services.Interfaces
{
    public interface ICatalogClient
    {
        Task<CatalogShowtimeDto?> GetShowtimeByIdAsync(Guid showtimeId, CancellationToken cancellationToken = default);

        Task<CatalogSeatDto?> GetSeatByIdAsync(Guid seatId, CancellationToken cancellationToken = default);

        Task<CatalogRowDto?> GetRowByIdAsync(Guid rowId, CancellationToken cancellationToken = default);
    }
}