using Dfe.ManageEntitlementFunding.Contracts.Children;
using Dfe.ManageEntitlementFunding.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Dfe.ManageEntitlementFunding.Web.Pages;

public class ChildrenModel(ChildApiClient client, ProviderApiClient providerApiClient) : PageModel
{
    public IReadOnlyList<ChildResponse> Children { get; private set; } = [];
    public string ProviderName { get; private set; } = "Provider Name Here";

    public async Task OnGetAsync(CancellationToken cancellationToken)
    {
        var providers = (await providerApiClient.GetUserProvidersAsync(cancellationToken)).ToList();
        var name = providers.FirstOrDefault()?.ProviderName;
        if (!string.IsNullOrWhiteSpace(name))
        {
            ProviderName = name;
        }
        Children = await client.ListAsync(cancellationToken);
    }

    public async Task<IActionResult> OnPostAsync(Guid userId, CancellationToken cancellationToken)
    {
        await client.DeleteAsync([userId], cancellationToken);

        return RedirectToPage();
    }
}
