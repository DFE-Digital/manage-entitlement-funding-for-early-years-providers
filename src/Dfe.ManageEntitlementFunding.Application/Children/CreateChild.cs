using Dfe.ManageEntitlementFunding.Domain.Children;

namespace Dfe.ManageEntitlementFunding.Application.Children;

public record CreateChildCommand(string UserId, string Name);

public interface ICreateChildCommandHandler
{
    Task<Child> HandleAsync(CreateChildCommand command, CancellationToken cancellationToken);
}

public class CreateChildCommandHandler(IChildStore store) : ICreateChildCommandHandler
{
    public async Task<Child> HandleAsync(CreateChildCommand command, CancellationToken cancellationToken)
    {
        var child = new Child { Id = Guid.NewGuid(), Name = command.Name, CreatedByUserId = command.UserId };

        await store.AddAsync(child, cancellationToken);

        return child;
    }
}
