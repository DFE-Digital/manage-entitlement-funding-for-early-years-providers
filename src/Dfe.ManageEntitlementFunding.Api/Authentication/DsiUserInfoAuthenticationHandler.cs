using System.IdentityModel.Tokens.Jwt;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Protocols;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;

namespace Dfe.ManageEntitlementFunding.Api.Authentication;

public sealed class DsiUserInfoAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    IHttpClientFactory httpClientFactory,
    IConfigurationManager<OpenIdConnectConfiguration> configurationManager,
    IMemoryCache cache,
    TimeProvider timeProvider,
    IHostEnvironment env) : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    public const string HttpClientName = "DfESignInUserInfo";
    private static readonly TimeSpan _cacheLifetime = TimeSpan.FromMinutes(5);
    private bool _upstreamUnavailable;

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        var authorization = Request.Headers.Authorization;
        if (authorization.Count == 0)
        {
            return AuthenticateResult.NoResult();
        }

        if (authorization.Count != 1
            || !AuthenticationHeaderValue.TryParse(authorization[0], out var header)
            || !string.Equals(header.Scheme, "Bearer", StringComparison.OrdinalIgnoreCase)
            || string.IsNullOrWhiteSpace(header.Parameter))
        {
            Logger.LogWarning("Missing or malformed DfE Sign-in bearer credential.");
            return AuthenticateResult.Fail("A bearer access token is required.");
        }

        var accessToken = header.Parameter;
        var cacheKey = $"dsi-userinfo:{Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(accessToken)))}";
        if (cache.TryGetValue<CachedUserInfo>(cacheKey, out var cached)
            && cached is not null && cached.ExpiresUtc > timeProvider.GetUtcNow())
        {
            return Authenticate(cached.Claims);
        }

        try
        {
            OpenIdConnectConfiguration configuration;
            try
            {
                configuration = await configurationManager.GetConfigurationAsync(Context.RequestAborted);
            }
            catch (InvalidOperationException exception)
            {
                return UpstreamFailure(exception);
            }

            if (!Uri.TryCreate(configuration.UserInfoEndpoint, UriKind.Absolute, out var endpoint)
                || (endpoint.Scheme != Uri.UriSchemeHttps
                    && !(env.IsDevelopment()
                        && endpoint.Scheme == Uri.UriSchemeHttp
                        && endpoint.IsLoopback)))
            {
                return UpstreamFailure(new InvalidOperationException(
                    "DfE Sign-in discovery must supply an HTTPS UserInfo endpoint, or an HTTP loopback endpoint in Development."));
            }

            using var client = httpClientFactory.CreateClient(HttpClientName);
            using var request = new HttpRequestMessage(HttpMethod.Get, endpoint);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
            request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
            using var response = await client.SendAsync(request, Context.RequestAborted);

            if (response.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                Logger.LogWarning("DfE Sign-in rejected the access token.");
                return AuthenticateResult.Fail("DfE Sign-in rejected the access token.");
            }

            response.EnsureSuccessStatusCode();
            await using var stream = await response.Content.ReadAsStreamAsync(Context.RequestAborted);
            using var document = await JsonDocument.ParseAsync(stream, cancellationToken: Context.RequestAborted);
            var userInfo = document.RootElement;
            if (userInfo.ValueKind != JsonValueKind.Object
                || !userInfo.TryGetProperty("sub", out var subject)
                || subject.ValueKind != JsonValueKind.String
                || string.IsNullOrWhiteSpace(subject.GetString()))
            {
                Logger.LogWarning("DfE Sign-in UserInfo did not contain a valid subject.");
                return AuthenticateResult.Fail("DfE Sign-in UserInfo did not contain a valid subject.");
            }

            var claims = new List<Claim> { new("sub", subject.GetString()!) };
            foreach (var name in new[] { "email", "given_name", "family_name" })
            {
                if (userInfo.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String)
                {
                    claims.Add(new Claim(name, value.GetString()!));
                }
            }

            if (userInfo.TryGetProperty("organisation", out var organisation)
                && organisation.ValueKind != JsonValueKind.Null)
            {
                if (organisation.ValueKind != JsonValueKind.Object)
                {
                    Logger.LogWarning("DfE Sign-in UserInfo contained an invalid organisation.");
                    return AuthenticateResult.Fail("DfE Sign-in UserInfo contained an invalid organisation.");
                }

                claims.Add(new Claim("organisation", organisation.GetRawText(), JsonClaimValueTypes.Json));
            }

            var claimArray = claims.ToArray();
            // An opaque token has no locally verifiable expiry; this deliberately bounds stale authentication to five minutes.
            cache.Set(cacheKey, new CachedUserInfo(claimArray, timeProvider.GetUtcNow().Add(_cacheLifetime)), _cacheLifetime);
            return Authenticate(claimArray);
        }
        catch (HttpRequestException exception)
        {
            return UpstreamFailure(exception);
        }
        catch (OperationCanceledException exception) when (!Context.RequestAborted.IsCancellationRequested)
        {
            return UpstreamFailure(exception);
        }
        catch (JsonException exception)
        {
            return UpstreamFailure(exception);
        }
    }

    protected override Task HandleChallengeAsync(AuthenticationProperties properties)
    {
        Response.StatusCode = _upstreamUnavailable
            ? StatusCodes.Status503ServiceUnavailable
            : StatusCodes.Status401Unauthorized;
        if (!_upstreamUnavailable)
        {
            Response.Headers.WWWAuthenticate = "Bearer";
        }

        return Task.CompletedTask;
    }

    private AuthenticateResult Authenticate(IEnumerable<Claim> claims) =>
        AuthenticateResult.Success(new AuthenticationTicket(
            new ClaimsPrincipal(new ClaimsIdentity(claims, Scheme.Name)), Scheme.Name));

    private AuthenticateResult UpstreamFailure(Exception exception)
    {
        _upstreamUnavailable = true;
        Logger.LogError(exception, "DfE Sign-in UserInfo verification is unavailable.");
        return AuthenticateResult.Fail("DfE Sign-in UserInfo verification is unavailable.");
    }

    private sealed record CachedUserInfo(Claim[] Claims, DateTimeOffset ExpiresUtc);
}
