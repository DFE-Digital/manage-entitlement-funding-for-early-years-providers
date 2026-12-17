using Dfe.ManageEntitlementFunding.Contracts.Children;

namespace Dfe.ManageEntitlementFunding.Web.Services;

public class ChildApiClient(HttpClient httpClient)
{
    public async Task<IReadOnlyList<ChildResponse>> ListAsync(CancellationToken cancellationToken = default) =>
        await httpClient.GetFromJsonAsync<List<ChildResponse>>("/api/children", cancellationToken) ?? [];

    public async Task AddAsync(string name, CancellationToken cancellationToken = default)
    {
        using var response = await httpClient.PostAsJsonAsync("/api/children", new CreateChildRequest(name), cancellationToken);
        response.EnsureSuccessStatusCode();
    }

    public async Task DeleteAsync(IEnumerable<Guid> userIds, CancellationToken cancellationToken = default)
    {
        using var request = new HttpRequestMessage(HttpMethod.Delete, "/api/children");
        request.Content = JsonContent.Create(new DeleteChildrenRequest(userIds));

        using var response = await httpClient.SendAsync(request, cancellationToken);
        response.EnsureSuccessStatusCode();
    }
}
