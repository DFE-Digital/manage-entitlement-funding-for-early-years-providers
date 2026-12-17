# Agent guidance

## Tools

Tools may only be available when running inside the devcontainer.

Every command for building, testing, linting, running and inspecting this repository is a `just` recipe. Run `just` with no arguments to see them with descriptions, grouped as `setup`, `dev` and `ci`. Read that output rather than guessing at the underlying `dotnet`, `npm` or other commands.

Notes on specific recipes:

* `db-shell` runs [go-sqlcmd](https://github.com/microsoft/go-sqlcmd) against the local SQL Server `Funding` database, using the `ConnectionStrings__Funding` environment variable (set automatically in the devcontainer). Do not print or log that variable; it contains the SQL password.
* `db-shell` is for the local development database only. Make schema changes with EF Core migrations (`just migrations`), not by hand.

## Confirming that things work

Run `just verify` to confirm a change is good. It lints, builds and runs the unit and integration tests, and is what to run before pushing. Fix failures at their cause. `just lint-fix` applies the automatic Markdown, YAML and .NET formatting fixes.

## The `justfile` is the single source of truth for commands

If a command is run in CI, and we would also want to run it locally, it should be a recipe in the `justfile` that the workflow calls. Do not repeat the underlying command in a workflow step. This keeps CI and local runs identical and stops them drifting apart. Invoke tools directly in a workflow only when there is no local equivalent, such as deploying, publishing artifacts or reporting results.

When a task is performed frequently, or by several people or agents, consider turning it into a script or tool and exposing it as a recipe in the `justfile`.

Conventions for recipes:

* Give every recipe a `[group('...')]` and a comment that explains what it does; the comment is shown by `just --list`. Only the last line of a multi-line comment is shown.
* Groups, in the order they appear in the file:
  * `setup`: one-off environment setup outside the devcontainer, e.g. `init`, `doctor`.
  * `dev`: commands developers run by hand, e.g. `run`, `verify`, `db-shell`, `lint-fix`, `migrations`.
  * `ci`: building blocks the pipeline calls, e.g. `restore`, `build-app`, `test-unit`, `lint-*`. They remain runnable locally. CI does not call `verify`, because it runs these steps separately.
  * private: internal plumbing, named with a `_` prefix, e.g. `_docs-deps`.
* Do not duplicate a recipe's body in another recipe; depend on it instead.
* When you add or change a recipe, update the docs that mention it.
