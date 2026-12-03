namespace Dfe.ManageEntitlementFunding.Api.Providers;

public record ProviderDetails(
  Guid ProviderId,
  string ProviderName,
  string Urn);
