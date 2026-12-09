# Agent guidance

## Tools

Tools may only be available when running inside the devcontainer.

### `sqlcmd` (local database inspection)

`sqlcmd` ([go-sqlcmd](https://github.com/microsoft/go-sqlcmd)) is installed in the devcontainer image. Use it to inspect the local SQL Server `Funding` database, for example to check applied EF Core migrations or query data while debugging.

Run it through the `just` recipe, which reads the connection details from the `ConnectionStrings__Funding` environment variable (set automatically in the devcontainer) and trusts the local self-signed certificate:

```bash
# Interactive session
just db-shell

# One-off query; extra arguments are passed to sqlcmd
just db-shell -Q "SELECT MigrationId FROM __EFMigrationsHistory"
just db-shell -Q "SELECT name FROM sys.tables"
```

Notes:

* Do not print or log `ConnectionStrings__Funding`; it contains the SQL password.
* This is for the local development database only. Schema changes should be made with EF Core migrations (`dotnet ef`), not by hand.
* The recipe is Unix-only and requires the devcontainer (or a local `sqlcmd` on `PATH`).
