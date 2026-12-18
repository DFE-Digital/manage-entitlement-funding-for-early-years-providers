# Agent guidance

## Maintaining this file

While working, check whether this file could be improved: missing, outdated or unclear guidance, or something you had to rediscover that the next agent should not have to. Make the improvement, or suggest it to the user.

## Tools

Assume that tools are available unless otherwise specified. All required tools should be available when running inside
the devcontainer. If a tool is missing, ask the user if you should add it to the devcontainer.

Every command for building, testing, linting, running and inspecting this repository is a `just` recipe. Run `just` with no arguments to see them with descriptions, grouped as `setup`, `dev` and `ci`. Read that output rather than guessing at the underlying `dotnet`, `npm` or other commands.

The recipes at the time of writing (update this list whenever a recipe is added, changed or removed):

```text
[ci]
build-app configuration="Debug"              # Build the solution without restoring; run `just restore` first.
build-docs                                   # Install the locked npm dependencies and build the production documentation into artifacts/docs.
deps-up                                      # Initialize and start SQL Server and mock OIDC without the devcontainer (needs Docker Compose v2.20+).
deps-logs                                    # Show SQL Server and mock OIDC logs without printing their environment.
deps-down                                    # Stop and remove the standalone dependencies (deletes the local SQL container data).
lint                                         # Run every lint check without modifying files (Markdown, YAML, workflows, .NET formatting, Terraform formatting, shell scripts).
lint-format *args                            # Check .NET formatting and analyzer fixes against .editorconfig; extra arguments go to dotnet format, e.g. `--no-restore`.
lint-markdown                                # Lint Markdown files with markdownlint.
lint-sdk                                     # Check that the devcontainer SDK matches global.json and uses latestPatch roll-forward.
lint-shell                                   # Lint the tracked shell scripts with ShellCheck.
lint-terraform                               # Check Terraform formatting.
lint-workflows                               # Lint the GitHub Actions workflows with actionlint.
lint-yaml                                    # Check YAML formatting with Prettier.
restore                                      # Restore NuGet packages for the solution.
setup-e2e configuration="Debug"              # Install the Chromium version that the built E2E project expects, plus its system packages on Linux; run `just build-app` first.
test-integration configuration="Debug" *args # Run the integration tests (SQLite in place of SQL Server) with coverage; extra arguments go to dotnet test.
test-e2e-local configuration="Debug"         # Migrate the local database and run mock-identity E2E tests against an existing build (needs deps-up or the devcontainer).
test-e2e-deployed                            # Run the E2E scenarios that suit a deployed environment; set TestSettings__TestUrl and TestSettings__BasicAuthPassword to target it.
test-unit configuration="Debug" *args        # Run the unit tests with coverage; extra arguments go to dotnet test, e.g. `--no-build --no-restore`.
validate-infrastructure                      # Validate the Bicep and Terraform configuration without deploying anything (needs az and terraform).

[dev]
db-shell *args                               # Open sqlcmd on the local Funding database (reads ConnectionStrings__Funding); extra arguments go to sqlcmd, e.g. `just db-shell -Q "SELECT * FROM __EFMigrationsHistory"`.
lint-fix                                     # Apply automatic fixes for Markdown, YAML, .NET, Terraform and shell script issues.
run project="Web"                            # Run an app over HTTPS: Web (default, with hot reload) or Api.
test-e2e *args                               # Run the E2E tests against the local apps; extra arguments go to dotnet test.
verify                                       # Run everything worth checking before a push: lint, then build and run the unit and integration tests in Debug.
migrations ...                               # Manage EF Core migrations and the local database; run `just migrations` to list them.

[setup]
doctor                                       # Check that the required and optional tools are installed at the minimum versions.
init                                         # Restore and build the solution, trust the HTTPS development certificate and install the E2E test browser.
trust-dev-cert                               # Trust the HTTPS development certificate; on Linux, exit code 4 (only partly trusted, e.g. SSL_CERT_DIR not set) is a warning.
```

Notes on specific recipes:

* `db-shell` - runs [go-sqlcmd](https://github.com/microsoft/go-sqlcmd) against the local SQL Server `Funding` database, using the `ConnectionStrings__Funding` environment variable (set automatically in the devcontainer). Do not print or log that variable; it contains the SQL password. This tool is for the local development database only. Make schema changes with EF Core migrations (`just migrations`), not by hand.

## Confirming that things work

Run `just verify` to confirm a change is good. It lints, builds and runs the unit and integration tests, and is what to run before pushing. Fix failures at their cause. `just lint-fix` applies the automatic Markdown, YAML, .NET, Terraform and shell script fixes.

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
