namespace Dfe.ManageEntitlementFunding.Api.Providers.GetMyProviders;

public class GetMyProvidersQueryHandler : IGetMyProvidersQueryHandler
{
    public Task<IEnumerable<ProviderDetails>> HandleAsync(GetMyProvidersQuery query, CancellationToken cancellationToken)
    {
        return Task.FromResult<IEnumerable<ProviderDetails>>(query.Organisations);
    }
}
