using System.Net;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using YarpApiGateway.Tests.Infrastructure;

namespace YarpApiGateway.Tests;

// Threat: open redirect. A phishing link like /bff/login?returnUrl=https://evil.com
// would send the user to the attacker's site right after a real login.
public class LoginTests(GatewayFactory factory) : IClassFixture<GatewayFactory>
{
    [Theory]
    [InlineData("https://evil.com")]
    [InlineData("//evil.com")]      // protocol-relative: the browser treats it as https://evil.com
    [InlineData("/\\evil.com")]     // some browsers turn "\" into "/"
    [InlineData("evil.com")]
    [InlineData("")]
    public async Task Login_never_returns_the_user_to_another_site(string returnUrl)
    {
        var response = await Login(returnUrl);

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.StartsWith(GatewayFactory.IdpAuthorizeUrl, response.Headers.Location!.ToString());
        Assert.Equal("/", ReturnUrlAfterLogin(response));
    }

    [Fact]
    public async Task Login_keeps_a_local_return_url()
    {
        var response = await Login("/checkout");

        Assert.Equal("/checkout", ReturnUrlAfterLogin(response));
    }

    private async Task<HttpResponseMessage> Login(string returnUrl)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });
        return await client.GetAsync($"/bff/login?returnUrl={Uri.EscapeDataString(returnUrl)}");
    }

    // The return URL isn't visible in the redirect: the OIDC handler encrypts it into the
    // "state" parameter. Decrypt it with the gateway's own OIDC options, as the
    // /signin-oidc callback does after login.
    private string? ReturnUrlAfterLogin(HttpResponseMessage response)
    {
        var query = QueryHelpers.ParseQuery(response.Headers.Location!.Query);
        var oidc = factory.Services.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>()
                                   .Get(OpenIdConnectDefaults.AuthenticationScheme);
        return oidc.StateDataFormat.Unprotect(query["state"])?.RedirectUri;
    }
}

// Threat: brute force / login flooding. A separate class gets its own factory,
// so the counter starts at zero and other tests can't use up the limit.
public class LoginRateLimitTests(GatewayFactory factory) : IClassFixture<GatewayFactory>
{
    [Fact]
    public async Task Eleventh_login_in_a_minute_is_rejected()
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        for (var i = 0; i < 10; i++)
            Assert.Equal(HttpStatusCode.Redirect, (await client.GetAsync("/bff/login")).StatusCode);

        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.GetAsync("/bff/login")).StatusCode);
    }
}
