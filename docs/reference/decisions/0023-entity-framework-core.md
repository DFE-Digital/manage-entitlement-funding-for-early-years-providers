---
title: "ADR-0023: Use Entity Framework Core for persistence and migrations"
---

## Status

Accepted

## Context and problem statement

The service needs a maintainable way to access Azure SQL Database and evolve its
schema alongside application changes. Two approaches were spiked:

* EF Core and EF migrations
* Dapper and DbUp

Both approaches can meet the service's current persistence needs. The choice is
not based on a capability that the alternative cannot provide: it is primarily
about the team's familiarity, the fit with the .NET stack, and how application
model and schema changes are maintained and deployed.

## Decision drivers

* **Team maintainability:** Both developers on the team are more familiar with
  EF Core.
* **.NET ecosystem fit:** Prefer a persistence approach maintained as part of
  the Microsoft .NET ecosystem, with first-party integration into .NET tooling
  and SQL Server.
* **Model and schema alignment:** Keep the application data model and
  version-controlled schema changes close together to make changes easier to
  review and reduce the chance of them drifting apart.
* **Deployability:** Apply schema changes through the deployment process
  without requiring database tooling to be installed on the target environment.

## Considered options

* **EF Core with code-first migrations:** Define the data model in the
  application and use migrations to represent schema changes. EF Core migration
  bundles can package migrations into a deployable executable.
* **Dapper with DbUp:** Write SQL queries directly with Dapper and manage
  ordered SQL migration scripts with DbUp. This provides explicit SQL control
  and separates the database scripts from the application model.

## Decision outcome

Use EF Core for application persistence and code-first migrations for database
schema changes.

This approach fits the team's existing knowledge and the service's .NET and SQL
Server stack. Treat migrations as reviewed, version-controlled code: update the
model and migration together, and apply migrations through the deployment
process. EF Core migration bundles provide a way to deploy those changes as a
standalone executable, without requiring the EF tooling on the target
environment.

The bundle capability reduces DbUp's deployment-packaging advantage, but does
not make the approaches equivalent in every respect. DbUp remains a reasonable
choice where explicit SQL scripts or a separately managed migration history
are preferred.

## Consequences

* **Positive:** The team can work with an approach it already knows, reducing
  the learning and maintenance burden.
* **Positive:** Model changes and generated schema migrations can be reviewed
  and versioned together, helping reduce omissions and unintended drift.
* **Positive:** EF Core is integrated with .NET and SQL Server tooling, and
  migration bundles support deployment without installing EF tooling on the
  target environment.
* **Negative:** EF Core introduces an ORM abstraction and EF-specific runtime
  and design-time dependencies; migrations must be reviewed and tested rather
  than assumed to be correct because they are generated.
* **Negative:** Choosing EF Core over Dapper and DbUp gives up some direct
  control over SQL-first migration scripts. EF Core remains able to use
  provider-specific SQL where needed, but such changes require care.
