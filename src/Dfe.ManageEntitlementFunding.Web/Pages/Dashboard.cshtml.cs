using Dfe.ManageEntitlementFunding.Contracts.Providers;
using Dfe.ManageEntitlementFunding.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Dfe.ManageEntitlementFunding.Web.Pages;

[Authorize]
public class DashboardModel(ProviderApiClient providerApiClient) : PageModel
{
    public IEnumerable<ProviderSummaryResponse>? Providers { get; set; }

    public async Task<IActionResult> OnGetAsync()
    {
        Providers = await providerApiClient.GetUserProvidersAsync();

        if (!Providers.Any())
        {
            return RedirectToPage("/UnlinkedAccountHolding");
        }

        return Page();
    }
}
