namespace Dfe.ManageEntitlementFunding.Api.Providers.GetMyProviders;

public record GetMyProvidersQuery(
    string UserId,
    IReadOnlyList<ProviderDetails> Organisations
);
