using Dfe.ManageEntitlementFunding.Api;
using Dfe.ManageEntitlementFunding.Api.Authentication;
using Dfe.ManageEntitlementFunding.Api.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddHttpContextAccessor();

var authentication = builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
});

var authority = builder.Configuration["DfESignIn:Authority"];
if (!Uri.TryCreate(authority, UriKind.Absolute, out var authorityUri)
    || authorityUri.Scheme != Uri.UriSchemeHttps)
{
    throw new InvalidOperationException("DfESignIn:Authority must be configured as an HTTPS URL.");
}

builder.Services.AddSingleton<IConfigurationManager<OpenIdConnectConfiguration>>(
    new ConfigurationManager<OpenIdConnectConfiguration>(
        $"{authorityUri.AbsoluteUri.TrimEnd('/')}/.well-known/openid-configuration",
        new OpenIdConnectConfigurationRetriever(),
        new HttpDocumentRetriever()));
builder.Services.AddMemoryCache();
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddHttpClient(DsiUserInfoAuthenticationHandler.HttpClientName, client =>
    client.Timeout = TimeSpan.FromSeconds(10));
authentication.AddScheme<AuthenticationSchemeOptions, DsiUserInfoAuthenticationHandler>(
    JwtBearerDefaults.AuthenticationScheme, _ => { });

builder.Services.SetUpApplication();

builder.Services.AddControllers();
builder.Services.AddOpenApi();
builder.Services.AddDbContext<FundingDbContext>(options =>
    options.UseSqlServer(builder.Configuration.GetConnectionString("Funding")
        ?? throw new InvalidOperationException("ConnectionStrings:Funding must be configured.")));
builder.Services.AddHealthChecks()
    .AddDbContextCheck<FundingDbContext>("database", tags: ["ready"]);

var app = builder.Build();

app.UseHttpsRedirection();
app.UseRouting();

app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health", new HealthCheckOptions
{
    Predicate = _ => false
});
app.MapHealthChecks("/health/ready", new HealthCheckOptions
{
    Predicate = registration => registration.Tags.Contains("ready")
});

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
}

app.Run();

public partial class Program;
