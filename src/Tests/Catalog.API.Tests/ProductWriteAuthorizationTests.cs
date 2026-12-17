using System.Net;
using System.Net.Http.Json;
using Catalog.API.Tests.Infrastructure;

namespace Catalog.API.Tests;

// Threat: a customer (or anyone) changes the product catalog. Writes are admin-only.
public class ProductWriteAuthorizationTests(CatalogFactory factory) : IClassFixture<CatalogFactory>
{
    private const string ProductId = "5334c996-8457-4cf0-815c-ed2b77c4ff61";

    public static TheoryData<string, string> WriteEndpoints => new()
    {
        { "POST", "/products" },
        { "PUT", $"/products/{ProductId}" },
        { "DELETE", $"/products/{ProductId}" },
    };

    [Theory]
    [MemberData(nameof(WriteEndpoints))]
    public async Task Anonymous_write_returns_401(string method, string url)
    {
        var response = await factory.CreateClient().SendAsync(Request(method, url, roles: null));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Theory]
    [MemberData(nameof(WriteEndpoints))]
    public async Task Customer_write_returns_403(string method, string url)
    {
        var response = await factory.CreateClient().SendAsync(Request(method, url, roles: "customer"));

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    private static HttpRequestMessage Request(string method, string url, string? roles)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), url);
        if (method != "DELETE")
            request.Content = JsonContent.Create(new { });   // the body never gets read: authorization runs first
        if (roles is not null)
        {
            request.Headers.Add(TestAuthHandler.UserHeader, "user-1");
            request.Headers.Add(TestAuthHandler.RolesHeader, roles);
        }
        return request;
    }
}
