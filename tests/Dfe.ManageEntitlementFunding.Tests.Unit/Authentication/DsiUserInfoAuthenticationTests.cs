using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Dfe.ManageEntitlementFunding.Api.Authentication;
using Dfe.ManageEntitlementFunding.Contracts.Providers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Dfe.ManageEntitlementFunding.Tests.Unit.Authentication;

[TestClass]
public sealed class DsiUserInfoAuthenticationTests
{
    private const string Endpoint = "/api/providers/my-providers";
    private const string UserInfo = """{"sub":"dsi-user","organisation":{"id":"e0f69274-e74c-4b6d-8d65-73a739b0f771","name":"Test Nursery","urn":"123456"}}""";

    [TestMethod]
    [DataRow(null)]
    [DataRow("Basic credentials")]
    [DataRow("Bearer")]
    public async Task MissingOrMalformedToken_Returns401WithoutCallingDsi(string? authorization)
    {
        using var upstream = new UserInfoStub(_ => JsonResponse(UserInfo));
        await using var factory = new ApiFactory(upstream);
        using var client = factory.CreateClient();
        if (authorization is not null)
        {
            client.DefaultRequestHeaders.TryAddWithoutValidation("Authorization", authorization);
        }

        using var response = await client.GetAsync(Endpoint);

        Assert.AreEqual(HttpStatusCode.Unauthorized, response.StatusCode);
        Assert.AreEqual("Bearer", response.Headers.WwwAuthenticate.Single().Scheme);
        Assert.AreEqual(0, upstream.Calls);
    }

    [TestMethod]
    public async Task ValidOpaqueToken_ReturnsOrganisationAndCachesSuccessfulLookup()
    {
        using var upstream = new UserInfoStub(request =>
        {
            Assert.AreEqual(new Uri("https://identity.example.test/me"), request.RequestUri);
            Assert.AreEqual("Bearer", request.Headers.Authorization?.Scheme);
            Assert.AreEqual("opaque-access-token", request.Headers.Authorization?.Parameter);
            return JsonResponse(UserInfo);
        });
        await using var factory = new ApiFactory(upstream);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "opaque-access-token");

        var providers = await client.GetFromJsonAsync<List<ProviderSummaryResponse>>(Endpoint);
        using var repeat = await client.GetAsync(Endpoint);

