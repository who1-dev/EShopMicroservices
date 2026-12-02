using Microsoft.AspNetCore.RateLimiting;
using System.Threading.RateLimiting;
using YarpApiGateway.Bff;

var builder = WebApplication.CreateBuilder(args);

// Stage 4 (minimal): cookie session + Keycloak login + token refresh.
// Stage 5 (B6) replaces this file: token forwarding, CSRF check, per-user rate limits, Data Protection in Redis
builder.Services.AddBffAuthentication(builder.Configuration);

builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"));

builder.Services.AddRateLimiter(rateLimiterOptions =>
{
    rateLimiterOptions.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    // Old policy, still used by ordering-route until B6.2
    rateLimiterOptions.AddFixedWindowLimiter("fixed", options =>
    {
        options.Window = TimeSpan.FromSeconds(10);
        options.PermitLimit = 5;
    });

    // /bff/login: 10 per minute per IP
    rateLimiterOptions.AddPolicy("login", ctx =>
        RateLimitPartition.GetFixedWindowLimiter(
            ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
});

var app = builder.Build();

app.UseAuthentication();   // reads the cookie, refreshes tokens, handles the /signin-oidc callback
app.UseRateLimiter();
app.UseAuthorization();

app.MapBffEndpoints();
app.MapReverseProxy();

app.Run();
