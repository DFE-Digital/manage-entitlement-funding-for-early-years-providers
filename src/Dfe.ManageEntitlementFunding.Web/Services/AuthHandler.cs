namespace Dfe.ManageEntitlementFunding.Web.Services;

using System.Net;
using System.Net.Http.Headers;

using Duende.AccessTokenManagement.OpenIdConnect;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;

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

            var session = await httpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            if (session.Succeeded &&
                string.IsNullOrEmpty(session.Properties?.GetTokenValue("access_token")) &&
                string.IsNullOrEmpty(session.Properties?.GetTokenValue("refresh_token")))
            {
                logger.LogWarning("The authenticated session has no saved access or refresh token.");
                throw new ReauthenticationRequiredException();
            }

            throw new AuthenticationFailureException("A DfE Sign-in access token could not be obtained.");
        }

        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", userToken.AccessToken.ToString());
        var response = await base.SendAsync(request, cancellationToken);
        if (response.StatusCode == HttpStatusCode.Unauthorized)
        {
            response.Dispose();
            logger.LogWarning("The API rejected the DfE Sign-in access token.");
            throw new ReauthenticationRequiredException();
        }

        return response;
    }
}
