using System.ComponentModel.DataAnnotations;
using Dfe.ManageEntitlementFunding.Web.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Dfe.ManageEntitlementFunding.Web.Pages;

public class NameOfChildModel(ChildApiClient client) : PageModel
{
    [BindProperty, StringLength(200)]
    [Required(ErrorMessage = "Enter the child's name")]
    public string Name { get; set; } = string.Empty;

    public void OnGet()
    {
    }
    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        // await client.AddAsync(Name.Trim(), cancellationToken);

        return RedirectToPage("/Children");
    }
}
