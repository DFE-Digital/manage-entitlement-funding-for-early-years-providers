using Dfe.ManageEntitlementFunding.Domain.Children;

namespace Dfe.ManageEntitlementFunding.Application.Children;

public record GetChildrenQuery(string UserId);

public interface IGetChildrenQueryHandler
{
    Task<IReadOnlyList<Child>> HandleAsync(GetChildrenQuery query, CancellationToken cancellationToken);
}

public class GetChildrenQueryHandler(IChildStore store) : IGetChildrenQueryHandler
{
    public Task<IReadOnlyList<Child>> HandleAsync(GetChildrenQuery query, CancellationToken cancellationToken) =>
        store.ListAsync(query.UserId, cancellationToken);
}
