using Dapper;
using Dfe.ManageEntitlementFunding.Application.Children;
using Dfe.ManageEntitlementFunding.Domain.Children;

namespace Dfe.ManageEntitlementFunding.Api.Data;

public sealed class DapperChildStore(IDbConnectionFactory connectionFactory) : IChildStore
{
    public async Task<IReadOnlyList<Child>> ListAsync(string userId, CancellationToken cancellationToken)
    {
        await using var connection = connectionFactory.Create();
        var children = await connection.QueryAsync<Child>(new CommandDefinition(
            "SELECT Id, Name, CreatedByUserId FROM Children WHERE CreatedByUserId = @userId ORDER BY Name",
            new { userId },
            cancellationToken: cancellationToken));
        return children.AsList();
    }

    public async Task AddAsync(Child child, CancellationToken cancellationToken)
    {
        await using var connection = connectionFactory.Create();
        await connection.ExecuteAsync(new CommandDefinition(
            "INSERT INTO Children (Id, Name, CreatedByUserId) VALUES (@Id, @Name, @CreatedByUserId)",
            child,
            cancellationToken: cancellationToken));
    }
}
