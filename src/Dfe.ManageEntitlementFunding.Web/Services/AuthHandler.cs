namespace Dfe.ManageEntitlementFunding.Web.Services;

using System.IdentityModel.Tokens.Jwt;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Text;

using Duende.AccessTokenManagement.OpenIdConnect;
using Microsoft.AspNetCore.Authentication;
using Microsoft.IdentityModel.Tokens;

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
        var isDsiConfigured = !string.IsNullOrEmpty(_configuration["DfESignIn:Authority"]);

        if (_env.IsDevelopment() && !isDsiConfigured)
        {
            return await PropagateDevelopmentToken(request, cancellationToken);
        }

        return await PropagateAccessToken(request, cancellationToken);
    }

    private async Task<HttpResponseMessage> PropagateAccessToken(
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

    private async Task<HttpResponseMessage> PropagateDevelopmentToken(
      HttpRequestMessage request,
       CancellationToken cancellationToken)
    {
        var httpContext = _httpContextAccessor.HttpContext;

        if (httpContext?.User.Identity?.IsAuthenticated == true)
        {
            var userId = httpContext.User.FindFirst("sub")?.Value
                      ?? httpContext.User.FindFirst(ClaimTypes.NameIdentifier)?.Value;

            if (!string.IsNullOrEmpty(userId))
            {
                var signingKey = _configuration["DevelopmentJwt:SigningKey"]
                      ?? throw new InvalidOperationException("Development JWT signing key is not configured.");

                var devToken = CreateDevelopmentJwt(userId, signingKey);

                request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", devToken);
            }
        }

        return await base.SendAsync(request, cancellationToken);
    }

    private static string CreateDevelopmentJwt(
    string userId,
    string signingKey)
    {
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(signingKey));

        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var token = new JwtSecurityToken(
          claims:
          [
            new Claim("sub", userId),
        new Claim(ClaimTypes.NameIdentifier, userId)
          ],
          expires: DateTime.UtcNow.AddHours(1),
          signingCredentials: credentials);

        return new JwtSecurityTokenHandler().WriteToken(token);
    }
}
