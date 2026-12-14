using Dfe.ManageEntitlementFunding.Web;
using Dfe.ManageEntitlementFunding.Web.Services;
using Duende.AccessTokenManagement.OpenIdConnect;
using GovUk.Frontend.AspNetCore;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Authentication.OpenIdConnect;

var builder = WebApplication.CreateBuilder(args);

ConfigureAuthentication(builder);

builder.Services.AddHttpContextAccessor();
builder.Services.AddTransient<AuthHandler>();

builder.Services.AddHttpClient<ProviderApiClient>(client =>
{
    var apiBaseUrl = builder.Configuration["ApiBaseUrl"] ?? "https://localhost:7168";
    client.BaseAddress = new Uri(apiBaseUrl);

    client.Timeout = builder.Environment.IsDevelopment()
    ? Timeout.InfiniteTimeSpan // helps with debugging!
    : TimeSpan.FromSeconds(10);
})
.AddHttpMessageHandler<AuthHandler>();

builder.Services.AddHttpClient<ChildApiClient>(client =>
    client.BaseAddress = new Uri(builder.Configuration["ApiBaseUrl"] ?? "https://localhost:7168"))
    .AddHttpMessageHandler<AuthHandler>();

var allowedOrigins = builder.Configuration.GetSection("AllowedOrigins").Get<string[]>() ?? [];

builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowWebClient", policy =>
    {
        if (allowedOrigins.Length > 0)
        {
            policy.WithOrigins(allowedOrigins)
            .AllowAnyHeader()
            .AllowAnyMethod()
            .AllowCredentials();
        }
    });
});

// Add services to the container.   
builder.Services.AddRazorPages(options =>
{
    options.Conventions.AuthorizeFolder("/");
});

builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-XSRF-TOKEN";
});

builder.Services.AddGovUkFrontend();

var app = builder.Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error");
    // The default HSTS value is 30 days. You may want to change this for production scenarios, see https://aka.ms/aspnetcore-hsts.
    app.UseHsts();
}

app.UseHttpsRedirection();
app.UseDevelopmentAuth();

app.UseRouting();
app.UseCors("AllowWebClient");

app.UseAuthentication();
app.UseAuthorization();

app.UseGovUkFrontend();

app.UseStaticFiles();

// Map root favicon requests to the GDS asset location
app.MapGet("/favicon.ico", async context =>
{
    context.Response.Redirect("/assets/images/favicon.ico", permanent: true);
});

app.MapStaticAssets();
app.MapRazorPages()
   .WithStaticAssets();

app.Run();

static void ConfigureAuthentication(WebApplicationBuilder builder)
{
    var authority = builder.Configuration["DfESignIn:Authority"];
    if (!Uri.TryCreate(authority, UriKind.Absolute, out var authorityUri)
        || authorityUri.Scheme != Uri.UriSchemeHttps)
    {
        throw new InvalidOperationException("DfESignIn:Authority must be configured as an HTTPS URL.");
    }

    if (string.IsNullOrWhiteSpace(builder.Configuration["DfESignIn:ClientId"])
        || string.IsNullOrWhiteSpace(builder.Configuration["DfESignIn:ClientSecret"]))
    {
        throw new InvalidOperationException("DfESignIn:ClientId and DfESignIn:ClientSecret must be configured.");
    }

    builder.Services.AddAuthentication(options =>
    {
        options.DefaultScheme = CookieAuthenticationDefaults.AuthenticationScheme;
        options.DefaultChallengeScheme = OpenIdConnectDefaults.AuthenticationScheme;
    })
    .AddCookie(CookieAuthenticationDefaults.AuthenticationScheme, options =>
    {
        options.LoginPath = "/Dashboard";
        options.AccessDeniedPath = "/UnlinkedAccountHolding"; // holding page for unlinked user identities
    })
    .AddOpenIdConnect(OpenIdConnectDefaults.AuthenticationScheme, options =>
    {
        options.Authority = authority;
        options.ClientId = builder.Configuration["DfESignIn:ClientId"];
        options.ClientSecret = builder.Configuration["DfESignIn:ClientSecret"];
        options.ResponseType = "code";

        // For consistency with other services that use DfE Sign-in
        options.CallbackPath = "/auth/cb";

        options.SaveTokens = true; // saves access_token in authentication session
        options.Scope.Add("openid");
        options.Scope.Add("profile");
        options.Scope.Add("email");
        options.Scope.Add("organisation");
        options.Scope.Add("offline_access"); // required for a refresh token
    });

    // Refreshes the saved access token using the refresh token when it nears expiry
    builder.Services.AddOpenIdConnectAccessTokenManagement();
}
