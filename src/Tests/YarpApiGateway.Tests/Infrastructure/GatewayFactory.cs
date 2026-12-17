
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace YarpApiGateway.Tests.Infrastructure;

// Boots the real gateway (the real Program.cs pipeline) in memory.
// No Docker, Keycloak, Redis or backend services are needed.
public class GatewayFactory : WebApplicationFactory<Program>
{
    public const string IdpAuthorizeUrl = "https://idp.test/authorize";
    public const string IdpLogoutUrl = "https://idp.test/logout";

    // Nothing listens on port 1, so a proxied call fails fast with 502 Bad Gateway.
    // In the tests, 502 means "the request got through every gateway check and reached YARP".
    private const string DeadBackend = "http://127.0.0.1:1";

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Program.cs skips Redis in this environment.
        // appsettings.Development.json and user secrets are not loaded either.
        builder.UseEnvironment("Testing");

        builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ReverseProxy:Clusters:catalog-cluster:Destinations:destination1:Address"] = DeadBackend,
                ["ReverseProxy:Clusters:basket-cluster:Destinations:destination1:Address"] = DeadBackend,
                ["ReverseProxy:Clusters:ordering-cluster:Destinations:destination1:Address"] = DeadBackend,
            }));

        builder.ConfigureTestServices(services =>
        {
            // A fake identity provider: a fixed configuration instead of downloading
            // Keycloak's /.well-known/openid-configuration
            services.Configure<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme, o =>
            {
                o.ClientId = "test-client";
                o.Configuration = new OpenIdConnectConfiguration
                {
                    AuthorizationEndpoint = IdpAuthorizeUrl,
                    TokenEndpoint = "https://idp.test/token",
                    EndSessionEndpoint = IdpLogoutUrl
                };
            });

            // Only AUTHENTICATE uses the test handler. DefaultScheme stays the cookie,
            // so challenge/forbid/sign-out still run the gateway's real cookie handler
            services.AddAuthentication(o => o.DefaultAuthenticateScheme = TestAuthHandler.SchemeName)
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, _ => { });
        });
    }
}
