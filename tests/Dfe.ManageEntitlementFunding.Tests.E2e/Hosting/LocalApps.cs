extern alias Web;

using Dfe.ManageEntitlementFunding.Api.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dfe.ManageEntitlementFunding.Tests.E2e.Hosting;

/// <summary>
/// Runs the API and web app in this process over HTTPS on the same ports as their launch profiles,
/// so the API URL, allowed origins and mock OIDC redirects match a `just run` session.
/// </summary>
internal sealed class LocalApps : IAsyncDisposable
{
    public const string WebUrl = "https://localhost:7191/";
    private const int ApiPort = 7168;
    private const int WebPort = 7191;

    private readonly List<IAsyncDisposable> _apps = [];

    private LocalApps()
    {
    }

    public static async Task<LocalApps> StartAsync()
    {
        var apps = new LocalApps();
        try
        {
            var api = apps.Start(new LocalApp<Program>(ApiPort, ApiSettings()));
            await using (var scope = api.Services.CreateAsyncScope())
            {
                await scope.ServiceProvider.GetRequiredService<FundingDbContext>().Database.MigrateAsync();
            }

            apps.Start(new LocalApp<Web::Dfe.ManageEntitlementFunding.Web.Pages.IndexModel>(WebPort, []));
            return apps;
        }
        catch
        {
            await apps.DisposeAsync();
            throw;
        }
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var app in Enumerable.Reverse(_apps))
        {
            await app.DisposeAsync();
        }

        _apps.Clear();
    }

    private LocalApp<T> Start<T>(LocalApp<T> app) where T : class
    {
        _apps.Add(app);
        app.UseKestrel(options => options.ListenLocalhost(app.Port, listen => listen.UseHttps()));
        app.StartServer();
        return app;
    }

    private static Dictionary<string, string?> ApiSettings()
    {
        if (!string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ConnectionStrings__Funding")))
        {
            return [];
        }

        // Outside the devcontainer, use the SQL Server that `just deps-up` started, as the devcontainer does.
        var password = DevcontainerPassword()
            ?? throw new InvalidOperationException(
                "Set ConnectionStrings__Funding, or run `just deps-up` to create .devcontainer/.env and start SQL Server.");

        return new Dictionary<string, string?>
        {
            ["ConnectionStrings:Funding"] =
                $"Server=localhost;Database=Funding;User ID=sa;Password={password};Encrypt=True;TrustServerCertificate=True"
        };
    }

    private static string? DevcontainerPassword()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var envFile = Path.Combine(directory.FullName, ".devcontainer", ".env");
            if (File.Exists(envFile))
            {
                const string prefix = "MSSQL_SA_PASSWORD=";
                return File.ReadLines(envFile)
                    .FirstOrDefault(line => line.StartsWith(prefix, StringComparison.Ordinal))?[prefix.Length..];
            }
        }

        return null;
    }

    private sealed class LocalApp<TEntryPoint>(int port, Dictionary<string, string?> settings)
        : WebApplicationFactory<TEntryPoint> where TEntryPoint : class
    {
        public int Port => port;

        protected override IHost CreateHost(IHostBuilder builder)
        {
            builder.ConfigureHostConfiguration(config => config.AddInMemoryCollection(settings));
            return base.CreateHost(builder);
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment(Environments.Development);
        }
    }
}
