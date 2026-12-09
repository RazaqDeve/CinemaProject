using Microsoft.Extensions.Options;
using PaymentService.Services.ZibalModels;



namespace PaymentService.Services
{
    public class ZibalGateway : IZibalGateway
    {
        private readonly HttpClient _httpClient;
        private readonly ZibalOptions _options;

        public ZibalGateway(HttpClient httpClient, IOptions<ZibalOptions> options)
        {
            _httpClient = httpClient;
            _options = options.Value;
        }

        public async Task<ZibalRequestResponseDto> RequestPaymentAsync(
            long amountInRials,
            string orderId,
            CancellationToken cancellationToken = default
        )
        {
            if (amountInRials <= 0)
                throw new ArgumentOutOfRangeException(nameof(amountInRials));

            var request = new ZibalRequestDto
            {
                Merchant = _options.Merchant,
                Amount = amountInRials,
                CallbackUrl = _options.CallbackUrl,
                Description = $"Cinema booking payment: {orderId}",
                OrderId = orderId,
            };

            using var response = await _httpClient.PostAsJsonAsync(
                "v1/request",
                request,
                cancellationToken
            );

            response.EnsureSuccessStatusCode();

            var result = await response.Content.ReadFromJsonAsync<ZibalRequestResponseDto>(
                cancellationToken: cancellationToken
            );

            return result
                ?? throw new InvalidOperationException("Invalid response received from Zibal.");
        }

        public async Task<ZibalVerifyResponseDto> VerifyPaymentAsync(
            long trackId,
            CancellationToken cancellationToken = default
        )
        {
            if (trackId <= 0)
                throw new ArgumentOutOfRangeException(nameof(trackId));

            var request = new ZibalVerifyRequestDto
            {
                Merchant = _options.Merchant,
                TrackId = trackId,
            };

            using var response = await _httpClient.PostAsJsonAsync(
                "v1/verify",
                request,
                cancellationToken
            );

            response.EnsureSuccessStatusCode();

            var result = await response.Content.ReadFromJsonAsync<ZibalVerifyResponseDto>(
                cancellationToken: cancellationToken
            );

            return result
                ?? throw new InvalidOperationException(
                    "Invalid verification response received from Zibal."
                );
        }
    }
}
