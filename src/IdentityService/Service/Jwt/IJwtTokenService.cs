using IdentityService.DTOs;
using IdentityService.Models;

namespace IdentityService.Service.Jwt
{
    public interface IJwtTokenService
    {
        Task<TokenResponseDto> CreateAccessTokenAsync(ApplicationUser user);
        
        Task<TokenResponseDto> CreateServiceTokenAsync(string clientId);
    }
}
