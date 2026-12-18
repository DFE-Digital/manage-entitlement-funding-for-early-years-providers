---
title: Manage database migrations
layout: sub-navigation
sectionKey: How-to guides
includeInBreadcrumbs: true
eleventyNavigation:
  parent: How-to guides
  key: Manage database migrations
---

The API uses EF Core code-first migrations, stored in
`src/Dfe.ManageEntitlementFunding.Api/Data/Migrations`. The API does not apply migrations
on startup; you apply them explicitly. Deployments apply them with an EF Core migration
bundle (see [development deployments](../reference/development-deployments.md)).

Run the commands from the repository root. In the dev container the connection string
comes from `ConnectionStrings__Funding`; elsewhere use the `ConnectionStrings:Funding`
user secret (see the [local development setup reference](../reference/local-development-setup.md#database)).

## Run the migrations initially

The dev container applies pending migrations when it is created. Run them yourself after
pulling changes that add migrations, or outside the dev container.

Apply all pending migrations to the `Funding` database:

```shell
just migrations update
```

This restores the EF tool and runs `dotnet ef database update` on the API project.
It defaults to Debug. To use an existing Release build without rebuilding, run
`just migrations update Release --no-build`.
Run `just migrations` to list all the migration commands.

Check which migrations are applied or pending:

```shell
just migrations list
```

Applied migrations are recorded in the `__EFMigrationsHistory` table, which you can inspect with:

```shell
just db-shell -Q "SELECT MigrationId FROM __EFMigrationsHistory"
```

EF decides what has been applied only from that table, not from the schema. If a table
exists but its migration is not recorded, `database update` fails with an "already exists"
error; [reset the database](#reset-and-start-over) in that case.

## Add a new migration

1. Change the model or `FundingDbContext` in the API project.
2. Generate the migration, giving it a descriptive name:

   ```shell
   just migrations add <MigrationName>
   ```

3. Review the generated `.cs`, `.Designer.cs` and updated `FundingDbContextModelSnapshot.cs`
   files, then apply it with `just migrations update`.
4. Commit all of the generated files together with the model change.

Never edit or rename a migration that has been merged or applied elsewhere; add a new one.
Migration IDs are timestamped when generated, so two branches that scaffold the same change
produce different IDs for the same schema. Rebase and regenerate rather than applying both.

To remove the most recent migration, if it has not been applied or shared:

```shell
dotnet ef migrations remove --project src/Dfe.ManageEntitlementFunding.Api
```

If it has been applied locally, revert it first with `dotnet ef database update <PreviousMigration>`.

## Reset and start over

This deletes all data in the database. Use it only on your local development database.

```shell
just migrations recreate
```

This runs `dotnet ef database drop --force` followed by `dotnet ef database update`, which
recreates the database and applies every migration, including seed data. In the dev container,
recreating the SQL Server container also wipes the database; the `Funding` database is then
recreated empty on start, so run `just migrations update` again.
