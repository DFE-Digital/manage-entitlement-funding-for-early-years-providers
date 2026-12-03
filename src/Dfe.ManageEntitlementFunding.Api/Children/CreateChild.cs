using Dfe.ManageEntitlementFunding.Api.Data;

namespace Dfe.ManageEntitlementFunding.Api.Children;

public record CreateChildCommand(string UserId, string Name);

public interface ICreateChildCommandHandler
{
    Task<Child> HandleAsync(CreateChildCommand command, CancellationToken cancellationToken);
}

public class CreateChildCommandHandler(FundingDbContext db) : ICreateChildCommandHandler
{
    public async Task<Child> HandleAsync(CreateChildCommand command, CancellationToken cancellationToken)
    {
        var child = new Child { Id = Guid.NewGuid(), Name = command.Name, CreatedByUserId = command.UserId };

        db.Children.Add(child);
        await db.SaveChangesAsync(cancellationToken);

        return child;
    }
}
