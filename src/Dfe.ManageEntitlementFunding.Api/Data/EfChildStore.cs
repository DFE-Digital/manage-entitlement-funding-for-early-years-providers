using Dfe.ManageEntitlementFunding.Application.Children;
using Dfe.ManageEntitlementFunding.Domain.Children;
using Microsoft.EntityFrameworkCore;

namespace Dfe.ManageEntitlementFunding.Api.Data;

public sealed class EfChildStore(FundingDbContext db) : IChildStore
{
    public async Task<IReadOnlyList<Child>> ListAsync(string userId, CancellationToken cancellationToken) =>
        await db.Children.AsNoTracking().Where(c => c.CreatedByUserId == userId).OrderBy(c => c.Name).ToListAsync(cancellationToken);

    public async Task AddAsync(Child child, CancellationToken cancellationToken)
    {
        db.Children.Add(child);
        await db.SaveChangesAsync(cancellationToken);
    }
}
