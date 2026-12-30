using Dfe.ManageEntitlementFunding.Tests.E2e.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Playwright;
using Reqnroll;
using Reqnroll.BoDi;

namespace Dfe.ManageEntitlementFunding.Tests.E2e.Hooks;

[Binding]
internal sealed class PlaywrightSetupHooks
{
    private static TestSettings _settings = null!;
    private static IPlaywright? _playwrightInstance;
    private static IBrowser? _browser;
    private static LocalApps? _localApps;

    [BeforeTestRun]
    public static async Task BeforeTestRun()
    {
        var configuration = new ConfigurationBuilder()
            .SetBasePath(Directory.GetCurrentDirectory())
            .AddJsonFile("appsettings.Local.json", optional: true)
            .AddEnvironmentVariables()
            .Build();

        _settings = new TestSettings();
        configuration.GetSection(nameof(TestSettings)).Bind(_settings);

        if (string.IsNullOrEmpty(_settings.TestUrl))
        {
            _localApps = await LocalApps.StartAsync();
            _settings.TestUrl = LocalApps.WebUrl;
        }

        _playwrightInstance = await Playwright.CreateAsync();

        var launchOptions = BrowserTypeLaunchOptions();

        _browser = await LaunchBrowser(_settings, _playwrightInstance, launchOptions);
    }

    [BeforeScenario(Order = 0)]
    public static void RegisterGlobalInstances(IObjectContainer objectContainer)
    {
        objectContainer.RegisterInstanceAs(_settings);
        objectContainer.RegisterInstanceAs(_browser ?? throw new InvalidOperationException("The Playwright browser was not started."));
    }

    [AfterTestRun]
    public static async Task AfterTestRun()
    {
        if (_browser is not null)
        {
            await _browser.CloseAsync();
        }

        _playwrightInstance?.Dispose();

        if (_localApps is not null)
        {
            await _localApps.DisposeAsync();
        }
    }

    private static async Task<IBrowser> LaunchBrowser(TestSettings settings, IPlaywright playwright, BrowserTypeLaunchOptions launchOptions)
    {
        return settings.Browser.ToLowerInvariant() switch
        {
            "firefox" => await playwright.Firefox.LaunchAsync(launchOptions),
            "webkit" => await playwright.Webkit.LaunchAsync(launchOptions),
            _ => await playwright.Chromium.LaunchAsync(launchOptions)
        };
    }

    private static BrowserTypeLaunchOptions BrowserTypeLaunchOptions()
    {
        return new BrowserTypeLaunchOptions
        {
            Headless = _settings.Headless,
            SlowMo = _settings.SlowMo
        };
    }
}
