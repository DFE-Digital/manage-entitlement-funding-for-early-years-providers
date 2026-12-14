namespace Dfe.ManageEntitlementFunding.Web.Services;

using System.Net.Http.Headers;

using Duende.AccessTokenManagement.OpenIdConnect;
using Microsoft.AspNetCore.Authentication;

public class AuthHandler(
  IHttpContextAccessor httpContextAccessor,
  ILogger<AuthHandler> logger) : DelegatingHandler
{
    private readonly IHttpContextAccessor _httpContextAccessor = httpContextAccessor;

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

        var token = await httpContext.GetUserAccessTokenAsync(
            ct: cancellationToken);

        if (!token.WasSuccessful(out var userToken, out var failure))
        {
            logger.LogWarning("No user access token is available for the API request. Error: {Error}", failure.Error);
            if (failure.Error == "invalid_grant")
            {
                throw new ReauthenticationRequiredException();
            }

            throw new AuthenticationFailureException("A DfE Sign-in access token could not be obtained.");
        }

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", userToken.AccessToken.ToString());
        return await base.SendAsync(request, cancellationToken);
    }
}
