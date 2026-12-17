using System.Net;
using YarpApiGateway.Tests.Infrastructure;

namespace YarpApiGateway.Tests;

// Threat: a page on another site makes the browser call our API with the session cookie (CSRF)
public class CsrfTests(GatewayFactory factory) : IClassFixture<GatewayFactory>
{
    [Theory]
    [InlineData("/catalog-service/products")]
    [InlineData("/basket-service/basket")]
    [InlineData("/ordering-service/orders/me")]
    [InlineData("/bff/user")]
    public async Task Signed_in_api_call_without_csrf_header_is_rejected(string url)
    {
        var client = factory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.Add(TestAuthHandler.UserHeader, "user-1");   // the cookie is there, as in a real CSRF attack

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Missing X-CSRF header.", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Csrf_header_with_the_wrong_value_is_rejected()
    {
        var client = factory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Get, "/catalog-service/products");
        request.Headers.Add("X-CSRF", "0");

        var response = await client.SendAsync(request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Api_call_with_csrf_header_passes_the_check()
    {
        var client = factory.CreateClient();
        var request = new HttpRequestMessage(HttpMethod.Get, "/catalog-service/products");
        request.Headers.Add("X-CSRF", "1");

        var response = await client.SendAsync(request);

        // 502 = it reached YARP, which couldn't connect to the (fake) Catalog
        Assert.Equal(HttpStatusCode.BadGateway, response.StatusCode);
    }
}
