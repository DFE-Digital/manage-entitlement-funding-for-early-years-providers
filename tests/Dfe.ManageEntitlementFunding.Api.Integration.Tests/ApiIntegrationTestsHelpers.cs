using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Security.Claims;
using System.Text;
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
using Microsoft.IdentityModel.Tokens;

namespace Dfe.ManageEntitlementFunding.Api.Integration.Tests;

public static class ApiIntegrationTestsHelpers
{
    public const string SigningKey = "integration-test-signing-key-with-at-least-32-bytes";

    public static string CreateAccessToken(string userId = "integration-test-user")
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(SigningKey));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            claims: [new Claim("sub", userId)],
            expires: DateTime.UtcNow.AddMinutes(5),
            signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }

    public static WebApplicationFactory<Program> CreateFactory(WebApplicationFactory<Program> baseFactory, SqliteConnection? connection = null) =>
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

    public static HttpClient CreateClientFor(WebApplicationFactory<Program> factory, string userId)
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions
        {
            BaseAddress = new Uri("https://localhost")
        });
        client.DefaultRequestHeaders.Authorization =
            new AuthenticationHeaderValue("Bearer", ApiIntegrationTestsHelpers.CreateAccessToken(userId));

        return client;
    }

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
