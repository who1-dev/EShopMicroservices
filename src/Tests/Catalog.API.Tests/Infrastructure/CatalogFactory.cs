using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Catalog.API.Tests.Infrastructure;

// Boots the real Catalog.API in memory. Postgres is never contacted: the requests
// in these tests are rejected by authorization before any handler runs.
public class CatalogFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        // Not "Development": skips the Marten seed data (which would need Postgres) and user secrets
        builder.UseEnvironment("Testing");

        builder.ConfigureTestServices(services =>
            // The test handler replaces JWT bearer for authenticate, challenge (401) and forbid (403)
            services.AddAuthentication(o => o.DefaultScheme = TestAuthHandler.SchemeName)
                .AddScheme<AuthenticationSchemeOptions, TestAuthHandler>(TestAuthHandler.SchemeName, _ => { }));
    }
}
