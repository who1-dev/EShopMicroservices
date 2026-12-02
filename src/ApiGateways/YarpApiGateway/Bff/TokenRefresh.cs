using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.Extensions.Options;
using System.Globalization;
using System.Text.Json;

namespace YarpApiGateway.Bff;

// Access tokens live 300 s in the realm. Without this, users would get 401s after 5 minutes
public static class TokenRefresh
{
    // Refresh this long before expiry, so a token doesn't expire on its way to a service
    private static readonly TimeSpan RefreshBefore = TimeSpan.FromSeconds(60);

    // Runs on every request that carries the cookie; only calls Keycloak when the token is nearly expired
    public static async Task OnValidatePrincipal(CookieValidatePrincipalContext ctx)
    {
        var expiresAt = ctx.Properties.GetTokenValue("expires_at");
        if (expiresAt is null) return;

        var expires = DateTimeOffset.Parse(expiresAt, CultureInfo.InvariantCulture);
        if (expires - DateTimeOffset.UtcNow > RefreshBefore) return;   // still fresh

        var refreshToken = ctx.Properties.GetTokenValue("refresh_token");
        if (refreshToken is null)
        {
            await RejectAsync(ctx);
            return;
        }

        var services = ctx.HttpContext.RequestServices;
        var oidc = services.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>()
                           .Get(OpenIdConnectDefaults.AuthenticationScheme);
        var config = await oidc.ConfigurationManager!.GetConfigurationAsync(ctx.HttpContext.RequestAborted);

        var http = services.GetRequiredService<IHttpClientFactory>().CreateClient();
        using var response = await http.PostAsync(config.TokenEndpoint, new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = refreshToken,
            ["client_id"] = oidc.ClientId!,
            ["client_secret"] = oidc.ClientSecret!
        }), ctx.HttpContext.RequestAborted);

        if (!response.IsSuccessStatusCode)
        {
            // Refresh token expired (Keycloak SSO session ended) or revoked (logged out elsewhere)
            await RejectAsync(ctx);
            return;
        }

        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync(ctx.HttpContext.RequestAborted));
        var root = json.RootElement;

        ctx.Properties.UpdateTokenValue("access_token", root.GetProperty("access_token").GetString()!);
        if (root.TryGetProperty("refresh_token", out var newRefresh))
            ctx.Properties.UpdateTokenValue("refresh_token", newRefresh.GetString()!);
        if (root.TryGetProperty("id_token", out var newId))
            ctx.Properties.UpdateTokenValue("id_token", newId.GetString()!);

        var expiresIn = root.GetProperty("expires_in").GetInt32();
        ctx.Properties.UpdateTokenValue("expires_at",
            DateTimeOffset.UtcNow.AddSeconds(expiresIn).ToString("o", CultureInfo.InvariantCulture));

        ctx.ShouldRenew = true;   // re-issue the cookie with the new tokens
    }

    private static async Task RejectAsync(CookieValidatePrincipalContext ctx)
    {
        ctx.RejectPrincipal();
        await ctx.HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
    }
}
