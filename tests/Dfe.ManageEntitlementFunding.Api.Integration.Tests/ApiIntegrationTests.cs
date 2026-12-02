using System.Data;
using System.Data.Common;
using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
using System.Text.Json;
using Dapper;
using Dfe.ManageEntitlementFunding.Api.Data;
using Dfe.ManageEntitlementFunding.Contracts.Children;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.IdentityModel.Tokens;

namespace Dfe.ManageEntitlementFunding.Api.Integration.Tests;

[TestClass]
public sealed class ApiIntegrationTests
{
    private const string SigningKey = "integration-test-signing-key-with-at-least-32-bytes";
    private static readonly string[] _expectedDevUserChildNames = ["Ada", "Seeded Child"];
    private static readonly string[] _expectedOtherUserChildNames = ["Grace"];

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
        await using var connection = new SqliteConnection(SharedMemoryDatabase());
        await connection.OpenAsync();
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
    public async Task GetMyProviders_WithValidToken_ReturnsSuccessAndEmptyList()
    {
        await using var baseFactory = new WebApplicationFactory<Program>();
        await using var factory = CreateFactory(baseFactory);

        using var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });

        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateAccessToken());

        using var response = await client.GetAsync("/api/providers/my-providers");

        Assert.AreEqual(HttpStatusCode.OK, response.StatusCode);

        var providers = await response.Content.ReadFromJsonAsync<List<JsonElement>>();

        Assert.IsNotNull(providers);
        Assert.IsEmpty(providers);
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
        await using var connection = new SqliteConnection(SharedMemoryDatabase());
        await connection.OpenAsync();

        // Sqlite cannot run the T-SQL DbUp scripts, so the equivalent schema and seed row are created here.
        await using (var command = connection.CreateCommand())
        {
            command.CommandText = """
                CREATE TABLE Children (Id TEXT NOT NULL PRIMARY KEY, Name TEXT NOT NULL, CreatedByUserId TEXT NOT NULL);
                INSERT INTO Children VALUES ('5b0f6d0e-6a0b-4c58-9d0a-3b8c1f1d2a01', 'Seeded Child', 'user-123-test');
                """;
            await command.ExecuteNonQueryAsync();
        }

        await using var baseFactory = new WebApplicationFactory<Program>();
        await using var factory = CreateFactory(baseFactory, connection);

        using var devUser = CreateClientFor(factory, "user-123-test");
        using var otherUser = CreateClientFor(factory, "someone-else");

        using var created = await devUser.PostAsJsonAsync("/api/children", new CreateChildRequest("Ada"));
        using var otherCreated = await otherUser.PostAsJsonAsync("/api/children", new CreateChildRequest("Grace"));

        Assert.AreEqual(HttpStatusCode.Created, created.StatusCode);
        Assert.AreEqual(HttpStatusCode.Created, otherCreated.StatusCode);

        CollectionAssert.AreEqual(_expectedDevUserChildNames, await ListNamesAsync(devUser));
        CollectionAssert.AreEqual(_expectedOtherUserChildNames, await ListNamesAsync(otherUser));
    }

    private static HttpClient CreateClientFor(WebApplicationFactory<Program> factory, string userId)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", CreateAccessToken(userId));

        return client;
    }

    private static async Task<string[]> ListNamesAsync(HttpClient client)
    {
        var children = await client.GetFromJsonAsync<List<ChildResponse>>("/api/children");

        return [.. children!.Select(c => c.Name)];
    }

    // Each connection is opened per call by the app, so an in-memory database must be shared by name.
    private static string SharedMemoryDatabase() => $"Data Source=file:{Guid.NewGuid():N}?mode=memory&cache=shared";

    // Sqlite returns Guids as TEXT, which Dapper cannot convert by default (SQL Server returns real Guids).
    private sealed class GuidTypeHandler : SqlMapper.TypeHandler<Guid>
    {
        public override Guid Parse(object value) => Guid.Parse((string)value);

        public override void SetValue(IDbDataParameter parameter, Guid value) => parameter.Value = value.ToString();
    }

    [ClassInitialize]
    public static void RegisterSqliteGuidHandler(TestContext _) => SqlMapper.AddTypeHandler(new GuidTypeHandler());

    private sealed class SqliteConnectionFactory(string connectionString) : IDbConnectionFactory
    {
        public DbConnection Create() => new SqliteConnection(connectionString);
    }

    private static WebApplicationFactory<Program> CreateFactory(
        WebApplicationFactory<Program> baseFactory, SqliteConnection? connection = null) =>
        baseFactory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Development");
            builder.ConfigureAppConfiguration((_, configuration) =>
                configuration.AddInMemoryCollection(new Dictionary<string, string?>
                {
                    ["DevelopmentJwt:SigningKey"] = SigningKey
                }));
            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IDbConnectionFactory>();
                services.AddSingleton<IDbConnectionFactory>(
                    new SqliteConnectionFactory(connection?.ConnectionString ?? SharedMemoryDatabase()));
            });
        });

    private static string CreateAccessToken(string userId = "integration-test-user")
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            claims: [new Claim("sub", userId)],
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
