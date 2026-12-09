using System.Net;
using System.Net.Http.Headers;
using PaymentService.Dtos;
using PaymentService.Services.Identity;


namespace PaymentService.Services.BookingClient
{
    public class BookingClient : IBookingClient
    {
        private readonly HttpClient _httpClient;
        private readonly IServiceTokenProvider _tokenProvider;

        public BookingClient(HttpClient httpClient, IServiceTokenProvider tokenProvider)
        {
            _httpClient = httpClient;
            _tokenProvider = tokenProvider;
        }

        public async Task<BookingInfoDto?> GetBookingInfoAsync(
            Guid bookingId,
            CancellationToken cancellationToken = default
        )
        {
            var requestUri = $"api/internal/bookings/{bookingId}/payment-info";

            using var request = await CreateAuthorizedRequestAsync(
                HttpMethod.Get,
                requestUri,
                cancellationToken
            );

            using var response = await _httpClient.SendAsync(request, cancellationToken);

            if (response.StatusCode == HttpStatusCode.NotFound)
                return null;

            response.EnsureSuccessStatusCode();

            return await response.Content.ReadFromJsonAsync<BookingInfoDto>(
                cancellationToken: cancellationToken
            ) ?? throw new InvalidOperationException("BookingService returned an empty response.");
        }

        public async Task ConfirmPaymentAsync(
            Guid bookingId,
            Guid paymentId,
            decimal amount,
            CancellationToken cancellationToken = default
        )
        {
            var dto = new ConfirmBookingPaymentRequestDto
            {
                PaymentId = paymentId,
                Amount = amount,
            };

            using var request = await CreateAuthorizedRequestAsync(
                HttpMethod.Post,
                $"api/internal/bookings/{bookingId}/confirm-payment",
                cancellationToken
            );

            request.Content = JsonContent.Create(dto);

            using var response = await _httpClient.SendAsync(request, cancellationToken);

            response.EnsureSuccessStatusCode();
        }

        private async Task<HttpRequestMessage> CreateAuthorizedRequestAsync(
            HttpMethod method,
            string uri,
            CancellationToken cancellationToken
        )
        {
            var accessToken = await _tokenProvider.GetAccessTokenAsync(cancellationToken);

            var request = new HttpRequestMessage(method, uri);

            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);

            return request;
        }
    }
}
