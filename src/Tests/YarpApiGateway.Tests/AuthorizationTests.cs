using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using YarpApiGateway.Tests.Infrastructure;

namespace YarpApiGateway.Tests;

// Threat: an anonymous caller reaches the customer-only services
public class AuthorizationTests(GatewayFactory factory) : IClassFixture<GatewayFactory>
{
    [Theory]
    [InlineData("/basket-service/basket")]
    [InlineData("/ordering-service/orders/me")]
    [InlineData("/bff/user")]
    public async Task Without_a_session_protected_routes_return_401_not_a_login_redirect(string url)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await client.SendAsync(Get(url, signedIn: false));

        // 401, not 302 to Keycloak: Angular needs a status code, not an HTML login page
        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.Null(response.Headers.Location);
    }

    [Theory]
    [InlineData("/basket-service/basket")]
    [InlineData("/ordering-service/orders/me")]
    public async Task With_a_session_protected_routes_are_proxied(string url)
    {
        var client = factory.CreateClient();

        var response = await client.SendAsync(Get(url, signedIn: true));

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);   // reached YARP
    }

    [Fact]
    public async Task Catalog_is_public()
    {
        var client = factory.CreateClient();

        var response = await client.SendAsync(Get("/catalog-service/products", signedIn: false));

        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);   // reached YARP
    }

    [Fact]
    public async Task Bff_user_returns_the_user_and_a_logout_url_with_the_session_id()
    {
        var client = factory.CreateClient();

        var response = await client.SendAsync(Get("/bff/user", signedIn: true));

        response.EnsureSuccessStatusCode();
        var user = await response.Content.ReadFromJsonAsync<BffUser>();
        Assert.Equal("user-1", user!.Id);
        Assert.Equal($"/bff/logout?sid={TestAuthHandler.SessionId}", user.LogoutUrl);
    }

    private static HttpRequestMessage Get(string url, bool signedIn)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add("X-CSRF", "1");
        if (signedIn)
            request.Headers.Add(TestAuthHandler.UserHeader, "user-1");
        return request;
    }

    private record BffUser(string Id, string Name, string[] Roles, string LogoutUrl);
}
