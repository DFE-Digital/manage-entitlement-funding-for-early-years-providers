namespace Dfe.ManageEntitlementFunding.Api.Providers.GetProvider;

public record GetProviderQuery(
    string UserId,
    Guid ProviderId
);
