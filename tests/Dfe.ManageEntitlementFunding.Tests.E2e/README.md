# README

## Running the tests

The E2E suite uses Chromium and expects the local web app, API and mock identity provider
to be running. See the [local development setup](../../docs/reference/local-development-setup.md#run-e2e-tests)
for the devcontainer prerequisites and commands.

## Writing tests

### Locate your element

#### By ID

It is best practice to locate your elements by ID. You can add an ID to any element by adding the following attribute to the HTML

```shell
data-testid="start"
```

where "start" here is the ID you will target in your Step C## like this:

```shell
await page.GetByTestId("start");
```

#### By Role

You likely have multiple of one role on a page, so GetByRole is usually paired with a Name, specified via Options:

```shell
await page.GetByRole(AriaRole.Button, new PageGetByRoleOptions { Name = "Start now"});
```

#### Text Input Fields

If is a text field, it is recommended to use ByLabel like so:

```shell
await page.GetByLabel("Email Address");
```

#### Alternate methods

Other methods include by Text or by Role: [Playwright Docs - Locators](https://playwright.dev/dotnet/docs/locators)

### Actions on your located element

Common actions include to click, or fill, or to check is visible. Find more here: [Playwright Docs - Actions](https://playwright.dev/dotnet/docs/input)

#### Performing actions (aka: "When")

```shell
await page.GetByTestId("sign-in").ClickAsync();
await page.GetByRole(AriaRole.Textbox).FillAsync("Peter");
```

#### Confirming actions (aka: "Then")

```shell
await Expect(page).ToHaveTitleAsync(text);
await Expect(page.GetByText("DEV SESSION:")).ToBeVisibleAsync();
```
