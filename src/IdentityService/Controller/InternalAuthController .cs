using System.Security.Cryptography;
using System.Text;
using IdentityService.DTOs;
using IdentityService.Service.Jwt;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace IdentityService.Controllers;

[ApiController]
[Route("api/internal/auth")]
[Authorize(Policy = "PaymentService")]
public class InternalAuthController : ControllerBase
{
    private readonly IJwtTokenService _jwtTokenService;
    private readonly PaymentServiceClientOptions _clientOptions;

    public InternalAuthController(
        IJwtTokenService jwtTokenService,
        IOptions<PaymentServiceClientOptions> clientOptions
    )
    {
        _jwtTokenService = jwtTokenService;
        _clientOptions = clientOptions.Value;
    }

    [AllowAnonymous]
    [HttpPost("token")]
    public async Task<IActionResult> CreateToken([FromBody] ServiceTokenRequestDto request)
    {
        if (
            string.IsNullOrWhiteSpace(request.ClientId)
            || string.IsNullOrWhiteSpace(request.ClientSecret)
        )
        {
            return BadRequest();
        }

        bool clientIdValid = string.Equals(
            request.ClientId,
            _clientOptions.ClientId,
            StringComparison.Ordinal
        );

        var expectedSecret = Encoding.UTF8.GetBytes(_clientOptions.ClientSecret);

        var providedSecret = Encoding.UTF8.GetBytes(request.ClientSecret);

        bool secretValid =
            expectedSecret.Length == providedSecret.Length
            && CryptographicOperations.FixedTimeEquals(expectedSecret, providedSecret);

        if (!clientIdValid || !secretValid)
            return Unauthorized();

        var token = await _jwtTokenService.CreateServiceTokenAsync(_clientOptions.ClientId);

        return Ok(token);
    }
}
