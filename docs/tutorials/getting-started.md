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
- A POSIX shell (`sh`) and OpenSSL on the host. Windows developers should use
  [WSL](https://learn.microsoft.com/windows/wsl/install): clone the repository inside the WSL
  filesystem and open it from there (for example with VS Code's WSL integration), with Docker
  available in WSL.
- Before the first build, a host-side initialization hook (`.devcontainer/initialize.sh`)
  generates a random SQL Server password in the ignored `.devcontainer/.env` file. Later
  starts reuse that file. Do not commit it or delete it while reusing an existing SQL Server
  container.

## Open the dev container

Choose one of the following.

### VS Code

1. Install the [Dev Containers extension](https://marketplace.visualstudio.com/items?itemName=ms-vscode-remote.remote-containers).
2. Open the repository folder in VS Code.
3. Select **Reopen in Container** when prompted, or run **Dev Containers: Reopen in Container**
   from the command palette.

The recommended extensions (C#, C# Dev Kit, GitHub Actions, HashiCorp Terraform, Red Hat
XML and YAML, markdownlint) are installed in the container automatically. VS Code forwards
ports 5286 (web) and 5095 (API) to your host.

### JetBrains Rider

1. Open the repository in Rider and open the `.devcontainer/devcontainer.json` file.
2. Select the container icon in the gutter and choose **Create Dev Container and Mount Sources**,
   or use **Remote Development > Dev Containers** from the Welcome screen.
3. Rider starts the container and opens a backend IDE inside it.

Dev container support in Rider is version dependent; see the
[JetBrains documentation](https://www.jetbrains.com/help/rider/Dev_Containers.html) for
requirements. Forward ports 5286 and 5095 in Rider if they are not forwarded automatically.

### Dev Container CLI (`npx`)

Use this to work from a terminal or another editor. It requires Node.js on the host:

```shell
npx @devcontainers/cli up --workspace-folder .
npx @devcontainers/cli exec --workspace-folder . bash
```

`up` runs the initialization hook, builds the images and starts SQL Server and the
development container. `exec` opens a shell inside the container.
The CLI does not forward ports, and the SQL Server and app ports are not published on the
host, so to open the apps in a browser on the host publish the ports yourself,
for example by adding a `ports` entry to `.devcontainer/compose.yml` in a local,
uncommitted change.

When using Docker Compose directly, run `sh .devcontainer/initialize.sh` first.

## What the container sets up

On creation the container restores the solution and creates a local development signing
key for both apps, so you can sign in without DfE Sign-In. The API connection string is
supplied through the `ConnectionStrings__Funding` environment variable.

SQL data lives in the SQL Server container's writable layer; no database volume is required.
It survives stop/start but is lost when that container is removed or recreated. Rebuilding
only the development container does not necessarily recreate the SQL Server container.

The `Funding` database is created empty, and the post-create step applies the EF Core
migrations to it. After pulling changes that add migrations, or if the SQL Server container
is recreated on its own, re-run them with `just migrations update`; see the [migrations how-to](../how-to/migrations.md).

## Run the apps

Start the API and web app in separate terminals inside the container, from the repository root:

```shell
ASPNETCORE_URLS=http://0.0.0.0:5095 dotnet run --no-launch-profile --project src/Dfe.ManageEntitlementFunding.Api
```

```shell
ASPNETCORE_URLS=http://0.0.0.0:5286 dotnet run --no-launch-profile --project src/Dfe.ManageEntitlementFunding.Web
```

Open <http://localhost:5286> to use the web app.

The API exposes `/health` for liveness (no dependency checks) and `/health/ready` for
readiness. Readiness returns `200 Healthy` when EF Core can connect to the database,
or `503 Unhealthy` otherwise, without exposing connection details.
It does not create schema or apply migrations.

## Test and build

Run the tests from the repository root:

```shell
just test
```

Integration tests substitute SQLite and do not require SQL Server. Other tasks, including
`just build`, `just check` and `just lint`, are listed in the `justfile`.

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
