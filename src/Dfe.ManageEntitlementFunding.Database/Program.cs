using System.Reflection;
using DbUp;

// Usage: Dfe.ManageEntitlementFunding.Database [connection string]
// Falls back to the ConnectionStrings__Funding environment variable.
var connectionString = args.Length > 0 ? args[0] : Environment.GetEnvironmentVariable("ConnectionStrings__Funding");
if (string.IsNullOrWhiteSpace(connectionString))
{
    Console.Error.WriteLine("Provide a connection string as the first argument or via ConnectionStrings__Funding.");
    return 1;
}

var upgrader = DeployChanges.To
    .SqlDatabase(connectionString)
    .WithScriptsEmbeddedInAssembly(Assembly.GetExecutingAssembly())
    .LogToConsole()
    .Build();

var result = upgrader.PerformUpgrade();
return result.Successful ? 0 : 1;
