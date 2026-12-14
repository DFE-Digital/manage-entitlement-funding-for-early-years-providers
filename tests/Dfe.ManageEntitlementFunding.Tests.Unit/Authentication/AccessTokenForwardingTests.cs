extern alias Web;

using System.Net;
using System.Security.Claims;
using Duende.AccessTokenManagement;
using Duende.AccessTokenManagement.OpenIdConnect;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Web::Dfe.ManageEntitlementFunding.Web.Services;

namespace Dfe.ManageEntitlementFunding.Tests.Unit.Authentication;

[TestClass]
public sealed class AccessTokenForwardingTests
{
    [TestMethod]
    [DataRow("Development")]
    [DataRow("Production")]
    public async Task DsiRequest_ForwardsManagedAccessTokenInsteadOfIdentityToken(string environment)
    {
        var manager = new TokenManagerStub(TokenResult.Success(new UserToken
        {
            AccessToken = AccessToken.Parse("managed-access-token"),
            ClientId = ClientId.Parse("test-client"),
            AccessTokenType = AccessTokenType.Parse("Bearer"),
            IdentityToken = IdentityToken.Parse("identity-token-must-not-be-forwarded"),
            Expiration = DateTimeOffset.UtcNow.AddMinutes(10)
        }));
        using var services = new ServiceCollection().AddSingleton<IUserTokenManager>(manager).BuildServiceProvider();
        var context = new DefaultHttpContext
        {
            RequestServices = services,
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "dsi-user")], "Cookies"))
        };
        using var downstream = new ApiStub();
        using var handler = CreateHandler(context, downstream, environment);
        using var client = new HttpClient(handler, disposeHandler: false);

        using var response = await client.GetAsync("https://api.example.test/api/providers/my-providers");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.AreEqual("managed-access-token", downstream.AccessToken);
        Assert.AreEqual(1, manager.Calls);
    }

    [TestMethod]
    public async Task TokenRenewalFailure_DoesNotSendUnauthenticatedApiRequest()
    {
        var manager = new TokenManagerStub(TokenResult.Failure("invalid_grant", "Refresh token rejected"));
        using var services = new ServiceCollection().AddSingleton<IUserTokenManager>(manager).BuildServiceProvider();
        var context = new DefaultHttpContext
        {
            RequestServices = services,
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "dsi-user")], "Cookies"))
        };
        using var downstream = new ApiStub();
        using var handler = CreateHandler(context, downstream);
        using var client = new HttpClient(handler, disposeHandler: false);

        await Assert.ThrowsExactlyAsync<AuthenticationFailureException>(() =>
            client.GetAsync("https://api.example.test/api/providers/my-providers"));

        Assert.AreEqual(0, downstream.Calls);
    }

    [TestMethod]
    [DataRow("Development")]
    [DataRow("Production")]
    public async Task MissingUserSession_DoesNotSendApiRequest(string environment)
    {
        using var downstream = new ApiStub();
        using var handler = CreateHandler(new DefaultHttpContext(), downstream, environment);
        using var client = new HttpClient(handler, disposeHandler: false);

        await Assert.ThrowsExactlyAsync<AuthenticationFailureException>(() =>
            client.GetAsync("https://api.example.test/api/providers/my-providers"));

        Assert.AreEqual(0, downstream.Calls);
    }

    private static AuthHandler CreateHandler(
        HttpContext context, ApiStub downstream, string environment = "Production") => new(
        new HttpContextAccessor { HttpContext = context },
        new ConfigurationBuilder().Build(),
        new TestEnvironment { EnvironmentName = environment },
        NullLogger<AuthHandler>.Instance)
        {
            InnerHandler = downstream
        };

    private sealed class TokenManagerStub(TokenResult<UserToken> result) : IUserTokenManager
    {
        public int Calls { get; private set; }

        public Task<TokenResult<UserToken>> GetAccessTokenAsync(
            ClaimsPrincipal user, UserTokenRequestParameters? parameters = null, CancellationToken ct = default)
        {
            Calls++;
            return Task.FromResult(result);
        }

        public Task RevokeRefreshTokenAsync(
            ClaimsPrincipal user, UserTokenRequestParameters? parameters = null, CancellationToken ct = default) =>
            Task.CompletedTask;
    }

    private sealed class ApiStub : HttpMessageHandler
    {
        public string? AccessToken { get; private set; }
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            AccessToken = request.Headers.Authorization?.Parameter;
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK));
        }
    }

    private sealed class TestEnvironment : IWebHostEnvironment
    {
        public string EnvironmentName { get; set; } = Environments.Production;
        public string ApplicationName { get; set; } = "Test";
        public string ContentRootPath { get; set; } = string.Empty;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string WebRootPath { get; set; } = string.Empty;
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
    }
}
