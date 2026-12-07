project := "src/Dfe.ManageEntitlementFunding.Api"

# List the migration commands.
[default]
_default:
    @just --list migrations

# Apply all pending EF Core migrations to the Funding database.
update: _restore-tools
    dotnet ef database update --project {{project}}

# Drop the Funding database and re-apply every migration. Deletes all local data.
recreate: _restore-tools
    dotnet ef database drop --force --project {{project}}
    dotnet ef database update --project {{project}}

# List migrations and whether each is applied or pending.
list: _restore-tools
    dotnet ef migrations list --project {{project}}

# Add a new migration, e.g. `just migrations add AddProviderTable`.
add name: _restore-tools
    dotnet ef migrations add {{name}} --project {{project}} --output-dir Data/Migrations

_restore-tools:
    dotnet tool restore
