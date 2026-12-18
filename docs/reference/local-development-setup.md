---
title: Local development setup reference
layout: sub-navigation
sectionKey: Reference
order: 4
includeInBreadcrumbs: true
eleventyNavigation:
  parent: Reference
  key: Local development setup reference
---

This page describes how to set up and run the solution directly on your machine,
without the dev container. The [getting started guide](../tutorials/getting-started.md)
covers the recommended dev container workflow.

When running outside the dev container you must provide the tools, a SQL Server
database and the development secrets that the dev container otherwise supplies.

## Prerequisites

- .NET SDK matching `global.json` (or a later patch in the same feature band) - for
  building and running the apps. `just lint-sdk` checks the devcontainer declaration
  stays aligned; update both versions together.
- [just](https://just.systems/) - to orchestrate common tasks
- [PowerShell 7+](https://learn.microsoft.com/powershell/scripting/install/installing-powershell)
  (`pwsh`) - `just init` uses it to install the Chromium browser for the E2E tests
- Node.js 24 LTS (which includes npm) - to build the documentation site and run the
  Markdown and YAML linters. The linters themselves are npm packages that the `just`
  recipes install for you (`npm ci`), so there is nothing extra to install
- A SQL Server instance with a `Funding` database (see [Database](#database))
- Access to configure your instance against DfE sign-in; or alternatively a mock OIDC
  service as provided in the devcontainer.
- The following tools are optional for running the apps, but required for the indicated tasks:
  - [actionlint](https://github.com/rhysd/actionlint) 1.7.12 or later - to lint the GitHub
    Actions workflows; required by `just lint` and `just verify`
  - [ShellCheck](https://www.shellcheck.net/) 0.9.0 or later - to lint the shell scripts;
    required by `just lint` and `just verify`
  - [Terraform](https://developer.hashicorp.com/terraform/install) 1.15.8 - to check Terraform
    formatting; required by `just lint` and `just verify`. Use a release from before
    5 December 2026, in line with DfE guidance, and the same version as CI
  - The [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli) with
    Bicep, for `just validate-infrastructure` (no `az login` needed; Bicep is downloaded on
    first use, or run `az bicep install`)
  - [sqlcmd](https://github.com/microsoft/go-sqlcmd) for `just db-shell`

.NET tools such as `dotnet ef` are restored from `dotnet-tools.json` automatically by the
`just migrations` recipes, and `dotnet format` is part of the .NET SDK.

<details>
<summary>Windows (PowerShell)</summary>

Recipes run in Git for Windows' `sh.exe`, so install [Git for Windows](https://git-scm.com/download/win).
There is no need to put all the unix tools on `PATH` but you'll need to add `C:\Program Files\Git\bin`.

Install using [WinGet](https://learn.microsoft.com/windows/package-manager/winget/):

```powershell
winget install --id Git.Git
winget install --id Microsoft.DotNet.SDK.10 --exact --version 10.0.403
winget install --id Casey.Just --exact --version 1.59.0
winget install --id OpenJS.NodeJS.LTS --exact --version 24.22.1
```

Install the optional tools for linting, infrastructure checks and database access as needed:

```powershell
winget install --id rhysd.actionlint
winget install --id koalaman.shellcheck
winget install --id Hashicorp.Terraform --exact --version 1.15.8
winget install --id Microsoft.Sqlcmd
```

For the mandatory prerequisites, alternatively use the [.NET SDK installer](https://dotnet.microsoft.com/download/dotnet/10.0),
[just installation instructions](https://just.systems/man/en/packages.html), and
[Node.js installer](https://nodejs.org/en/download).

Restart your terminal and your IDE after installation so they pick up PATH changes.

</details>

<details>
<summary>Linux</summary>

Linux installation steps depend on your distribution:

- Install the **.NET 10 SDK**, not just the runtime, using the
  [.NET Linux installation guide](https://learn.microsoft.com/dotnet/core/install/linux).
- Install **just** using the package-manager instructions for your distribution
  in the [just installation guide](https://just.systems/man/en/packages.html).
- Install **Node.js 24 LTS** using the Linux instructions on the
  [Node.js download page](https://nodejs.org/en/download). Include npm if your
  distribution packages it separately.
- Optional dependencies
  - Install **ShellCheck** with your package manager (for example `apt install shellcheck`)
    or from the [releases page](https://github.com/koalaman/shellcheck/releases).
  - Install **Terraform 1.15.8** from the [Terraform releases page](https://releases.hashicorp.com/terraform/1.15.8/),
    and optionally the Azure CLI using the
    [Microsoft instructions](https://learn.microsoft.com/cli/azure/install-azure-cli-linux).
  - Install **actionlint** and, optionally, **sqlcmd** by downloading the Linux release
    archive from the [actionlint](https://github.com/rhysd/actionlint/releases) and
    [go-sqlcmd](https://github.com/microsoft/go-sqlcmd/releases) releases pages, and placing
    the executables on your PATH. Homebrew on Linux also provides them
    (`brew install actionlint sqlcmd shellcheck`).

Open a new terminal after installation.

</details>

<details>
<summary>macOS</summary>

- Install **.NET SDK 10.0.403** using the macOS package for
  [Apple Silicon](https://builds.dotnet.microsoft.com/dotnet/Sdk/10.0.403/dotnet-sdk-10.0.403-osx-arm64.pkg)
  or [Intel](https://builds.dotnet.microsoft.com/dotnet/Sdk/10.0.403/dotnet-sdk-10.0.403-osx-x64.pkg).
- Download **just 1.59.0** for
  [Apple Silicon](https://github.com/casey/just/releases/download/1.59.0/just-1.59.0-aarch64-apple-darwin.tar.gz)
  or [Intel](https://github.com/casey/just/releases/download/1.59.0/just-1.59.0-x86_64-apple-darwin.tar.gz).
  Extract the archive and place the `just` executable in a directory on your
  PATH, following the [pre-built binary instructions](https://just.systems/man/en/pre-built-binaries.html).
- Install **Node.js 24.22.1**, including npm, using the
  [macOS installer](https://nodejs.org/dist/v24.22.1/node-v24.22.1.pkg).
- Optional dependencies
  - Install **actionlint** and, optionally, **sqlcmd** with Homebrew:
    `brew install actionlint sqlcmd shellcheck`.
  - Install **Terraform 1.15.8** from the [Terraform releases page](https://releases.hashicorp.com/terraform/1.15.8/)
    (the Homebrew formula is no longer updated), and optionally the Azure CLI with
    `brew install azure-cli`.

Open a new terminal after installation.

</details>

Check the installed tools in the terminal you will use for development. `just doctor`
also checks actionlint, ShellCheck and Terraform, and reports failures if you have
chosen not to install them:

```shell
just --version
just doctor
```

## Authentication

To provide authentication, use the DfE test instance (recommended when working outside
the devcontainer) or configure a mock OIDC server such as that provided by the
devcontainer.

## Database

Provision a local SQL Server database named `Funding` and set the API's
`ConnectionStrings:Funding` user secret to its connection string:

```shell
dotnet user-secrets set "ConnectionStrings:Funding" "<your-local-sql-connection-string>" --project src/Dfe.ManageEntitlementFunding.Api
```

Use the `Funding` database, encryption, and credentials for your local SQL instance.
`TrustServerCertificate=True` is appropriate only for a local development server with a
self-signed certificate. The connection string is required for database access and readiness.

Apply the schema using the [migrations how-to](../how-to/migrations.md).

## Command-line tasks

Run these tasks from the repository root.

### Preparing to build

```shell
just init
```

This command restores and builds the solution, trusts the development HTTPS certificate
and installs the Chromium browser for the E2E tests. On Linux, installing Chromium also
installs system packages, which may prompt for administrator privileges. Trusting the
certificate may require confirmation or platform-specific setup; see the [.NET HTTPS documentation](https://learn.microsoft.com/aspnet/core/security/enforcing-ssl#trust-the-aspnet-core-https-development-certificate).

On Linux, trust is often only partial: `just init` prints a warning rather than failing. To
have OpenSSL-based clients trust the certificate, add its directory to `SSL_CERT_DIR`, for
example in your shell profile:

```shell
export SSL_CERT_DIR="$HOME/.aspnet/dev-certs/trust:/usr/lib/ssl/certs"
```

Browsers may need further setup; see the [.NET Linux trust guidance](https://aka.ms/dev-certs-trust).

### Building and testing

Before pushing, run:

```shell
just verify
```

This requires actionlint, ShellCheck and Terraform, even if you are not changing workflows
or infrastructure. It lints Markdown, YAML, workflows, shell scripts, Terraform and .NET formatting, then restores, builds and
tests the app in Debug (unit and integration tests, with coverage collected into
`coverage/`).

### Running the apps

Start the API and web app in separate terminals:

```shell
just run Api
```

```shell
just run
```

`just run` defaults to the web app; `just run Web` is equivalent. Both use the
HTTPS launch profiles. Open <https://localhost:7191> once both apps are running.

### Setting up the E2E tests

The E2E suite uses Chromium and needs the local SQL Server and mock identity provider,
which the devcontainer or `just deps-up` provide. Playwright supports Windows, macOS
and Linux. `just init` installs the matching Chromium version; after updating
Playwright, run `just build-app` then `just setup-e2e` to install the new browser version.

Against localhost, the test browser ignores certificate errors, so it needs no extra
certificate setup. The apps themselves still need the trusted development certificate
from `just init`. Runs against a deployed URL validate certificates as normal.

Run the suite from the repository root:

```shell
just test-e2e
```

The tests start the API and web app in their own process, on the same HTTPS ports as
`just run` (7168 and 7191), apply any pending database migrations, then run every
scenario except those tagged `@deployed-identity`, which expect the real DfE Sign-in.
Stop any apps you started with `just run` first, or the ports clash. The recipe
defaults to Debug and builds first; pass `Release --no-build --no-restore` to use an
existing Release build. Other arguments go to Microsoft.Testing.Platform, for example
to run a filtered test.

The API uses `ConnectionStrings__Funding` if it is set, as it is in the devcontainer.
Otherwise it connects to localhost SQL Server with the password from the generated
`.devcontainer/.env`. If `SSL_CERT_DIR` is not set, the recipe sets it to the .NET
development, system and mock OIDC certificate directories, as the devcontainer does.

To run the suite against apps that are already running, including a deployed
environment, set `TestSettings__TestUrl`; the tests then start nothing.

To reproduce the CI application tests on Linux with Docker Compose v2.20+, a POSIX
shell and OpenSSL installed:

```shell
just deps-up
just restore
just build-app Release
just test-unit Release --no-build --no-restore
just test-integration Release --no-build --no-restore
just trust-dev-cert
just setup-e2e Release
just test-e2e Release --no-build --no-restore
just deps-down
```

These are the steps CI runs; `just init` combines most of them for a Debug build.
Ports 1433, 7168, 7191 and 7284 must be free.
Use `just deps-logs` to diagnose startup problems and always run `just deps-down`
afterwards, including after a failure; it removes the containers and their SQL data.
Do not run the standalone dependencies alongside an existing devcontainer project.

### Troubleshooting

When troubleshooting, try:

```shell
just --version
just doctor
```

to check all dependencies have been installed.
