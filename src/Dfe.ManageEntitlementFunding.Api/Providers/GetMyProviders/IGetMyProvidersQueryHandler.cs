namespace Dfe.ManageEntitlementFunding.Api.Providers.GetMyProviders;

public interface IGetMyProvidersQueryHandler
{
    Task<IEnumerable<ProviderDetails>> HandleAsync(
        GetMyProvidersQuery query,
        CancellationToken cancellationToken);
}
