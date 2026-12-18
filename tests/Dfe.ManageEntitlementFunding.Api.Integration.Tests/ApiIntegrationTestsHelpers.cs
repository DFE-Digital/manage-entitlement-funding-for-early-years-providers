using System.Net;
using System.Net.Http.Json;
using Dfe.ManageEntitlementFunding.Contracts.Children;

namespace Dfe.ManageEntitlementFunding.Api.Integration.Tests;

public static class ApiIntegrationTestsHelpers
{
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
