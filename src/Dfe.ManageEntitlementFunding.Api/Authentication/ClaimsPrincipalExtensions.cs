using System.Security.Claims;
using System.Text.Json;
using Dfe.ManageEntitlementFunding.Api.Providers;

namespace Dfe.ManageEntitlementFunding.Api.Authentication
{
    public static class ClaimsPrincipalExtensions
    {
        public static string? GetUserId(this ClaimsPrincipal principal)
        {
            System.Diagnostics.Debug.WriteLine($"Getting user ID from claims. {principal}");
            return principal.FindFirst("sub")?.Value
            ?? principal.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        }

        /// <summary>
        /// Reads the organisation DfE Sign-in puts in the "organisation" claim (a JSON object) as a provider.
        /// </summary>
        public static IReadOnlyList<ProviderDetails> GetOrganisations(this ClaimsPrincipal principal)
        {
            var providers = new List<ProviderDetails>();

            foreach (var claim in principal.FindAll("organisation"))
            {
                try
                {
                    var organisation = JsonSerializer.Deserialize<DsiOrganisation>(claim.Value, _jsonOptions);

                    if (organisation is { Id: var id } && id != Guid.Empty)
                    {
                        providers.Add(new ProviderDetails(id, organisation.Name ?? string.Empty, organisation.Urn ?? string.Empty));
                    }
                }
                catch (JsonException)
                {
                    // ignore malformed claims
                }
            }

            return providers;
        }

        private static readonly JsonSerializerOptions _jsonOptions = new() { PropertyNameCaseInsensitive = true };

        private sealed record DsiOrganisation(Guid Id, string? Name, string? Urn);
    }
}
