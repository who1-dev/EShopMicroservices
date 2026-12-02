using BuildingBlocks.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using System.Security.Claims;

namespace YarpApiGateway.Bff;

public static class BffEndpoints
{
    public static IEndpointRouteBuilder MapBffEndpoints(this IEndpointRouteBuilder app)
    {
        var bff = app.MapGroup("/bff");

        // The browser navigates here (not fetch): window.location = '/bff/login?returnUrl=/checkout'
        bff.MapGet("/login", (string? returnUrl) =>
            Results.Challenge(
                new AuthenticationProperties { RedirectUri = IsLocalUrl(returnUrl) ? returnUrl : "/" },
                [OpenIdConnectDefaults.AuthenticationScheme]))
           .RequireRateLimiting("login");

        // Angular calls this on startup to learn who is logged in. 401 = not logged in
        bff.MapGet("/user", (ClaimsPrincipal user) => Results.Ok(new
        {
            id = user.GetUserId(),
            name = user.GetUserName(),
            roles = user.FindAll(EshopClaimTypes.Role).Select(c => c.Value),
            // The session id in the URL proves the logout came from our own UI (see below)
            logoutUrl = $"/bff/logout?sid={Uri.EscapeDataString(
                user.FindFirstValue(BffAuthenticationExtensions.SessionIdClaim)!)}"
        }))
           .RequireAuthorization(EshopPolicies.Authenticated);

        // The browser navigates to the logoutUrl from /bff/user
        bff.MapGet("/logout", (string? sid, ClaimsPrincipal user) =>
        {
            if (user.Identity?.IsAuthenticated != true)
                return Results.Redirect("/");

            // CSRF protection for a GET: another site can't know the user's session id
            if (sid != user.FindFirstValue(BffAuthenticationExtensions.SessionIdClaim))
                return Results.BadRequest("Invalid session id.");

            // Cookie: delete our session. OIDC: redirect to Keycloak to end the SSO session too
            return Results.SignOut(
                new AuthenticationProperties { RedirectUri = "/" },
                [CookieAuthenticationDefaults.AuthenticationScheme, OpenIdConnectDefaults.AuthenticationScheme]);
        });

        return app;
    }

    // Only allow "/something", never "//evil.com" or "https://evil.com" (open redirect)
    private static bool IsLocalUrl(string? url) =>
        !string.IsNullOrEmpty(url) && url[0] == '/' &&
        (url.Length == 1 || (url[1] != '/' && url[1] != '\\'));
}
