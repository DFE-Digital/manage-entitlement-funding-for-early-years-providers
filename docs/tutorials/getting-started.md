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
- A POSIX shell (`sh`) and OpenSSL 1.1.1 or later on the host. Windows developers should use
  [WSL](https://learn.microsoft.com/windows/wsl/install): clone the repository inside the WSL
  filesystem and open it from there (for example with VS Code's WSL integration), with Docker
  available in WSL.
- Before the first build, a host-side initialization hook (`.devcontainer/initialize.sh`)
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
XML and YAML, markdownlint) are installed in the container automatically. VS Code forwards
ports 7191 (web), 7168 (API) and 7284 (mock OIDC), all using HTTPS, to your host.
Keep host ports 7191 and 7284 free rather than forwarding them to different local
ports, so browser redirects use the same URLs as the apps.

### JetBrains Rider

1. Open the repository in Rider and open the `.devcontainer/devcontainer.json` file.
2. Select the container icon in the gutter and choose **Create Dev Container and Mount Sources**,
   or use **Remote Development > Dev Containers** from the Welcome screen.
3. Rider starts the container and opens a backend IDE inside it.

Dev container support in Rider is version dependent; see the
[JetBrains documentation](https://www.jetbrains.com/help/rider/Dev_Containers.html) for
requirements. Forward ports 7191, 7168 and 7284 in Rider if they are not forwarded automatically.
Keep the web and mock ports unchanged on the host.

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
uncommitted change. Published Docker ports also require changing the apps' HTTPS
launch-profile bind addresses from `localhost` to `0.0.0.0` locally; continue to
open them in the browser using `https://localhost`.

When using Docker Compose directly, run `sh .devcontainer/initialize.sh` first.

## What the container sets up

On creation the container restores the solution, creates and trusts a development HTTPS
certificate inside the container, and starts a local mock OpenID Connect
provider. The web app uses it for the normal sign-in flow, and the API verifies the
resulting access token through the mock provider's UserInfo endpoint. No DfE Sign-In
account or credentials are needed for local development. The mock's issuer URL is
`https://localhost:7284/default`; its health endpoint is <https://localhost:7284/isalive>.
After changing the mock's port or port-forwarding configuration, run **Dev Containers:
Rebuild Container** and restart the apps to apply the changes.
The API connection string is
supplied through the `ConnectionStrings__Funding` environment variable.

SQL data lives in the SQL Server container's writable layer; no database volume is required.
It survives stop/start but is lost when that container is removed or recreated. Rebuilding
only the development container does not necessarily recreate the SQL Server container.

The `Funding` database is created empty, and the post-create step applies the EF Core
migrations to it. After pulling changes that add migrations, or if the SQL Server container
is recreated on its own, re-run them with `just migrations update`; see the [migrations how-to](../how-to/migrations.md).

## Run the apps

### Trust the HTTPS certificates

The container configures `SSL_CERT_DIR` so the web app can trust the API's development
certificate, and `SSL_CERT_FILE` so both apps trust the mock OIDC certificate.
The browser on your host must also trust both certificates; trusting a separate
certificate generated on the host is not sufficient.

Export the apps' public certificate:

```shell
dotnet dev-certs https --export-path /tmp/manage-entitlement-funding-dev-cert.crt --format PEM
```

Download that file and `.devcontainer/certs/mock-oidc.crt` using your editor, and import
both into your host OS or browser's trusted certificate store. See the
[.NET certificate trust guidance](https://learn.microsoft.com/aspnet/core/security/enforcing-ssl#trust-the-aspnet-core-https-development-certificate)
for platform-specific details. These are public certificates; do not export or share
private keys or the `.p12` keystore. Repeat the relevant import if a certificate is
regenerated. The mock certificate lasts one year; to renew it, remove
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

The web app stores OIDC tokens in the authenticated session and forwards the access
token to the API. The API discovers the identity provider's UserInfo endpoint from
`Authority` to establish the user's identity and organisation; it does not accept
the ID token as an API bearer credential. The local mock provides synthetic user
and organisation details. The API does not require the client secret for UserInfo
requests.

Successful UserInfo responses are cached in memory per access-token hash for five
minutes, without sliding expiration. A replacement access token requires a new
lookup. This intentionally permits up to five minutes of delayed token expiry,
revocation or organisation changes, since opaque access-token expiry cannot be
checked locally. Invalid responses are not cached, and a DSI outage after a cache
miss returns HTTP 503 rather than using stale authentication. Both local development
and deployed environments use HTTPS for the identity provider.

The solution has been set up to enable running of the API and Web projects in debug
simultaneously. You will need to select the **Run and Debug** panel in VS Code, and
check that the drop-down list has selected *Launch Both (API + Web)*; then hitting
F5 should do exactly that, using the same HTTPS ports. You may need to explicitly
*build* the solution first. The certificate trust steps above apply to debugging too.

Also, in developmnent only, it is possible to set up a symmetric signing key for dummy tokens to avoid having to rely
on DfE Sign-In. This key should live in your project's secrets.

To generate the key, from a Terminal:

```shell
[Convert]::ToBase64String(
  [System.Security.Cryptography.RandomNumberGenerator]::GetBytes(32)
)
```

The output will be a string of characters. Copy this.

To add this to user secrets in the API project:

```shell
cd src/Dfe.ManageEntitlementFunding.Api

dotnet user-secrets set "DevelopmentJwt:SigningKey" "your-generated-key"
```

And to add it to user secrets in the Web project:

```shell
cd src/Dfe.ManageEntitlementFunding.Web

dotnet user-secrets set "DevelopmentJwt:SigningKey" "your-generated-key"
```

This will set the secret ready to be used for local authentication in development, the development
authentication mechanism is explicitly disabled outside the development environment.
