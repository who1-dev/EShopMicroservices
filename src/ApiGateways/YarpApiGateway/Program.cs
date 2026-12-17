using BuildingBlocks.Observability;
using BuildingBlocks.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.DataProtection;
using StackExchange.Redis;
using System.Threading.RateLimiting;
using Yarp.ReverseProxy.Transforms;
using YarpApiGateway.Bff;

var builder = WebApplication.CreateBuilder(args);

// Traces, metrics and logs → OTLP (Aspire dashboard locally)
builder.AddEshopObservability();

// B3/B4: cookie session + Keycloak login + token refresh
builder.Services.AddBffAuthentication(builder.Configuration);

// Store the cookie encryption keys in Redis, so a gateway restart
// (or a second gateway instance) can still read existing session cookies
var dataProtection = builder.Services.AddDataProtection()
    .SetApplicationName("eshop-gateway");

// Integration tests run without Redis: they use the default key storage instead
if (!builder.Environment.IsEnvironment("Testing"))
{
    dataProtection.PersistKeysToStackExchangeRedis(
        ConnectionMultiplexer.Connect(builder.Configuration.GetConnectionString("Redis")!),
        "eshop-gateway-dataprotection-keys");
}

// B6: attach the user's access token to every proxied call
builder.Services.AddReverseProxy()
    .LoadFromConfig(builder.Configuration.GetSection("ReverseProxy"))
    .AddTransforms(ctx => ctx.AddRequestTransform(async t =>
    {
        // Never forward the browser's cookies or any Authorization header it sent:
        // only the gateway decides which token reaches the services
        t.ProxyRequest.Headers.Remove("Cookie");
        t.ProxyRequest.Headers.Authorization = null;

        var token = await t.HttpContext.GetTokenAsync("access_token");
        if (token is not null)
            t.ProxyRequest.Headers.Authorization = new("Bearer", token);
    }));

// B7: per-user / per-IP rate limiting
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

    // API routes: 100 per minute per logged-in user, or per IP when anonymous
    o.AddPolicy("per-user", ctx =>
    {
        var key = ctx.User.FindFirst(EshopClaimTypes.UserId)?.Value
                  ?? ctx.Connection.RemoteIpAddress?.ToString()
                  ?? "unknown";
        return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = 100,
            Window = TimeSpan.FromMinutes(1)
        });
    });

    // /bff/login: 10 per minute per IP
    o.AddPolicy("login", ctx =>
        RateLimitPartition.GetFixedWindowLimiter(
            ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 10, Window = TimeSpan.FromMinutes(1) }));
});

var app = builder.Build();

app.UseAuthentication();   // reads the cookie, refreshes tokens, handles the /signin-oidc callback
app.UseRateLimiter();      // after authentication, so the per-user key is available

// B6: CSRF check. Cookie-authenticated API calls must carry X-CSRF: 1.
// A cross-site page can't add a custom header without a CORS preflight, which the gateway never allows.
string[] csrfProtected = ["/catalog-service", "/basket-service", "/ordering-service", "/bff/user"];
app.Use(async (ctx, next) =>
{
    if (csrfProtected.Any(p => ctx.Request.Path.StartsWithSegments(p)) &&
        ctx.Request.Headers["X-CSRF"] != "1")
    {
        ctx.Response.StatusCode = StatusCodes.Status400BadRequest;
        await ctx.Response.WriteAsync("Missing X-CSRF header.");
        return;
    }
    await next();
});

app.UseAuthorization();    // enforces each route's AuthorizationPolicy

app.MapBffEndpoints();
app.MapReverseProxy();

app.Run();

// Lets the integration tests (WebApplicationFactory<Program>) see this class
public partial class Program { }
