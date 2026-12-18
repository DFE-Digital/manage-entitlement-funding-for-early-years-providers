---
title: Getting started guide
layout: sub-navigation
sectionKey: Tutorials
order: 1
includeInBreadcrumbs: true
eleventyNavigation:
  parent: Tutorials
  key: Getting started guide
---

Use this guide to get the solution running in the dev container. The dev container
provides the .NET and Node.js toolchains, `just`, `sqlcmd` and a SQL Server database, so
you do not need to install them on your machine. To work without the dev container, see the
[local development setup reference](../reference/local-development-setup.md).

## Prerequisites

- Clone the repository. The solution file is in the repository root.
- [Docker](https://docs.docker.com/get-docker/) (or a compatible engine) on the host.
  SQL Server needs a host that is able to run x86-64 Docker containers and at least 2 GB of memory.
- Docker Compose v2.20 or later is required for Compose `include`.
- A POSIX shell (`sh`) and OpenSSL 1.1.1 or later on the host. Windows developers should use
  [WSL](https://learn.microsoft.com/windows/wsl/install): clone the repository inside the WSL
  filesystem and open it from there (for example with VS Code's WSL integration), with Docker
  available in WSL.
- Before the first start, a host-side initialization hook (`.devcontainer/initialize.sh`)
  generates a random SQL Server password in the ignored `.devcontainer/.env` file. Later
  starts reuse that file. Do not commit it or delete it while reusing an existing SQL Server
  container.
- The same hook generates a localhost certificate and private keystore for the mock OIDC
  server in the ignored `.devcontainer/certs/` directory. Keep these files local; never
  commit or share the private keystore.

## Open the dev container

Choose one of the following.

### VS Code

1. Install the [Dev Containers extension](https://marketplace.visualstudio.com/items?itemName=ms-vscode-remote.remote-containers).
2. Open the repository folder in VS Code.
3. Select **Reopen in Container** when prompted, or run **Dev Containers: Reopen in Container**
   from the command palette.

The recommended extensions (C#, C# Dev Kit, GitHub Actions, HashiCorp Terraform, Red Hat
XML and YAML, markdownlint, Just syntax) are installed in the container automatically. VS Code forwards
ports 7191 (web) and 7168 (API), both using HTTPS, to your host.
Mock OIDC uses HTTPS on port 7284, published on host loopback by Compose rather than
forwarded by VS Code.
Keep host ports 1433, 7191 and 7284 free. SQL Server and mock OIDC are published on
host loopback by Compose; do not remap the web or OIDC ports, so browser redirects
use the same URLs as the apps.

### JetBrains Rider

1. Open the repository in Rider and open the `.devcontainer/devcontainer.json` file.
2. Select the container icon in the gutter and choose **Create Dev Container and Mount Sources**,
   or use **Remote Development > Dev Containers** from the Welcome screen.
3. Rider starts the container and opens a backend IDE inside it, with the
   [Just plugin](https://plugins.jetbrains.com/plugin/18658-just) installed for `justfile`
   highlighting and running recipes.

Dev container support in Rider is version dependent; see the
[JetBrains documentation](https://www.jetbrains.com/help/rider/Dev_Containers.html) for
requirements. Forward ports 7191 and 7168 in Rider if they are not forwarded automatically;
Compose publishes mock OIDC on host loopback port 7284.
Keep the web and mock ports unchanged on the host.

### Dev Container CLI (`npx`)

Use this to work from a terminal or another editor. It requires Node.js on the host:

```shell
npx @devcontainers/cli up --workspace-folder .
npx @devcontainers/cli exec --workspace-folder . bash
```

`up` runs the initialization hook, builds the images and starts SQL Server and the
development container. `exec` opens a shell inside the container.
The CLI does not forward app ports. SQL Server (1433) and mock OIDC (7284) are already
published on host loopback. To open the apps in a browser on the host, publish their
ports on the `db` service in `.devcontainer/compose.deps.yml` in a local,
uncommitted change: the devcontainer shares that service's network namespace.
Published Docker ports also require changing the apps' HTTPS
launch-profile bind addresses from `localhost` to `0.0.0.0` locally; continue to
open them in the browser using `https://localhost`.

When using Docker Compose directly, run `sh .devcontainer/initialize.sh` before
starting services. Image builds do not need initialization, but SQL Server will
reject an empty password at startup.

`.devcontainer/compose.yml` includes `.devcontainer/compose.deps.yml` and adds the
development container. To run just the dependencies outside the devcontainer, use
`just deps-up`; `just deps-logs` shows their logs, and `just deps-down` removes them
and their SQL data. Do not run these alongside an existing devcontainer project.

## What the devcontainer sets up

On creation the devcontainer restores the solution, creates and trusts a development HTTPS
certificate inside the container, and starts:

- a local mock OpenID Connect provider. No DfE Sign-In account or credentials are needed for local development.
- a containerised MSSQL instance

SQL data lives in the SQL Server container's writable layer; no database volume is required.
It survives stop/start but is lost when that container is removed or recreated. Rebuilding
only the development container does not necessarily recreate the SQL Server container.

The `Funding` database is created empty, and the post-create step applies the EF Core
migrations to it. After pulling changes that add migrations, or if the SQL Server container
is recreated on its own, re-run them with `just migrations update`; see the [migrations how-to](../how-to/migrations.md).

The post-create step also builds the E2E project and installs Playwright's Chromium browser
and required system dependencies. With the API and web app running, use `just test-e2e`
to run the browser tests; see [Run E2E tests](../reference/local-development-setup.md#run-e2e-tests).

## Run the apps

### Trust the HTTPS certificates

The container configures `SSL_CERT_DIR` with the .NET development, system and mock OIDC
certificate directories so the web app can trust the API and both apps can trust the mock.
The initialisation script runs `openssl rehash` to index the mock certificate for directory lookup.
The browser on your host must also trust both certificates.

The mock certificate lasts one year; to renew it, remove
`.devcontainer/certs/mock-oidc.crt` and `.devcontainer/certs/mock-oidc.p12`, then rebuild
the container and trust the new public certificate.

If updating an existing container, run **Dev Containers: Rebuild Container** to apply the
HTTPS port forwarding and certificate-trust environment settings.

### Start the API and web app

Start the API and web app in separate terminals inside the container, from the repository root:

```shell
just run Api
```

```shell
just run Web
```

The apps use HTTPS only: web on port 7191 and API on port 7168. `just run` is equivalent
to `just run Web`, which enables hot reload. The separate mock identity provider
also uses HTTPS, on port 7284. No HTTP listeners are configured.

Open <https://localhost:7191> to use the web app. At the mock sign-in page, enter a
username to create a local development session; the mock supplies a fixed synthetic
organisation for that user.

The API exposes `/health` for liveness (no dependency checks) and `/health/ready` for
readiness. Readiness returns `200 Healthy` when EF Core can connect to the database,
or `503 Unhealthy` otherwise.

## Test and build

Run the lint, build and tests from the repository root:

```shell
just verify
```

Integration tests substitute SQLite and do not require SQL Server. Other tasks are
listed by `just --list`.

## Inspect the database

`sqlcmd` is installed in the container. Use the `just` recipe, which reads the connection
details from the environment:

```shell
just db-shell -Q "SELECT name FROM sys.tables"
```

## Next steps

- [Apply and manage database migrations](../how-to/migrations.md)
- [Local development setup reference](../reference/local-development-setup.md) - working
  without the dev container, DfE Sign-In secrets and debugging
