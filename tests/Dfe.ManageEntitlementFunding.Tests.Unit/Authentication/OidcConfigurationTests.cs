extern alias Web;

using System.Net;
using Dfe.ManageEntitlementFunding.Api.Authentication;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;
using WebEntryPoint = Web::Dfe.ManageEntitlementFunding.Web.Pages.IndexModel;

namespace Dfe.ManageEntitlementFunding.Tests.Unit.Authentication;

[TestClass]
public sealed class OidcConfigurationTests
{
    [TestMethod]
    [DataRow("Development", "")]
    [DataRow("Production", "")]
    [DataRow("Development", "http://localhost:5284/default")]
    [DataRow("Production", "http://identity.example.test")]
    public void MissingOrHttpAuthority_FailsStartupInBothApps(string environment, string authority)
    {
        using var api = new StartupFactory<Program>(environment, authority);
        using var web = new StartupFactory<WebEntryPoint>(environment, authority);

        var apiException = Assert.ThrowsExactly<InvalidOperationException>(() => api.CreateClient());
        var webException = Assert.ThrowsExactly<InvalidOperationException>(() => web.CreateClient());

        StringAssert.Contains(apiException.Message, "DfESignIn:Authority must be configured as an HTTPS URL");
        StringAssert.Contains(webException.Message, "DfESignIn:Authority must be configured as an HTTPS URL");
    }

    [TestMethod]
    [DataRow("", "test-secret")]
    [DataRow("test-client", " ")]
    public void Web_WithoutClientCredentials_FailsStartup(string clientId, string clientSecret)
    {
        using var web = new StartupFactory<WebEntryPoint>(
            Environments.Development, clientId: clientId, clientSecret: clientSecret);

        var exception = Assert.ThrowsExactly<InvalidOperationException>(() => web.CreateClient());

        StringAssert.Contains(exception.Message, "DfESignIn:ClientId and DfESignIn:ClientSecret must be configured");
    }

    [TestMethod]
    [DataRow("Development", "https://localhost:7284/default")]
    [DataRow("Staging", "https://identity.example.test")]
    [DataRow("Production", "https://identity.example.test")]
    public async Task HttpsOidc_UsesSameAuthenticationWithoutLegacyLogin(string environment, string authority)
    {
        await using var api = new StartupFactory<Program>(environment, authority);
        await using var web = new StartupFactory<WebEntryPoint>(environment, authority);
        using var apiClient = api.CreateClient();
        using var webClient = web.CreateClient();

        using var apiResponse = await apiClient.GetAsync("/health");
        using var webResponse = await webClient.GetAsync("/");
        using var legacyLogin = await webClient.GetAsync("/DevLogin");
        using var loginContent = new FormUrlEncodedContent(
            new Dictionary<string, string> { ["SubjectId"] = "arbitrary-user" });
        using var legacyLoginPost = await webClient.PostAsync("/DevLogin", loginContent);

        Assert.AreEqual(HttpStatusCode.OK, apiResponse.StatusCode);
        Assert.AreEqual(HttpStatusCode.OK, webResponse.StatusCode);
        Assert.AreEqual(HttpStatusCode.NotFound, legacyLogin.StatusCode);
        Assert.AreEqual(HttpStatusCode.MethodNotAllowed, legacyLoginPost.StatusCode);
        Assert.IsFalse(legacyLoginPost.Headers.Contains("Set-Cookie"));

        var apiScheme = await api.Services.GetRequiredService<IAuthenticationSchemeProvider>()
            .GetSchemeAsync(JwtBearerDefaults.AuthenticationScheme);
        var webChallenge = await web.Services.GetRequiredService<IAuthenticationSchemeProvider>()
            .GetDefaultChallengeSchemeAsync();
        var options = web.Services.GetRequiredService<IOptionsMonitor<OpenIdConnectOptions>>()
            .Get(OpenIdConnectDefaults.AuthenticationScheme);

        Assert.AreEqual(typeof(DsiUserInfoAuthenticationHandler), apiScheme?.HandlerType);
        Assert.AreEqual(OpenIdConnectDefaults.AuthenticationScheme, webChallenge?.Name);
        Assert.IsTrue(options.RequireHttpsMetadata);
    }

    private sealed class StartupFactory<TEntryPoint>(
        string environment,
        string authority = "https://identity.example.test",
        string clientId = "test-client",
        string clientSecret = "test-secret")
        : WebApplicationFactory<TEntryPoint> where TEntryPoint : class
    {
        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.ConfigureHostConfiguration(config => config.AddInMemoryCollection(
                new Dictionary<string, string?>
                {
                    [HostDefaults.EnvironmentKey] = environment,
                    ["DevelopmentBasicAuthEnabled"] = "false",
                    ["DfESignIn:Authority"] = authority,
                    ["DfESignIn:ClientId"] = clientId,
                    ["DfESignIn:ClientSecret"] = clientSecret,
                    ["ConnectionStrings:Funding"] = "Server=localhost;Database=Funding;Integrated Security=true;TrustServerCertificate=true"
                }));

            return base.CreateHost(builder);
        }
    }
}
