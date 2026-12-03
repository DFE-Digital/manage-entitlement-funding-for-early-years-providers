using Dfe.ManageEntitlementFunding.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Dfe.ManageEntitlementFunding.Api.Children;

public record GetChildrenQuery(string UserId);

public interface IGetChildrenQueryHandler
{
    Task<IReadOnlyList<Child>> HandleAsync(GetChildrenQuery query, CancellationToken cancellationToken);
}

public class GetChildrenQueryHandler(FundingDbContext db) : IGetChildrenQueryHandler
{
    public async Task<IReadOnlyList<Child>> HandleAsync(GetChildrenQuery query, CancellationToken cancellationToken) =>
        await db.Children.AsNoTracking().Where(c => c.CreatedByUserId == query.UserId).OrderBy(c => c.Name).ToListAsync(cancellationToken);
}
