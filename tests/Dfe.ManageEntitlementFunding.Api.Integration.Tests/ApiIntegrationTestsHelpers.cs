using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Dfe.ManageEntitlementFunding.Api.Authentication;
using Dfe.ManageEntitlementFunding.Api.Data;
using Dfe.ManageEntitlementFunding.Contracts.Children;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Dfe.ManageEntitlementFunding.Api.Integration.Tests;

public static class ApiIntegrationTestsHelpers
{
    public static HttpClient CreateClientFor(WebApplicationFactory<Program> factory, string userId)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", userId);

        return client;
    }

    private sealed class UserInfoStub : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { sub = request.Headers.Authorization?.Parameter })
            });
    }

    public static WebApplicationFactory<Program> CreateFactory(
        WebApplicationFactory<Program> baseFactory, SqliteConnection? connection = null) =>
        baseFactory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.UseSetting("DfESignIn:Authority", "https://identity.example.test");
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["DfESignIn:Authority"] = "https://identity.example.test"
                }));
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IConfigurationManager<OpenIdConnectConfiguration>>();
                services.AddSingleton<IConfigurationManager<OpenIdConnectConfiguration>>(
                    new StaticConfigurationManager<OpenIdConnectConfiguration>(
                        new OpenIdConnectConfiguration { UserInfoEndpoint = "https://identity.example.test/me" }));
                services.AddHttpClient(DsiUserInfoAuthenticationHandler.HttpClientName)
                    .ConfigurePrimaryHttpMessageHandler(() => new UserInfoStub());
                services.RemoveAll<DbContextOptions<FundingDbContext>>();
                services.RemoveAll<IDbContextOptionsConfiguration<FundingDbContext>>();
                services.AddDbContext<FundingDbContext>(options =>
                {
                    if (connection is not null)
                    {
                        options.UseSqlite(connection);
                    }
                    else
                    {
                        options.UseSqlite("Data Source=:memory:");
                    }
                });
            });
        });

    public static async Task<List<ChildResponse>> ListChildrenAsync(HttpClient client)
    {
        var children = await client.GetFromJsonAsync<List<ChildResponse>>("/api/children");

        Assert.IsNotNull(children);

        return children;
    }

    public static async Task<string[]> ListNamesAsync(HttpClient client)
    {
        var children = await ListChildrenAsync(client);

        return [.. children.Select(c => c.Name)];
    }

    public static async Task<ChildResponse> CreateChildAsync(HttpClient client, string name)
    {
        using var response = await client.PostAsJsonAsync(
            "/api/children",
            new CreateChildRequest(name));

        Assert.AreEqual(HttpStatusCode.Created, response.StatusCode);

        var children = await client.GetFromJsonAsync<List<ChildResponse>>( "/api/children");
        Assert.IsNotNull(children);
        Assert.IsNotEmpty(children);

        var child = children.Single(c => c.Name == name);
        Assert.IsNotNull(child);

        return child;
    }

    public static async Task<HttpResponseMessage> DeleteChildrenAsync(
        HttpClient client, IEnumerable<Guid> userIds, CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Delete, "/api/children");
        request.Content = JsonContent.Create(new DeleteChildrenRequest(userIds));

        return await client.SendAsync(request, cancellationToken);
    }
}
