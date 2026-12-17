using System.Security.Claims;
using System.Text.Encodings.Web;
using BuildingBlocks.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using YarpApiGateway.Bff;

namespace YarpApiGateway.Tests.Infrastructure;

// Stands in for "the browser has a valid eshop.session cookie".
// A request is signed in when it carries the X-Test-User header; otherwise it is anonymous.
// It only handles AUTHENTICATE. Challenge (401) and forbid (403) still go to the real
// cookie handler, so the tests also check the gateway's own OnRedirectToLogin/AccessDenied.
public class TestAuthHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string SchemeName = "Test";
    public const string UserHeader = "X-Test-User";
    public const string RolesHeader = "X-Test-Roles";
    public const string SessionId = "test-sid";

    protected override Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Headers.TryGetValue(UserHeader, out var userId))
            return Task.FromResult(AuthenticateResult.NoResult());

        var claims = new List<Claim>
        {
            new(EshopClaimTypes.UserId, userId.ToString()),
            new(EshopClaimTypes.Name, "test-user"),
            new(BffAuthenticationExtensions.SessionIdClaim, SessionId)
        };

        var roles = Request.Headers[RolesHeader].ToString()
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        claims.AddRange(roles.Select(r => new Claim(EshopClaimTypes.Role, r)));

        // Same name/role claim types as the real login, so User.IsInRole() behaves the same
        var identity = new ClaimsIdentity(claims, SchemeName, EshopClaimTypes.Name, EshopClaimTypes.Role);
        var ticket = new AuthenticationTicket(new ClaimsPrincipal(identity), SchemeName);
        return Task.FromResult(AuthenticateResult.Success(ticket));
    }
}
