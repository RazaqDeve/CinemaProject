using System.Net;
using BookingService.DTOs.Catalog;
using BookingService.Services.Interfaces;


namespace BookingService.Services.Serivce
{
    public class CatalogClient : ICatalogClient
    {
        private readonly HttpClient _httpClient;

        public CatalogClient(HttpClient httpClient)
        {
            _httpClient = httpClient;
        }

        public Task<CatalogShowtimeDto?> GetShowtimeByIdAsync(Guid showtimeId, CancellationToken cancellationToken = default)
        {
            return GetAsync<CatalogShowtimeDto>(
                $"api/Showtime/{showtimeId}", cancellationToken);
        }

        public Task<CatalogSeatDto?> GetSeatByIdAsync(Guid seatId, CancellationToken cancellationToken = default)
        {
            return GetAsync<CatalogSeatDto>(
                $"api/Seat/{seatId}", cancellationToken);
        }

        public Task<CatalogRowDto?> GetRowByIdAsync(Guid rowId, CancellationToken cancellationToken = default)
        {
            return GetAsync<CatalogRowDto>(
                $"api/Row/{rowId}", cancellationToken);
        }

        private async Task<T?> GetAsync<T>(string requestUri, CancellationToken cancellationToken) where T : class
        {
            using var response = await _httpClient.GetAsync(
                requestUri, cancellationToken);

            if (response.StatusCode == HttpStatusCode.NotFound)
                return null;

            response.EnsureSuccessStatusCode();

            var result = await response.Content.ReadFromJsonAsync<T>(cancellationToken: cancellationToken);

            if (result == null)
            {
                throw new InvalidOperationException($"CatalogService returned an empty response for {requestUri}");
            }

            return result;
        }
    }
}

