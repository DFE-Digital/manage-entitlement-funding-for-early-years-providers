using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Dfe.ManageEntitlementFunding.Web.Pages;

public class SignOutModel(IConfiguration configuration) : PageModel
{
    // POST only, so that sign-out can't be triggered by a link or image (antiforgery is validated for Razor Page posts)
    public IActionResult OnGet() => RedirectToPage("/Index");

    public IActionResult OnPost()
    {
        var properties = new AuthenticationProperties { RedirectUri = Url.Page("/Index") };

        // With DfE Sign-in, also end the session at the identity provider
        return string.IsNullOrEmpty(configuration["DfESignIn:Authority"])
            ? SignOut(properties, CookieAuthenticationDefaults.AuthenticationScheme)
            : SignOut(properties, CookieAuthenticationDefaults.AuthenticationScheme, OpenIdConnectDefaults.AuthenticationScheme);
    }
}
