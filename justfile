# Git for Windows provides sh.exe, so recipes run in a POSIX shell on every platform.
set windows-shell := ["sh.exe", "-cu"]

export ELEVENTY_ENV := "production"

# Recipes are ordered setup, dev, ci, then private. See .agents/AGENTS.md for the conventions.

# ---------------------------------------------------------------------------
# setup: one-off environment setup when working outside the devcontainer
# ---------------------------------------------------------------------------

# Check that the required tools (dotnet, just, node, npm, actionlint, shellcheck, terraform) and Git's sh.exe are installed at the minimum versions.
[group('setup')]
[windows]
doctor:
    #!powershell.exe -NoLogo -NoProfile
    function Check-Version {
        param([string]$Name, [version]$Minimum)
        try {
            $tool = Get-Command $Name -ErrorAction Stop
            $output = (& $tool --version 2>&1 | Out-String).Trim()
            if ($LASTEXITCODE -ne 0) { throw 'version command failed' }
            $match = [regex]::Match($output, '\d+\.\d+\.\d+')
            if (-not $match.Success) { throw 'could not read version' }
            if ([version]$match.Value -lt $Minimum) { throw "found $($match.Value), need >= $Minimum" }
            Write-Host "OK: $Name $($match.Value) (>= $Minimum)"
            return $true
        } catch {
            Write-Host "FAIL: ${Name}: $($_.Exception.Message)"
            return $false
        }
    }
    # recipes run under sh.exe, which must be Git for Windows' rather than another sh on PATH
    function Check-Sh {
        $sh = Get-Command sh.exe -ErrorAction SilentlyContinue
        $git = Get-Command git.exe -ErrorAction SilentlyContinue
        if (-not $sh) { Write-Host 'FAIL: sh.exe is missing; install Git for Windows with its Unix tools on PATH'; return $false }
        if (-not $git) { Write-Host 'FAIL: git is missing'; return $false }
        $gitRoot = Split-Path (Split-Path $git.Source)
        if (-not $sh.Source.StartsWith($gitRoot, [StringComparison]::OrdinalIgnoreCase)) {
            Write-Host "FAIL: sh.exe resolves to $($sh.Source), not Git for Windows ($gitRoot)"
            return $false
        }
        Write-Host "OK: sh.exe ($($sh.Source))"
        return $true
    }
    $results = @(
        Check-Sh
        Check-Version dotnet 10.0.100
        Check-Version just 1.40.0
        Check-Version node 22.16.0
        Check-Version npm 10.0.0
        Check-Version actionlint 1.7.12
        Check-Version terraform 1.15.8
        Check-Version shellcheck 0.9.0
    )
    if ($results -contains $false) { exit 1 }

# Check that the required tools (dotnet, just, node, npm, actionlint) are installed at the minimum versions.
[group('setup')]
[unix]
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
    check_version actionlint 1.7.12; \
    check_version terraform 1.15.8; \
    check_version shellcheck 0.9.0; \
    exit "$failed"

# Restore NuGet packages and trust the HTTPS development certificate.
[group('setup')]
init: restore && trust-dev-cert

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
[unix]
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

# Run the E2E tests against the local apps; extra arguments go to dotnet test.
[group('dev')]
[positional-arguments]
[working-directory: 'tests/Dfe.ManageEntitlementFunding.Tests.E2e']
test-e2e *args:
    dotnet test "$@"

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
    dotnet build Dfe.ManageEntitlementFunding.slnx --configuration "{{configuration}}" --no-restore /property:GenerateFullPaths=true /consoleloggerparameters:NoSummary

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

# Run every lint check without modifying files (Markdown, YAML, workflows, .NET formatting, Terraform formatting, shell scripts).
[group('ci')]
lint: lint-markdown lint-yaml lint-workflows lint-format lint-terraform lint-shell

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
[unix]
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
