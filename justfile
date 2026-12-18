# Git for Windows provides sh.exe, so recipes run in a POSIX shell on every platform.
set windows-shell := ["sh.exe", "-cu"]

export ELEVENTY_ENV := "production"
export MSYS_NO_PATHCONV := "1"

# Recipes are ordered setup, dev, ci, then private. See .agents/AGENTS.md for the conventions.

# ---------------------------------------------------------------------------
# setup: one-off environment setup when working outside the devcontainer
# ---------------------------------------------------------------------------

# Check that the required and optional tools are installed at the minimum versions.
[group('setup')]
doctor:
    @failed=0; \
    check_version() { \
        tool="$1"; minimum="$2"; \
        if ! command -v "$tool" >/dev/null 2>&1; then \
            printf 'FAIL: %s is missing (need >= %s)\n' "$tool" "$minimum"; failed=1; return; \
        fi; \
        if ! output=$("$tool" --version 2>/dev/null); then \
            printf 'FAIL: %s version command failed\n' "$tool"; failed=1; return; \
        fi; \
        version=$(printf '%s\n' "$output" | sed -n 's/^[^0-9]*\([0-9][0-9]*\.[0-9][0-9]*\.[0-9][0-9]*\).*$/\1/p' | head -n 1); \
        if [ -z "$version" ] || ! awk -v actual="$version" -v minimum="$minimum" 'BEGIN { split(actual, found, "."); split(minimum, needed, "."); for (part=1; part<=3; part++) { if (found[part]+0 > needed[part]+0) exit 0; if (found[part]+0 < needed[part]+0) exit 1 } exit 0 }'; then \
            printf 'FAIL: %s found %s, need >= %s\n' "$tool" "${version:-unknown}" "$minimum"; failed=1; \
        else \
            printf 'OK: %s %s (>= %s)\n' "$tool" "$version" "$minimum"; \
        fi; \
    }; \
    check_version dotnet 10.0.100; \
    check_version just 1.40.0; \
    check_version node 22.16.0; \
    check_version npm 10.0.0; \
    check_version pwsh 7.0.0; \
    check_version actionlint 1.7.12; \
    check_version terraform 1.15.8; \
    check_version shellcheck 0.9.0; \
    exit "$failed"

# Restore and build the solution, trust the HTTPS development certificate and install the E2E test browser.
[group('setup')]
init: restore build-app trust-dev-cert setup-e2e

# Trust the HTTPS development certificate; on Linux, exit code 4 (only partly trusted, e.g. SSL_CERT_DIR not set) is a warning.
[group('setup')]
[linux]
trust-dev-cert:
    @dotnet dev-certs https --trust || { code=$?; if [ "$code" -ne 4 ]; then exit "$code"; fi; echo "WARN: HTTPS development certificate is only partially trusted; see https://aka.ms/dev-certs-trust"; }

# Trust the HTTPS development certificate used by the local apps.
[group('setup')]
[macos]
[windows]
trust-dev-cert:
    dotnet dev-certs https --trust

# ---------------------------------------------------------------------------
# dev: commands developers run by hand
# ---------------------------------------------------------------------------

# Run everything worth checking before a push: lint, then build and run the unit and integration tests in Debug.
[group('dev')]
verify: lint restore build-app (test-unit "Debug" "--no-build" "--no-restore") (test-integration "Debug" "--no-build" "--no-restore")

# Run an app over HTTPS: Web (default, with hot reload) or Api.
[group('dev')]
run project="Web":
    dotnet {{ if project == "Web" { "watch" } else { "run" } }} --project "src/Dfe.ManageEntitlementFunding.{{project}}" {{ if project == "Web" { "run" } else { "" } }} --launch-profile https

# Open sqlcmd on the local Funding database (reads ConnectionStrings__Funding); extra arguments go to sqlcmd, e.g. `just db-shell -Q "SELECT * FROM __EFMigrationsHistory"`.
[group('dev')]
[positional-arguments]
db-shell *args:
    @conn="${ConnectionStrings__Funding:?ConnectionStrings__Funding is not set}"; \
    field() { printf '%s' "$conn" | tr ';' '\n' | sed -n "s/^[[:space:]]*$1=//Ip" | head -n 1; }; \
    SQLCMDSERVER="$(field 'Server')" \
    SQLCMDDBNAME="$(field 'Database')" \
    SQLCMDUSER="$(field 'User ID')" \
    SQLCMDPASSWORD="$(field 'Password')" \
    sqlcmd -C "$@"

# Manage EF Core migrations and the local database; run `just migrations` to list them.
[group('dev')]
mod migrations

# ---------------------------------------------------------------------------
# ci: building blocks the pipeline calls; also runnable locally
# ---------------------------------------------------------------------------

# Restore NuGet packages for the solution.
[group('ci')]
restore:
    dotnet restore Dfe.ManageEntitlementFunding.slnx

# Build the solution without restoring; run `just restore` first.
[group('ci')]
build-app configuration="Debug":
    dotnet build Dfe.ManageEntitlementFunding.slnx --configuration "{{configuration}}" --no-restore -property:GenerateFullPaths=true /consoleloggerparameters:NoSummary

# Install the locked npm dependencies and build the production documentation into artifacts/docs.
[group('ci')]
build-docs:
    npm --prefix docs ci --ignore-scripts
    npm --prefix docs run build

# Run the unit tests with coverage; extra arguments go to dotnet test, e.g. `--no-build --no-restore`.
[group('ci')]
[positional-arguments]
test-unit configuration="Debug" *args:
    shift; dotnet test tests/Dfe.ManageEntitlementFunding.Tests.Unit/Dfe.ManageEntitlementFunding.Tests.Unit.csproj --configuration "{{configuration}}" --verbosity normal --collect:"XPlat Code Coverage" --settings coverlet.runsettings --results-directory coverage "$@"

