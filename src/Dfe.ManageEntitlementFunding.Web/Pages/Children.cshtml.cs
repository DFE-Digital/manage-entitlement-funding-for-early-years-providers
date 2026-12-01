using System.ComponentModel.DataAnnotations;
using Dfe.ManageEntitlementFunding.Contracts.Children;
using Dfe.ManageEntitlementFunding.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Dfe.ManageEntitlementFunding.Web.Pages;

public class ChildrenModel(ChildApiClient client) : PageModel
{
    public IReadOnlyList<ChildResponse> Children { get; private set; } = [];

    [BindProperty, Required, StringLength(200)]
    public string Name { get; set; } = string.Empty;

    public async Task OnGetAsync(CancellationToken cancellationToken) =>
        Children = await client.ListAsync(cancellationToken);

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            Children = await client.ListAsync(cancellationToken);
            return Page();
        }

        await client.AddAsync(Name.Trim(), cancellationToken);

        return RedirectToPage();
    }
}
