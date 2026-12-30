using System.Diagnostics.CodeAnalysis;

namespace Dfe.ManageEntitlementFunding.Tests.E2e;

[SuppressMessage("ReSharper", "UnusedAutoPropertyAccessor.Global")]
[SuppressMessage("ReSharper", "AutoPropertyCanBeMadeGetOnly.Global")]
internal sealed class TestSettings
{
    // When empty, the tests run the API and web app in-process and target the local web app.
    public string TestUrl { get; set; } = string.Empty;
    public string BasicAuthPassword { get; set; } = string.Empty;
    public string Browser { get; set; } = "chromium";
    public bool Headless { get; set; } = true;
    public int SlowMo { get; set; }
    public string UserAgent { get; set; } = "playwright-e2e";
}
