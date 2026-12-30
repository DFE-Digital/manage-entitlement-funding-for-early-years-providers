using Dfe.ManageEntitlementFunding.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Dfe.ManageEntitlementFunding.Api.Children;

public record DeleteChildrenCommand(IEnumerable<Guid> UserIds);

public interface IDeleteChildrenCommandHandler
{
    Task<bool> HandleAsync(DeleteChildrenCommand command, CancellationToken cancellationToken);
}

public class DeleteChildrenCommandHandler(FundingDbContext db) : IDeleteChildrenCommandHandler
{
    public async Task<bool> HandleAsync(DeleteChildrenCommand command, CancellationToken cancellationToken)
    {
        var result = await db.Children
            .Where(c => command.UserIds.Contains(c.Id))
            .ExecuteDeleteAsync(cancellationToken);

        return result > 0;
    }
}
