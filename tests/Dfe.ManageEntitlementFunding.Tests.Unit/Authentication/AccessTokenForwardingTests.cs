extern alias Web;

using System.Net;
using System.Security.Claims;
using Duende.AccessTokenManagement;
using Duende.AccessTokenManagement.OpenIdConnect;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Web::Dfe.ManageEntitlementFunding.Web.Services;

namespace Dfe.ManageEntitlementFunding.Tests.Unit.Authentication;

[TestClass]
public sealed class AccessTokenForwardingTests
{
    [TestMethod]
    public async Task DsiRequest_ForwardsManagedAccessTokenInsteadOfIdentityToken()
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
        using var handler = CreateHandler(context, downstream);
        using var client = new HttpClient(handler, disposeHandler: false);

        using var response = await client.GetAsync("https://api.example.test/api/providers/my-providers");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.AreEqual("managed-access-token", downstream.AccessToken);
        Assert.AreEqual(1, manager.Calls);
    }

    [TestMethod]
    [DataRow("invalid_grant")]
    [DataRow("temporarily_unavailable")]
    public async Task TokenRenewalFailure_DoesNotSendUnauthenticatedApiRequest(string error)
    {
        var manager = new TokenManagerStub(TokenResult.Failure(error, "Token renewal failed"));
        using var services = new ServiceCollection().AddSingleton<IUserTokenManager>(manager).BuildServiceProvider();
        var context = new DefaultHttpContext
        {
            RequestServices = services,
            User = new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "dsi-user")], "Cookies"))
        };
        using var downstream = new ApiStub();
        using var handler = CreateHandler(context, downstream);
        using var client = new HttpClient(handler, disposeHandler: false);

        if (error == "invalid_grant")
        {
            await Assert.ThrowsExactlyAsync<ReauthenticationRequiredException>(() =>
                client.GetAsync("https://api.example.test/api/providers/my-providers"));
        }
        else
        {
            await Assert.ThrowsExactlyAsync<AuthenticationFailureException>(() =>
                client.GetAsync("https://api.example.test/api/providers/my-providers"));
        }

        Assert.AreEqual(0, downstream.Calls);
    }

    [TestMethod]
    public async Task MissingUserSession_DoesNotSendApiRequest()
    {
        using var downstream = new ApiStub();
        using var handler = CreateHandler(new DefaultHttpContext(), downstream);
        using var client = new HttpClient(handler, disposeHandler: false);

        await Assert.ThrowsExactlyAsync<AuthenticationFailureException>(() =>
            client.GetAsync("https://api.example.test/api/providers/my-providers"));

        Assert.AreEqual(0, downstream.Calls);
    }

    [TestMethod]
    [DataRow("Development")]
    [DataRow("Production")]
    public async Task InvalidGrant_ClearsCookieAndChallengesOidc(string environment)
    {
        await using var factory = new TokenFailureWebFactory(environment, "invalid_grant");
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });
        client.DefaultRequestHeaders.Add("X-Test-UserId", "test-user");

        using var response = await client.GetAsync("/Dashboard?test=return");

        Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);
        Assert.AreEqual("https://identity.example.test/auth", response.Headers.Location?.GetLeftPart(UriPartial.Path));
        Assert.IsTrue(response.Headers.GetValues("Set-Cookie").Any(cookie =>
            cookie.StartsWith(".AspNetCore.Cookies=;", StringComparison.Ordinal) &&
            cookie.Contains("expires=Thu, 01 Jan 1970", StringComparison.Ordinal)));

        var options = factory.Services.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>()
            .Get(OpenIdConnectDefaults.AuthenticationScheme);
        var state = QueryHelpers.ParseQuery(response.Headers.Location!.Query)["state"].ToString();
        var properties = options.StateDataFormat.Unprotect(state);
        Assert.AreEqual("/Dashboard?test=return", properties?.RedirectUri);
    }

    [TestMethod]
    public async Task TransientTokenFailure_DoesNotClearCookieOrChallenge()
    {
        await using var factory = new TokenFailureWebFactory("Development", "temporarily_unavailable");
        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });
        client.DefaultRequestHeaders.Add("X-Test-UserId", "test-user");

        using var response = await client.GetAsync("/Dashboard");

        Assert.AreEqual(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.IsNull(response.Headers.Location);
        Assert.IsFalse(response.Headers.Contains("Set-Cookie"));
    }

    private static AuthHandler CreateHandler(
        HttpContext context, ApiStub downstream) => new(
        new HttpContextAccessor { HttpContext = context },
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

    private sealed class TokenFailureWebFactory(string environment, string error)
        : WebApplicationFactory<Web::Dfe.ManageEntitlementFunding.Web.Pages.IndexModel>
    {
        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.ConfigureHostConfiguration(config => config.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    [HostDefaults.EnvironmentKey] = environment,
                    ["DevelopmentBasicAuthEnabled"] = "false",
                    ["DfESignIn:Authority"] = "https://identity.example.test",
                    ["DfESignIn:ClientId"] = "test-client",
                    ["DfESignIn:ClientSecret"] = "test-secret"
                }));
            return base.CreateHost(builder);
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton<IUserTokenManager>(new TokenManagerStub(TokenResult.Failure(error)));
                services.AddAuthentication(options =>
                    options.DefaultAuthenticateScheme = TestAuthenticationHandler.AuthenticationScheme)
                    .AddScheme<AuthenticationSchemeOptions, TestAuthenticationHandler>(
                        TestAuthenticationHandler.AuthenticationScheme, _ => { });
                services.Configure<OpenIdConnectOptions>(OpenIdConnectDefaults.AuthenticationScheme, options =>
                {
                    options.SignInScheme = CookieAuthenticationDefaults.AuthenticationScheme;
                    options.Configuration = new OpenIdConnectConfiguration
                    {
                        AuthorizationEndpoint = "https://identity.example.test/auth",
                        TokenEndpoint = "https://identity.example.test/token"
                    };
                });
            });
        }
    }
}
