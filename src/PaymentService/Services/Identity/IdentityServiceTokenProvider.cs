using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http.Json;
using System.Threading.Tasks;


namespace PaymentService.Services.Identity
{
    public class IdentityServiceTokenProvider : IServiceTokenProvider
    {
        private readonly IHttpClientFactory _httpClientFactory;
        private readonly ServiceIntegrationOptions _options;

        private readonly SemaphoreSlim _lock = new(1, 1);

        private string? _accessToken;
        private DateTimeOffset _expiresAt;

        public IdentityServiceTokenProvider(
            IHttpClientFactory httpClientFactory,
            Microsoft.Extensions.Options.IOptions<ServiceIntegrationOptions> options
        )
        {
            _httpClientFactory = httpClientFactory;
            _options = options.Value;
        }

        public async Task<string> GetAccessTokenAsync(CancellationToken cancellationToken = default)
        {
            if (IsTokenValid())
                return _accessToken!;

            await _lock.WaitAsync(cancellationToken);

            try
            {
                if (IsTokenValid())
                    return _accessToken!;

                var client = _httpClientFactory.CreateClient("IdentityService");

                var request = new
                {
                    ClientId = _options.ClientId,
                    ClientSecret = _options.ClientSecret,
                };

                using var response = await client.PostAsJsonAsync(
                    _options.TokenPath,
                    request,
                    cancellationToken
                );

                response.EnsureSuccessStatusCode();

                var token = await response.Content.ReadFromJsonAsync<ServiceTokenResponseDto>(
                    cancellationToken: cancellationToken
                );

                if (
                    token == null
                    || string.IsNullOrWhiteSpace(token.AccessToken)
                    || token.ExpiresInSeconds <= 30
                )
                {
                    throw new InvalidOperationException(
                        "IdentityService returned an invalid service token."
                    );
                }

                _accessToken = token.AccessToken;

                _expiresAt = DateTimeOffset.UtcNow.AddSeconds(token.ExpiresInSeconds - 30);

                return _accessToken;
            }
            finally
            {
                _lock.Release();
            }
        }

        private bool IsTokenValid()
        {
            return !string.IsNullOrWhiteSpace(_accessToken) && DateTimeOffset.UtcNow < _expiresAt;
        }
    }
}
