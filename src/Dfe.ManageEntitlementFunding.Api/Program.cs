using System.IdentityModel.Tokens.Jwt;
using System.Text;
using Dfe.ManageEntitlementFunding.Api.Authentication;
using Dfe.ManageEntitlementFunding.Api.Data;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

var builder = WebApplication.CreateBuilder(args);

if (!builder.Environment.IsDevelopment() && builder.Configuration["DevelopmentJwt:SigningKey"] is not null)
{
    throw new InvalidOperationException("DevelopmentJwt:SigningKey must not be configured outside Development.");
}

builder.Services.AddHttpContextAccessor();

// Prevent default claim remapping
JwtSecurityTokenHandler.DefaultInboundClaimTypeMap.Clear();

var authentication = builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
});

if (builder.Environment.IsDevelopment() && string.IsNullOrEmpty(builder.Configuration["DfESignIn:Authority"]))
{
    authentication.AddJwtBearer(options =>
    {
        var signingKey = builder.Configuration["DevelopmentJwt:SigningKey"]
                ?? throw new InvalidOperationException("Development JWT signing key not configured");

        options.RequireHttpsMetadata = false;

        options.TokenValidationParameters =
            new TokenValidationParameters
            {
                ValidateIssuer = false,
                ValidateAudience = false,

                ValidateLifetime = true,

                ValidateIssuerSigningKey = true,

                IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey))
            };
        options.Events = new JwtBearerEvents
        {
            OnAuthenticationFailed = context =>
            {
                context.HttpContext.RequestServices.GetRequiredService<ILoggerFactory>()
                    .CreateLogger("JwtBearer")
                    .LogWarning(context.Exception, "JWT validation failed: {Message}", context.Exception.Message);
                return Task.CompletedTask;
            }
        };
    });
}
else
{
    var authority = builder.Configuration["DfESignIn:Authority"];
    var isDevelopmentLoopbackAuthority = builder.Environment.IsDevelopment()
        && Uri.TryCreate(authority, UriKind.Absolute, out var authorityUri)
        && authorityUri.Scheme == Uri.UriSchemeHttp
        && authorityUri.IsLoopback;

    if (!Uri.TryCreate(authority, UriKind.Absolute, out var validatedAuthorityUri)
        || (validatedAuthorityUri.Scheme != Uri.UriSchemeHttps && !isDevelopmentLoopbackAuthority))
    {
        throw new InvalidOperationException(
            "DfESignIn:Authority must be configured as an HTTPS URL, or an HTTP loopback URL in Development.");
    }

    builder.Services.AddSingleton<IConfigurationManager<OpenIdConnectConfiguration>>(
        new ConfigurationManager<OpenIdConnectConfiguration>(
            $"{validatedAuthorityUri.AbsoluteUri.TrimEnd('/')}/.well-known/openid-configuration",
            new OpenIdConnectConfigurationRetriever(),
            new HttpDocumentRetriever { RequireHttps = !isDevelopmentLoopbackAuthority }));
    builder.Services.AddMemoryCache();
    builder.Services.AddSingleton(TimeProvider.System);
    builder.Services.AddHttpClient(DsiUserInfoAuthenticationHandler.HttpClientName, client =>
        client.Timeout = TimeSpan.FromSeconds(10));
    authentication.AddScheme<AuthenticationSchemeOptions, DsiUserInfoAuthenticationHandler>(
        JwtBearerDefaults.AuthenticationScheme, _ => { });
}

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
