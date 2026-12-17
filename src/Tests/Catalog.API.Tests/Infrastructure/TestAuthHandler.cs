using System.Security.Claims;
using System.Text.Encodings.Web;
using BuildingBlocks.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Catalog.API.Tests.Infrastructure;

// Stands in for "the request carries a valid Keycloak access token".
// Signed in when the X-Test-User header is present; roles come from X-Test-Roles (comma separated).
// The claims look like the ones AddEshopAuthentication produces after normalizing a real token.
public class TestAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Test";
    public const string UserHeader = "X-Test-User";
    public const string RolesHeader = "X-Test-Roles";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(UserHeader, out var userId))
            return Task.FromResult(AuthenticateResult.NoResult());

        var claims = new List<Claim>
        {
            new(EshopClaimTypes.UserId, userId.ToString()),
            new(EshopClaimTypes.Name, "test-user")
        };

        var roles = Request.Headers[RolesHeader].ToString()
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        claims.AddRange(roles.Select(r => new Claim(EshopClaimTypes.Role, r)));

        var identity = new ClaimsIdentity(claims, SchemeName, EshopClaimTypes.Name, EshopClaimTypes.Role);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
