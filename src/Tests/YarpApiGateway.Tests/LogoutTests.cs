using System.Net;
using Microsoft.AspNetCore.Mvc.Testing;
using YarpApiGateway.Tests.Infrastructure;

namespace YarpApiGateway.Tests;

// Threat: logout CSRF. /bff/logout is a GET, so <img src="https://shop/bff/logout"> on any
// site would log the user out. The session id in the URL proves the link came from our UI.
public class LogoutTests(GatewayFactory factory) : IClassFixture<GatewayFactory>
{
    [Theory]
    [InlineData("/bff/logout?sid=wrong")]
    [InlineData("/bff/logout")]
    public async Task Logout_with_a_wrong_or_missing_session_id_is_rejected(string url)
    {
        var response = await Send(url, signedIn: true);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Logout_with_the_right_session_id_ends_both_sessions()
    {
        var response = await Send($"/bff/logout?sid={TestAuthHandler.SessionId}", signedIn: true);

        // Identity provider session: redirect to its end-session endpoint
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith(GatewayFactory.IdpLogoutUrl, response.Headers.Location!.ToString());

        // Our session: the cookie is deleted
        Assert.Contains(response.Headers.GetValues("Set-Cookie"), c => c.StartsWith("eshop.session=;"));
    }

    [Fact]
    public async Task Logout_when_not_signed_in_goes_home()
    {
        var response = await Send("/bff/logout?sid=anything", signedIn: false);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/", response.Headers.Location!.ToString());
    }

    private async Task<HttpResponseMessage> Send(string url, bool signedIn)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        var request = new HttpRequestMessage(HttpMethod.Get, url);
        if (signedIn)
            request.Headers.Add(TestAuthHandler.UserHeader, "user-1");
        return await client.SendAsync(request);
    }
}