# Run the integration tests (SQLite in place of SQL Server) with coverage; extra arguments go to dotnet test.
[group('ci')]
[positional-arguments]
test-integration configuration="Debug" *args:
    shift; dotnet test tests/Dfe.ManageEntitlementFunding.Api.Integration.Tests/Dfe.ManageEntitlementFunding.Api.Integration.Tests.csproj --configuration "{{configuration}}" --verbosity normal --collect:"XPlat Code Coverage" --settings coverlet.runsettings --results-directory coverage "$@"

# Initialize and start SQL Server and mock OIDC without the devcontainer (needs Docker Compose v2.20+).
[group('ci')]
deps-up:
    sh .devcontainer/initialize.sh
    docker compose -f .devcontainer/compose.deps.yml up --detach --wait --wait-timeout 180 db mock-oidc
    docker compose -f .devcontainer/compose.deps.yml run --rm --no-deps db-init

# Show SQL Server and mock OIDC logs without printing their environment.
[group('ci')]
deps-logs:
    docker compose -f .devcontainer/compose.deps.yml logs --no-color

# Stop and remove the standalone dependencies (deletes the local SQL container data).
[group('ci')]
deps-down:
    docker compose -f .devcontainer/compose.deps.yml down

# Install the Chromium version that the built E2E project expects, plus its system packages on Linux; run `just build-app` first.
[group('ci')]
setup-e2e configuration="Debug":
    pwsh -File "artifacts/bin/Dfe.ManageEntitlementFunding.Tests.E2e/{{lowercase(configuration)}}/playwright.ps1" install {{ if os() == "linux" { "--with-deps" } else { "" } }} chromium

# Migrate the local database, then run the mock-identity E2E tests against in-process apps on the usual ports; extra arguments go to dotnet test.
[group('ci')]
[positional-arguments]
[working-directory: 'tests/Dfe.ManageEntitlementFunding.Tests.E2e']
test-e2e configuration="Debug" *args:
    shift; SSL_CERT_DIR="${SSL_CERT_DIR:-$HOME/.aspnet/dev-certs/trust:/usr/lib/ssl/certs:{{justfile_directory()}}/.devcontainer/certs}" \
    dotnet test --configuration "{{configuration}}" --filter-not-trait "Category=deployed-identity" "$@"

# Run the E2E scenarios that suit a deployed environment; set TestSettings__TestUrl and TestSettings__BasicAuthPassword to target it.
[group('ci')]
test-e2e-deployed:
    cd tests/Dfe.ManageEntitlementFunding.Tests.E2e && dotnet test --no-build --filter-not-trait "Category=local-identity"

# Run every lint check without modifying files (Markdown, YAML, workflows, .NET formatting, Terraform formatting, shell scripts).
[group('ci')]
lint: lint-markdown lint-yaml lint-workflows lint-sdk lint-format lint-terraform lint-shell

# Check that the devcontainer SDK matches global.json and uses latestPatch roll-forward.
[group('ci')]
lint-sdk:
    node .github/scripts/check-sdk-version.mjs

# Apply automatic fixes for Markdown, YAML, .NET, Terraform and shell script issues.
[group('dev')]
lint-fix: _docs-deps _fix-shell
    npm --prefix docs run lint:md:fix
    npm --prefix docs run lint:yaml:fix
    dotnet format Dfe.ManageEntitlementFunding.slnx
    terraform -chdir=infrastructure/terraform fmt -recursive

# Lint Markdown files with markdownlint.
[group('ci')]
lint-markdown: _docs-deps
    npm --prefix docs run lint:md

# Check YAML formatting with Prettier.
[group('ci')]
lint-yaml: _docs-deps
    npm --prefix docs run lint:yaml

# Lint the GitHub Actions workflows with actionlint.
[group('ci')]
lint-workflows:
    actionlint -shellcheck=

# Check .NET formatting and analyzer fixes against .editorconfig; extra arguments go to dotnet format, e.g. `--no-restore`.
[group('ci')]
[positional-arguments]
lint-format *args:
    dotnet format Dfe.ManageEntitlementFunding.slnx --verify-no-changes "$@"

# Lint the tracked shell scripts with ShellCheck.
[group('ci')]
lint-shell:
    git ls-files -z '*.sh' | xargs -0 shellcheck

# Check Terraform formatting.
[group('ci')]
lint-terraform:
    terraform -chdir=infrastructure/terraform fmt -check -recursive

# Validate the Bicep and Terraform configuration without deploying anything (needs az and terraform).
[group('ci')]
validate-infrastructure:
    az bicep build --file infrastructure/bicep/main.bicep --stdout > /dev/null
    terraform -chdir=infrastructure/terraform init -input=false -backend=false -lockfile=readonly
    terraform -chdir=infrastructure/terraform validate
    terraform -chdir=infrastructure/terraform test

# ---------------------------------------------------------------------------
# private: internal plumbing, hidden from `just --list`
# ---------------------------------------------------------------------------

# List the recipes in file order (setup, dev, ci); plain `just --list` sorts the groups alphabetically.
[default]
_default:
    @just --list --unsorted

# Install the locked npm dependencies for the docs tooling.
_docs-deps:
    npm --prefix docs ci --ignore-scripts

# Apply ShellCheck's auto-fixable suggestions to the tracked shell scripts.
_fix-shell:
    patch="$(git ls-files -z '*.sh' | xargs -0 shellcheck --format=diff || true)"; \
    if [ -n "$patch" ]; then printf '%s\n' "$patch" | git apply; fi
