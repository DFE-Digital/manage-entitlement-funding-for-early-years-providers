namespace Dfe.ManageEntitlementFunding.Api.Providers.GetProvider;

public interface IGetProviderQueryHandler
{
    Task<ProviderDetails?> HandleAsync(
        GetProviderQuery query,
        CancellationToken cancellationToken);
}
