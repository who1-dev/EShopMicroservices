using BuildingBlocks.Authentication;
using BuildingBlocks.Authentication.Normalizers;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.IdentityModel.JsonWebTokens;
using System.Security.Claims;

namespace YarpApiGateway.Bff;

public static class BffAuthenticationExtensions
{
    // Our own random session id, used to protect /bff/logout (see BffEndpoints)
    public const string SessionIdClaim = "bff_sid";

    public static IServiceCollection AddBffAuthentication(this IServiceCollection services, IConfiguration configuration)
    {
        var bff = configuration.GetSection("Bff");
        var provider = bff["Provider"] ?? "Keycloak";
        var normalizer = ClaimsNormalizers.For(provider);   // fails at startup on a typo, not at first login

        services.AddAuthentication(o =>
            {
                // Every request is authenticated from the cookie.
                // No DefaultChallengeScheme = OIDC: API calls without a session must get a 401,
                // not a 302 redirect to Keycloak's HTML login page
                o.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
            })
            .AddCookie(o =>
            {
                o.Cookie.Name = "eshop.session";
                o.Cookie.HttpOnly = true;                                  // JavaScript can't read it
                o.Cookie.SameSite = SameSiteMode.Strict;                   // not sent on cross-site requests
                o.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;  // Secure automatically on HTTPS
                o.ExpireTimeSpan = TimeSpan.FromHours(8);
                o.SlidingExpiration = true;

                o.Events.OnRedirectToLogin = ctx =>
                {
                    ctx.Response.StatusCode = StatusCodes.Status401Unauthorized;
                    return Task.CompletedTask;
                };
                o.Events.OnRedirectToAccessDenied = ctx =>
                {
                    ctx.Response.StatusCode = StatusCodes.Status403Forbidden;
                    return Task.CompletedTask;
                };
                o.Events.OnValidatePrincipal = TokenRefresh.OnValidatePrincipal;   // B4
            })
            .AddOpenIdConnect(o =>
            {
                o.Authority = bff["Authority"];
                o.ClientId = bff["ClientId"];
                o.ClientSecret = bff["ClientSecret"];   // from the Bff__ClientSecret env var (src/.env locally)
                o.RequireHttpsMetadata = bff.GetValue<bool>("RequireHttpsMetadata");

                o.ResponseType = "code";      // Authorization Code flow
                o.UsePkce = true;
                o.SaveTokens = true;          // id, access and refresh tokens go into the encrypted cookie
                o.MapInboundClaims = false;   // keep "sub", "sid", ... as-is

                // Keycloak sends the browser back with a GET (?code=...). Together with Lax
                // correlation/nonce cookies this works over plain HTTP in dev. The .NET default
                // (form_post + SameSite=None) requires HTTPS
                o.ResponseMode = "query";
                o.CorrelationCookie.SameSite = SameSiteMode.Lax;
                o.NonceCookie.SameSite = SameSiteMode.Lax;

                // Scopes differ per provider (B11), so they come from config
                o.Scope.Clear();
                foreach (var scope in (bff["Scopes"] ?? "openid profile").Split(' ', StringSplitOptions.RemoveEmptyEntries))
                    o.Scope.Add(scope);

                // User.Identity.Name and User.IsInRole() read our normalized claims (same as the services)
                o.TokenValidationParameters.NameClaimType = EshopClaimTypes.Name;
                o.TokenValidationParameters.RoleClaimType = EshopClaimTypes.Role;

                o.Events.OnTokenValidated = ctx =>
                {
                    // Normalize from the ACCESS token: it's what the services receive, so the gateway
                    // and the services see the same user id and roles with every provider.
                    // Not validating it here is fine: it came straight from the token endpoint,
                    // over a connection the gateway opened itself
                    var accessToken = new JsonWebToken(ctx.TokenEndpointResponse!.AccessToken);
                    var tokenPrincipal = new ClaimsPrincipal(new ClaimsIdentity(accessToken.Claims));

                    var normalized = normalizer.Normalize(tokenPrincipal).ToList();
                    if (!normalized.Any(c => c.Type == EshopClaimTypes.UserId))
                    {
                        ctx.Fail("Access token has no user id claim.");
                        return Task.CompletedTask;
                    }

                    var identity = (ClaimsIdentity)ctx.Principal!.Identity!;
                    identity.AddClaims(normalized);
                    identity.AddClaim(new Claim(SessionIdClaim, Guid.NewGuid().ToString("N")));
                    return Task.CompletedTask;
                };

                // Cognito has no end_session_endpoint in its discovery document, so the default
                // sign-out would throw. Redirect to Cognito's own /logout URL instead (B11)
                if (provider == "Cognito")
                {
                    o.Events.OnRedirectToIdentityProviderForSignOut = ctx =>
                    {
                        var logoutUri = $"{ctx.Request.Scheme}://{ctx.Request.Host}/";
                        ctx.Response.Redirect(
                            $"{bff["CognitoDomain"]}/logout" +
                            $"?client_id={Uri.EscapeDataString(bff["ClientId"]!)}" +
                            $"&logout_uri={Uri.EscapeDataString(logoutUri)}");
                        ctx.HandleResponse();
                        return Task.CompletedTask;
                    };
                }
            });

        services.AddAuthorization(a =>
        {
            a.AddPolicy(EshopPolicies.Authenticated, p => p.RequireAuthenticatedUser());
            a.AddPolicy(EshopPolicies.Admin, p => p.RequireRole("admin"));
        });

        services.AddHttpClient();   // used by TokenRefresh

        return services;
    }
}
