using Dfe.ManageEntitlementFunding.Domain.Children;

namespace Dfe.ManageEntitlementFunding.Application.Children;

public interface IChildStore
{
    Task<IReadOnlyList<Child>> ListAsync(string userId, CancellationToken cancellationToken);

    Task AddAsync(Child child, CancellationToken cancellationToken);
}