        var provider = Assert.ContainsSingle(providers!);
        Assert.AreEqual(Guid.Parse("e0f69274-e74c-4b6d-8d65-73a739b0f771"), provider.ProviderId);
        Assert.AreEqual("Test Nursery", provider.ProviderName);
        Assert.AreEqual("123456", provider.Urn);
        Assert.AreEqual(HttpStatusCode.OK, repeat.StatusCode);
        Assert.AreEqual(1, upstream.Calls);
    }

    [TestMethod]
    public async Task ReplacementToken_PerformsNewLookupWithoutReusingPreviousOrganisation()
    {
        using var upstream = new UserInfoStub(request =>
            JsonResponse(request.Headers.Authorization?.Parameter == "first-token" ? UserInfo : """{"sub":"other-user"}"""));
        await using var factory = new ApiFactory(upstream);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "first-token");
        using var first = await client.GetAsync(Endpoint);

        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "replacement-token");
        var providers = await client.GetFromJsonAsync<List<ProviderSummaryResponse>>(Endpoint);

        Assert.AreEqual(HttpStatusCode.OK, first.StatusCode);
        Assert.IsEmpty(providers!);
        Assert.AreEqual(2, upstream.Calls);
    }

    [TestMethod]
    [DataRow(401, 401)]
    [DataRow(500, 503)]
    public async Task CacheExpiresAfterFiveMinutesWithoutSlidingOrServingStaleAuthentication(
        int upstreamStatus, int expectedStatus)
    {
        using var upstream = new UserInfoStub(_ => JsonResponse(UserInfo));
        var clock = new TestTimeProvider();
        await using var factory = new ApiFactory(upstream, clock);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "opaque-access-token");
        using var initial = await client.GetAsync(Endpoint);
        clock.Advance(TimeSpan.FromMinutes(4));
        using var cached = await client.GetAsync(Endpoint);
        Assert.AreEqual(1, upstream.Calls);

        clock.Advance(TimeSpan.FromMinutes(1));
        upstream.Respond = _ => new HttpResponseMessage((HttpStatusCode)upstreamStatus);
        using var expired = await client.GetAsync(Endpoint);

        Assert.AreEqual(HttpStatusCode.OK, initial.StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, cached.StatusCode);
        Assert.AreEqual((HttpStatusCode)expectedStatus, expired.StatusCode);
        Assert.AreEqual(2, upstream.Calls);
    }

    [TestMethod]
    [DataRow(401, "", 401)]
    [DataRow(403, "", 401)]
    [DataRow(200, "{}", 401)]
    [DataRow(200, """{"sub":123}""", 401)]
    [DataRow(200, """{"sub":"user","organisation":"not an object"}""", 401)]
    [DataRow(200, "not json", 503)]
    [DataRow(500, "", 503)]
    public async Task InvalidOrUnavailableUserInfo_IsNotCached(int upstreamStatus, string body, int expectedStatus)
    {
        using var upstream = new UserInfoStub(_ => new HttpResponseMessage((HttpStatusCode)upstreamStatus)
        {
            Content = new StringContent(body)
        });
        await using var factory = new ApiFactory(upstream);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "opaque-access-token");

        using var rejected = await client.GetAsync(Endpoint);
        upstream.Respond = _ => JsonResponse(UserInfo);
        using var recovered = await client.GetAsync(Endpoint);

        Assert.AreEqual((HttpStatusCode)expectedStatus, rejected.StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, recovered.StatusCode);
        Assert.AreEqual(2, upstream.Calls);
    }

    [TestMethod]
    public async Task DsiConnectionFailure_Returns503WithoutAuthenticatingUser()
    {
        using var upstream = new UserInfoStub(_ => throw new HttpRequestException("DSI unavailable"));
        await using var factory = new ApiFactory(upstream);
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "opaque-access-token");

        using var response = await client.GetAsync(Endpoint);

        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.AreEqual(1, upstream.Calls);
    }

    [TestMethod]
    public async Task DevelopmentLoopbackHttpAuthorityAndUserInfo_AreAllowed()
    {
        using var upstream = new UserInfoStub(_ => JsonResponse(UserInfo));
        await using var factory = new ApiFactory(
            upstream,
            environment: Environments.Development,
            authority: "http://localhost:5284/default",
            userInfoEndpoint: "http://localhost:5284/default/userinfo");
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "mock-access-token");

        using var response = await client.GetAsync(Endpoint);

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.AreEqual(1, upstream.Calls);
    }

    [TestMethod]
    public async Task ProductionHttpUserInfo_IsRejected()
    {
        using var upstream = new UserInfoStub(_ => JsonResponse(UserInfo));
        await using var factory = new ApiFactory(
            upstream,
            userInfoEndpoint: "http://localhost:5284/default/userinfo");
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", "mock-access-token");

        using var response = await client.GetAsync(Endpoint);

        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        Assert.AreEqual(0, upstream.Calls);
    }

    [TestMethod]
    public void HttpAuthorityOutsideDevelopment_FailsStartup()
    {
        using var upstream = new UserInfoStub(_ => JsonResponse(UserInfo));
        using var factory = new ApiFactory(upstream, authority: "http://localhost:5284/default");

        var exception = Assert.ThrowsExactly<InvalidOperationException>(() => factory.CreateClient());

        StringAssert.Contains(exception.Message, "must be configured as an HTTPS URL");
    }

    private static HttpResponseMessage JsonResponse(string json) => new(HttpStatusCode.OK)
    {
        Content = new StringContent(json, System.Text.Encoding.UTF8, "application/json")
    };

    private sealed class ApiFactory(
        UserInfoStub upstream,
        TimeProvider? clock = null,
        string environment = "Production",
        string authority = "https://identity.example.test",
        string userInfoEndpoint = "https://identity.example.test/me") : WebApplicationFactory<Program>
    {
        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.ConfigureHostConfiguration(config => config.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    [HostDefaults.EnvironmentKey] = environment,
                    ["DfESignIn:Authority"] = authority,
                    ["ConnectionStrings:Funding"] = "Server=localhost;Database=Funding;Integrated Security=true;TrustServerCertificate=true"
                }));
            return base.CreateHost(builder);
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment(environment);
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    ["DevelopmentJwt:SigningKey"] = null,
                    ["DfESignIn:Authority"] = authority,
                    ["ConnectionStrings:Funding"] = "Server=localhost;Database=Funding;Integrated Security=true;TrustServerCertificate=true"
                }));
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IConfigurationManager<OpenIdConnectConfiguration>>();
                services.AddSingleton<IConfigurationManager<OpenIdConnectConfiguration>>(
                    new StaticConfigurationManager<OpenIdConnectConfiguration>(
                        new OpenIdConnectConfiguration { UserInfoEndpoint = userInfoEndpoint }));
                services.RemoveAll<TimeProvider>();
                services.AddSingleton(clock ?? TimeProvider.System);
                services.AddHttpClient(DsiUserInfoAuthenticationHandler.HttpClientName)
                    .ConfigurePrimaryHttpMessageHandler(() => upstream);
            });
        }
    }

    private sealed class UserInfoStub(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public Func<HttpRequestMessage, HttpResponseMessage> Respond { get; set; } = respond;
        public int Calls { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(Respond(request));
        }
    }

    private sealed class TestTimeProvider : TimeProvider
    {
        private DateTimeOffset _now = DateTimeOffset.UtcNow;
        public override DateTimeOffset GetUtcNow() => _now;
        public void Advance(TimeSpan duration) => _now = _now.Add(duration);
    }
}
