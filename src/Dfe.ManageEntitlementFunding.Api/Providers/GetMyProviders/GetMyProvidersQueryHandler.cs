namespace Dfe.ManageEntitlementFunding.Api.Providers.GetMyProviders;

public class GetMyProvidersQueryHandler : IGetMyProvidersQueryHandler
{
    public Task<IEnumerable<ProviderDetails>> HandleAsync(GetMyProvidersQuery query, CancellationToken cancellationToken)
    {
        ProviderDetails testProvider = new ProviderDetails(Guid.NewGuid(), "Bright Stars Nursery", "123-URN-456");
        return Task.FromResult<IEnumerable<ProviderDetails>>([testProvider]);
        // return Task.FromResult(Array.Empty<ProviderDetails>().AsEnumerable());
    }
}
