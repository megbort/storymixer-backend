using System.Security.Claims;
using Microsoft.IdentityModel.JsonWebTokens;

namespace StoryMixer.Api.Features.Auth;

public static class ClaimsPrincipalExtensions
{
    public static bool TryGetUserId(this ClaimsPrincipal principal, out Guid userId) =>
        Guid.TryParse(principal.FindFirstValue(JwtRegisteredClaimNames.Sub), out userId);
}
