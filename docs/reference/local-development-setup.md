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

- .NET 10 SDK - for building and running the apps
- [just](https://just.systems/) - to orchestrate common tasks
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

Recipes run in Git for Windows' `sh.exe`, so install [Git for Windows](https://git-scm.com/download/win)
and choose the option that puts its Unix tools on `PATH`. `just doctor` checks that `sh.exe` resolves
to Git's copy rather than another `sh` on `PATH`.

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

To provide authentication, use the DfE test instance (recommended) or configure
a mock OIDC server such as that provided by the devcontainer.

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

This command trusts the development HTTPS certificate, which may require
confirmation or platform-specific setup; see the [.NET HTTPS documentation](https://learn.microsoft.com/aspnet/core/security/enforcing-ssl#trust-the-aspnet-core-https-development-certificate).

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
`coverage/`). Run `just --list` to see all recipes, which are grouped as `setup`,
`dev` and `ci`. The `ci` recipes are the building blocks the pipeline runs, such as
`just test-unit Release --no-build --no-restore`; they can also be run individually.
CI additionally publishes coverage reports, enforces its coverage threshold,
runs security scanning, and deploys documentation.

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

The E2E suite uses Chromium and expects the local web app, API and mock identity provider
to be running. Playwright supports Windows, macOS and Linux.

The devcontainer installs Chromium and its required system dependencies automatically
during creation, alongside applying the database migrations. It also starts SQL Server
and the mock identity provider. No separate browser installation step is needed. It also
imports the development and mock identity provider certificates into the NSS store that
Chromium uses on Linux, because Chromium ignores the .NET development certificate trust.

Outside the devcontainer, install [PowerShell](https://learn.microsoft.com/powershell/scripting/install/installing-powershell)
so that `pwsh` is available, then run:

```shell
just restore
just build-app
pwsh -File artifacts/bin/Dfe.ManageEntitlementFunding.Tests.E2e/debug/playwright.ps1 install --with-deps chromium
```

This builds the E2E project and installs the matching Chromium version. On Linux it also
installs required system packages, which may prompt for administrator privileges.
Repeat these commands after updating Playwright to install the matching browser version.

In separate terminals, start the API and web app as described above, then run the suite
from the repository root:

```shell
just test-e2e
```

The tests target `https://localhost:7191` by default.

### Troubleshooting

When troubleshooting, try:

```shell
just --version
just doctor
```

to check all dependencies have been installed.
