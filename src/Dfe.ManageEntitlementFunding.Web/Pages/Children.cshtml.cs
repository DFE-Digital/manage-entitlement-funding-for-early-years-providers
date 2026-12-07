using Dfe.ManageEntitlementFunding.Contracts.Children;
using Dfe.ManageEntitlementFunding.Web.Services;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Dfe.ManageEntitlementFunding.Web.Pages;

public class ChildrenModel(ChildApiClient client) : PageModel
{
    public IReadOnlyList<ChildResponse> Children { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken cancellationToken) =>
        Children = await client.ListAsync(cancellationToken);

}
