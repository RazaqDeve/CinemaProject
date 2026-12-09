using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using IdentityService.DTOs;
using IdentityService.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;

namespace IdentityService.Service.Jwt;

public class JwtTokenService : IJwtTokenService
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly JwtOptions _jwtOptions;
    private readonly SymmetricSecurityKey _signingKey;

    public JwtTokenService(UserManager<ApplicationUser> userManager,IOptions<JwtOptions> jwtOptions)
    {
        _userManager = userManager;
        _jwtOptions = jwtOptions.Value;

        var keyBytes = Convert.FromBase64String(_jwtOptions.SigningKey);

        if (keyBytes.Length < 32)
        {
            throw new InvalidOperationException("JWT SigningKey must be at least 32 bytes.");
        }

        _signingKey = new SymmetricSecurityKey(keyBytes);
    }

    public async Task<TokenResponseDto> CreateAccessTokenAsync(ApplicationUser user)
    {
        if (!Guid.TryParse(user.Id, out var userId))
        {
            throw new InvalidOperationException("ApplicationUser Id must be a valid Guid.");
        }

        var now = DateTime.UtcNow;

        var expiresAt = now.AddMinutes(_jwtOptions.AccessTokenMinutes);

        var roles = await _userManager.GetRolesAsync(user);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, userId.ToString()),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(
                JwtRegisteredClaimNames.Iat,
                new DateTimeOffset(now).ToUnixTimeSeconds().ToString(),
                ClaimValueTypes.Integer64
            ),
        };

        foreach (var role in roles)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        var credentials = new SigningCredentials(_signingKey, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _jwtOptions.Issuer,
            audience: _jwtOptions.Audience,
            claims: claims,
            notBefore: now,
            expires: expiresAt,
            signingCredentials: credentials
        );

        var tokenString = new JwtSecurityTokenHandler().WriteToken(token);

        return new TokenResponseDto
        {
            AccessToken = tokenString,
            TokenType = "Bearer",
            ExpiresAtUtc = expiresAt,
            ExpiresInSeconds = (int)(expiresAt - now).TotalSeconds,
        };
    }

    public Task<TokenResponseDto> CreateServiceTokenAsync(string clientId)
    {
        var now = DateTime.UtcNow;

        var expiresAt = now.AddMinutes(_jwtOptions.ServiceTokenMinutes);

        var claims = new List<Claim>
        {
            new(JwtRegisteredClaimNames.Sub, clientId),
            new("client_id", clientId),
            new("token_type", "service"),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(
                JwtRegisteredClaimNames.Iat,
                new DateTimeOffset(now).ToUnixTimeSeconds().ToString(),
                ClaimValueTypes.Integer64
            ),
        };

        var credentials = new SigningCredentials(_signingKey, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
            issuer: _jwtOptions.Issuer,
            audience: _jwtOptions.ServiceAudience,
            claims: claims,
            notBefore: now,
            expires: expiresAt,
            signingCredentials: credentials
        );

        var tokenString = new JwtSecurityTokenHandler().WriteToken(token);

        return Task.FromResult(
            new TokenResponseDto
            {
                AccessToken = tokenString,
                TokenType = "Bearer",
                ExpiresAtUtc = expiresAt,
                ExpiresInSeconds = (int)(expiresAt - now).TotalSeconds,
            }
        );
    }
}
