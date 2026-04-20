using System.Security.Claims;
using AuthSystem.Infrastructure.Identity;

namespace AuthSystem.Api.Auth;

public interface IJwtTokenService
{
    string CreateAccessToken(ApplicationUser user, IEnumerable<string> roles, IEnumerable<string> permissions);
    ClaimsPrincipal? ValidateAccessToken(string token);
}

