namespace Dfe.ManageEntitlementFunding.Web.Services;

using System.Net.Http.Headers;

using Duende.AccessTokenManagement.OpenIdConnect;
using Microsoft.AspNetCore.Authentication;

public class AuthHandler(
  IHttpContextAccessor httpContextAccessor,
  IConfiguration configuration,
  IWebHostEnvironment env,
  ILogger<AuthHandler> logger) : DelegatingHandler
{
    private readonly IHttpContextAccessor _httpContextAccessor = httpContextAccessor;
    private readonly IConfiguration _configuration = configuration;
    private readonly IWebHostEnvironment _env = env;

    protected override async Task<HttpResponseMessage> SendAsync(
      HttpRequestMessage request,
      CancellationToken cancellationToken)
    {
        var httpContext = _httpContextAccessor.HttpContext;

        if (httpContext?.User.Identity?.IsAuthenticated != true)
        {
            logger.LogWarning("Cannot call the API without an authenticated user session.");
            throw new AuthenticationFailureException("An authenticated user session is required.");
        }

        var forceRefresh = _env.IsDevelopment() && _configuration.GetValue<bool>("DfESignIn:ForceTokenRefresh");
        var token = await httpContext.GetUserAccessTokenAsync(
            new UserTokenRequestParameters { ForceTokenRenewal = forceRefresh },
            cancellationToken);

        if (!token.WasSuccessful(out var userToken))
        {
            logger.LogWarning("No user access token is available for the API request.");
            throw new AuthenticationFailureException("A DfE Sign-in access token could not be obtained.");
        }

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", userToken.AccessToken.ToString());
        return await base.SendAsync(request, cancellationToken);
    }
}
