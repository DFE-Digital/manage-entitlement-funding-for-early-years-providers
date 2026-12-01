using System.Data.Common;
using Microsoft.Data.SqlClient;

namespace Dfe.ManageEntitlementFunding.Api.Data;

public interface IDbConnectionFactory
{
    DbConnection Create();
}

public sealed class SqlServerConnectionFactory(string connectionString) : IDbConnectionFactory
{
    public DbConnection Create() => new SqlConnection(connectionString);
}
