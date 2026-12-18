using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Dfe.ManageEntitlementFunding.Api.Authentication;
using Dfe.ManageEntitlementFunding.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Dfe.ManageEntitlementFunding.Api.Integration.Tests;

[TestClass]
public sealed class ApiIntegrationTests(TestContext testContext)
{
    private static readonly string[] _expectedDevUserChildren = ["Ada", "Seeded Child"];
    private static readonly string[] _expectedOtherUserChildren = ["Grace"];

    [TestMethod]
    public void DatabaseMigrations_GenerateInitialSchemaFromApiAssembly()
    {
        using var baseFactory = new WebApplicationFactory<Program>();
        using var factory = baseFactory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Production");
            builder.UseSetting("DfESignIn:Authority", "https://identity.example.test");
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["DfESignIn:Authority"] = "https://identity.example.test",
                    ["ConnectionStrings:Funding"] = "Server=localhost;Database=Funding;Integrated Security=true;TrustServerCertificate=true"
                }));
        });
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<FundingDbContext>();

        var script = db.GetService<IMigrator>().GenerateScript();

        StringAssert.Contains(script, "CREATE TABLE [Children]");
        StringAssert.Contains(script, "Seeded Child");
    }

    [TestMethod]
    public async Task GetHealth_ReturnsSuccessAndHealthyStatus()
    {
        await using var baseFactory = new WebApplicationFactory<Program>();
        await using var factory = CreateFactory(baseFactory);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/health");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.AreEqual("Healthy", await response.Content.ReadAsStringAsync());
    }

    [TestMethod]
    public async Task GetReadiness_WithAvailableDatabase_ReturnsHealthy()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(TestContext.CancellationToken);
        await using var baseFactory = new WebApplicationFactory<Program>();
        await using var factory = CreateFactory(baseFactory, connection);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/health/ready");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.AreEqual("Healthy", await response.Content.ReadAsStringAsync());
    }

    [TestMethod]
    public async Task GetReadiness_WithUnavailableDatabase_ReturnsUnhealthyButLivenessIsHealthy()
    {
        await using var connection = new SqliteConnection(
            $"Data Source={Path.Combine(Path.GetTempPath(), $"{Guid.NewGuid():N}.db")};Mode=ReadWrite");
        await using var baseFactory = new WebApplicationFactory<Program>();
        await using var factory = CreateFactory(baseFactory, connection);
        using var client = factory.CreateClient();

        using var readiness = await client.GetAsync("/health/ready");
        using var liveness = await client.GetAsync("/health");

        Assert.AreEqual(HttpStatusCode.ServiceUnavailable, readiness.StatusCode);
        Assert.AreEqual("Unhealthy", await readiness.Content.ReadAsStringAsync());
        Assert.AreEqual(HttpStatusCode.OK, liveness.StatusCode);
        Assert.AreEqual("Healthy", await liveness.Content.ReadAsStringAsync());
    }

    [TestMethod]
    public async Task GetMyProviders_WithValidToken_ReturnsSuccessAndList()
    {
        await using var baseFactory = new WebApplicationFactory<Program>();
        await using var factory = CreateFactory(baseFactory);

        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", "integration-test-user");

        using var response = await client.GetAsync("/api/providers/my-providers");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);

        var providers = await response.Content.ReadFromJsonAsync<List<JsonElement>>();

        Assert.IsNotNull(providers);
    }

    [TestMethod]
    public async Task Children_WithoutToken_ReturnsUnauthorized()
    {
        await using var baseFactory = new WebApplicationFactory<Program>();
        await using var factory = CreateFactory(baseFactory);
        using var client = factory.CreateClient();

        using var response = await client.GetAsync("/api/children");

        Assert.AreEqual(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [TestMethod]
    public async Task Children_CreateThenList_ReturnsOnlyCurrentUsersChildren()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(TestContext.CancellationToken);
        await using var baseFactory = new WebApplicationFactory<Program>();
        await using var factory = CreateFactory(baseFactory, connection);

        // Sqlite cannot run the SQL Server migrations, so the schema (and HasData seed) is created from the model.
        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<FundingDbContext>().Database.EnsureCreatedAsync(TestContext.CancellationToken);
        }

        using var devUser = CreateClientFor(factory, "user-123-test");
        using var otherUser = CreateClientFor(factory, "someone-else");

        await ApiIntegrationTestsHelpers.CreateChildAsync(devUser, "Ada");
        await ApiIntegrationTestsHelpers.CreateChildAsync(otherUser, "Grace");

        Assert.AreSequenceEqual(_expectedDevUserChildren, await ApiIntegrationTestsHelpers.ListNamesAsync(devUser));
        Assert.AreSequenceEqual(_expectedOtherUserChildren, await ApiIntegrationTestsHelpers.ListNamesAsync(otherUser));
    }


    [TestMethod]
    public async Task Children_DeleteWithoutToken_ReturnsUnauthorized()
    {
        await using var baseFactory = new WebApplicationFactory<Program>();
        await using var factory = CreateFactory(baseFactory);
        using var client = factory.CreateClient();

        using var response = await ApiIntegrationTestsHelpers.DeleteChildrenAsync(client, [Guid.NewGuid()], TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [TestMethod]
    public async Task Children_DeleteWithEmptyGuid_ReturnsBadRequest()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(TestContext.CancellationToken);
        await using var baseFactory = new WebApplicationFactory<Program>();
        await using var factory = CreateFactory(baseFactory, connection);

        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<FundingDbContext>().Database.EnsureCreatedAsync(TestContext.CancellationToken);
        }

        using var client = CreateClientFor(factory, "user-123-test");

        using var response = await ApiIntegrationTestsHelpers.DeleteChildrenAsync(client, [Guid.Empty], TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [TestMethod]
    public async Task Children_DeleteNonExistentId_ReturnsNotFound()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(TestContext.CancellationToken);
        await using var baseFactory = new WebApplicationFactory<Program>();
        await using var factory = CreateFactory(baseFactory, connection);

        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<FundingDbContext>().Database.EnsureCreatedAsync(TestContext.CancellationToken);
        }

        using var client = CreateClientFor(factory, "user-123-test");

        using var response = await ApiIntegrationTestsHelpers.DeleteChildrenAsync(client, [Guid.NewGuid()], TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.NotFound, response.StatusCode);
    }

    [TestMethod]
    public async Task Children_DeleteSeededChild_ReturnsNoContentAndRemovesChild()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(TestContext.CancellationToken);
        await using var baseFactory = new WebApplicationFactory<Program>();
        await using var factory = CreateFactory(baseFactory, connection);

        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<FundingDbContext>().Database.EnsureCreatedAsync(TestContext.CancellationToken);
        }

        using var client = CreateClientFor(factory, "user-123-test");
        var child = await ApiIntegrationTestsHelpers.CreateChildAsync(client, "Child To Delete");
        using var response = await ApiIntegrationTestsHelpers.DeleteChildrenAsync(client, [child.Id], TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.NoContent, response.StatusCode);

        var remaining = await ApiIntegrationTestsHelpers.ListChildrenAsync(client);
        Assert.DoesNotContain(c => c.Id == child.Id, remaining);
    }

    [TestMethod]
    public async Task Children_DeleteMultipleChildren_RemovesOnlyRequestedChildren()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(TestContext.CancellationToken);
        await using var baseFactory = new WebApplicationFactory<Program>();
        await using var factory = CreateFactory(baseFactory, connection);

        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<FundingDbContext>().Database.EnsureCreatedAsync(TestContext.CancellationToken);
        }

        using var client = CreateClientFor(factory, "user-123-test");
        var ada = await ApiIntegrationTestsHelpers.CreateChildAsync(client, "Ada");
        var grace = await ApiIntegrationTestsHelpers.CreateChildAsync(client, "Grace");
        var alan = await ApiIntegrationTestsHelpers.CreateChildAsync(client, "Alan");

        using var response = await ApiIntegrationTestsHelpers.DeleteChildrenAsync(client, [ada.Id, grace.Id], TestContext.CancellationToken);
        Assert.AreEqual(HttpStatusCode.NoContent, response.StatusCode);

        var remaining = await ApiIntegrationTestsHelpers.ListChildrenAsync(client);

        Assert.DoesNotContain(ada, remaining);
        Assert.DoesNotContain(grace, remaining);
        Assert.Contains(alan, remaining);
    }

    [TestMethod]
    public async Task Children_DeleteMixOfExistingAndMissingIds_ReturnsNoContentAndRemovesExisting()
    {
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(TestContext.CancellationToken);
        await using var baseFactory = new WebApplicationFactory<Program>();
        await using var factory = CreateFactory(baseFactory, connection);

        using (var scope = factory.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<FundingDbContext>().Database.EnsureCreatedAsync(TestContext.CancellationToken);
        }

        using var client = CreateClientFor(factory, "user-123-test");
        var children = await ApiIntegrationTestsHelpers.ListChildrenAsync(client);
        var childToDelete = await ApiIntegrationTestsHelpers.CreateChildAsync(client, "Child To Delete");

        using var response = await ApiIntegrationTestsHelpers.DeleteChildrenAsync(client, [childToDelete.Id, Guid.NewGuid()], TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.NoContent, response.StatusCode);
        Assert.DoesNotContain(childToDelete, children);
    }

    private static HttpClient CreateClientFor(WebApplicationFactory<Program> factory, string userId)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", userId);

        return client;
    }


    private static WebApplicationFactory<Program> CreateFactory(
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

    private sealed class UserInfoStub : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new { sub = request.Headers.Authorization?.Parameter })
            });
    }

    public TestContext TestContext { get; set; } = testContext;
}
