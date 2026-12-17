using System.Text.RegularExpressions;
using Microsoft.Playwright;
using Reqnroll;
using static Microsoft.Playwright.Assertions;

namespace Dfe.ManageEntitlementFunding.Tests.E2e.Steps;

[Binding]
internal sealed class LoginSteps(IPage page)
{
    [When("I enter the developer log in details")]
    public async Task WhenIEnterTheDeveloperLogInDetails()
    {
        await page.GetByPlaceholder("Enter any user/subject").FillAsync("jane.doe");
    }

    [When("I click to start")]
    public async Task WhenIClickToStart()
    {
        await page.GetByTestId("start").ClickAsync();
    }

    [When("I click the sign in button")]
    public async Task WhenIClickTheLogInButton()
    {
        await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Sign-in" }).ClickAsync();
    }

    [When("I log in")]
    public async Task WhenILogIn()
    {
        await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Start now" }).ClickAsync();
        await WhenIEnterTheDeveloperLogInDetails();
        await WhenIClickTheLogInButton();
    }

    [Then("I can see the log in fields")]
    public async Task ThenICanSeeTheLogInFields()
    {
        await Expect(page.GetByPlaceholder("Enter any user/subject")).ToBeVisibleAsync();
    }

    [Then("I am signed in as the developer user")]
    public async Task ThenIAmSignedInAsTheDeveloperUser()
    {
        await Expect(page).ToHaveURLAsync(new Regex("/Dashboard$"));
        await Expect(page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Sign out" })).ToBeVisibleAsync();
    }

    [Then("I can see the sign in button")]
    public async Task ThenICanSeeTheLogInButton()
    {
        await Expect(page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Sign-in" })).ToBeVisibleAsync();
    }

    [Then("I am taken to DfE Sign-in")]
    public async Task ThenIAmTakenToDfESignIn()
    {
        await Expect(page).ToHaveURLAsync(new Regex(@"^https://[^/]*signin\.education\.gov\.uk/"));
    }
}
