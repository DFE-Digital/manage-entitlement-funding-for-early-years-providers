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
        var serviceCollection = new ServiceCollection();
        serviceCollection.AddSingleton<IUserTokenManager>(manager);
        serviceCollection.AddLogging();
        serviceCollection.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie();
        using var services = serviceCollection.BuildServiceProvider();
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
    [DataRow("Development", "invalid_grant", true)]
    [DataRow("Production", "invalid_grant", true)]
    [DataRow("Development", null, false)]
    [DataRow("Production", null, false)]
    public async Task InvalidSession_ClearsCookieAndChallengesOidc(
        string environment, string? error, bool hasSavedTokens)
    {
        await using var factory = new TokenFailureWebFactory(environment, error);
        using var client = CreateAuthenticatedClient(factory, hasSavedTokens);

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
        using var client = CreateAuthenticatedClient(factory);

        using var response = await client.GetAsync("/Dashboard");

        Assert.AreEqual(HttpStatusCode.InternalServerError, response.StatusCode);
        Assert.IsNull(response.Headers.Location);
        Assert.IsFalse(response.Headers.Contains("Set-Cookie"));
    }

    [TestMethod]
    [DataRow(HttpStatusCode.Unauthorized)]
    [DataRow(HttpStatusCode.Forbidden)]
    [DataRow(HttpStatusCode.ServiceUnavailable)]
    public async Task ApiFailure_OnlyUnauthorizedClearsCookieAndChallenges(HttpStatusCode statusCode)
    {
        await using var factory = new TokenFailureWebFactory("Development", apiStatus: statusCode);
        using var client = CreateAuthenticatedClient(factory);

        using var response = await client.GetAsync("/Dashboard?test=return");

        if (statusCode == HttpStatusCode.Unauthorized)
        {
            Assert.AreEqual(HttpStatusCode.Redirect, response.StatusCode);
            Assert.AreEqual("https://identity.example.test/auth", response.Headers.Location?.GetLeftPart(UriPartial.Path));
            Assert.IsTrue(response.Headers.GetValues("Set-Cookie").Any(cookie =>
                cookie.StartsWith(".AspNetCore.Cookies=;", StringComparison.Ordinal) &&
                cookie.Contains("expires=Thu, 01 Jan 1970", StringComparison.Ordinal)));
        }
        else
        {
            Assert.AreEqual(HttpStatusCode.InternalServerError, response.StatusCode);
            Assert.IsNull(response.Headers.Location);
            Assert.IsFalse(response.Headers.Contains("Set-Cookie"));
        }
    }

    private static HttpClient CreateAuthenticatedClient(
        TokenFailureWebFactory factory, bool hasSavedTokens = true)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost"),
            AllowAutoRedirect = false
        });
        var properties = new AuthenticationProperties();
        if (hasSavedTokens)
        {
            properties.StoreTokens([
                new AuthenticationToken { Name = "access_token", Value = "saved-access-token" },
                new AuthenticationToken { Name = "refresh_token", Value = "saved-refresh-token" }
            ]);
        }

        var ticket = new AuthenticationTicket(
            new ClaimsPrincipal(new ClaimsIdentity([new Claim("sub", "test-user")], "Cookies")),
            properties,
            CookieAuthenticationDefaults.AuthenticationScheme);
        var options = factory.Services.GetRequiredService<IOptionsMonitor<CookieAuthenticationOptions>>()
            .Get(CookieAuthenticationDefaults.AuthenticationScheme);
        client.DefaultRequestHeaders.Add("Cookie", $"{options.Cookie.Name}={options.TicketDataFormat.Protect(ticket)}");
        return client;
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

    private sealed class ApiStub(HttpStatusCode statusCode = HttpStatusCode.OK) : HttpMessageHandler
    {
        public string? AccessToken { get; private set; }
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            AccessToken = request.Headers.Authorization?.Parameter;
            return Task.FromResult(new HttpResponseMessage(statusCode));
        }
    }

    private sealed class TokenFailureWebFactory(
        string environment, string? error = null, HttpStatusCode? apiStatus = null)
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
                if (error is not null)
                {
                    services.AddSingleton<IUserTokenManager>(new TokenManagerStub(TokenResult.Failure(error)));
                }
                else if (apiStatus is not null)
                {
                    services.AddSingleton<IUserTokenManager>(new TokenManagerStub(TokenResult.Success(new UserToken
                    {
                        AccessToken = AccessToken.Parse("managed-access-token"),
                        ClientId = ClientId.Parse("test-client"),
                        AccessTokenType = AccessTokenType.Parse("Bearer"),
                        Expiration = DateTimeOffset.UtcNow.AddMinutes(10)
                    })));
                }

                if (apiStatus is not null)
                {
                    services.AddHttpClient<ProviderApiClient>()
                        .ConfigurePrimaryHttpMessageHandler(() => new ApiStub(apiStatus.Value));
                }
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
