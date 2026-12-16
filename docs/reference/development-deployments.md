---
title: Development deployment reference
layout: sub-navigation
sectionKey: Reference
order: 3
includeInBreadcrumbs: true
eleventyNavigation:
  parent: Reference
  key: Development deployment reference
---

## Purpose and limits

The development environment; including deployments triggered by pushes to `main`
and deployments from PR branches, are intended to support feature work.

They do not constitute the final infrastructure design. You should only use synthetic
data, and connect only to staging or development services.

For setup and acceptance checks, see
[Deploy and verify development sites](../how-to/deploy-development-sites.md).
The access-control decision is recorded in
[ADR-0020](decisions/0020-development-site-basic-auth.md).

The persistent `main` deployment and eligible internal PR deployments use the same
development subscription and GitHub environment. Each has a dedicated application
resource group and Terraform state key. The shared backend is outside the PR
lifecycle; closing a PR removes its application resources, not the backend.

The workflow temporarily opens backend storage access for the runner, then
attempts `terraform init` up to three times, waiting 30 seconds between failures
to allow access changes to propagate. If all attempts fail, the job fails.
Backend access cleanup runs even when initialisation fails.

## Hosting and cost

Each deployment uses the same development subscription and `development` GitHub environment.
They create a dedicated Azure resource group and terraform state key. Note that the
shared backend for deployments (bicep bootstrap) is outside of the PR lifecycle.

The Web and API apps share one Linux App Service plan per deployment. The default
SKU is `F1`; the intention is to minimise costs. Free hosting has no SLA, no
Always On, and a daily CPU quota per app.

The development API uses `/health` for App Service health checks, paired
with the provider-required 10-minute eviction setting. Free hosting supports
health metrics but not unhealthy-instance replacement. Both health-check settings
are omitted outside development.

The Web app is served directly from its HTTPS `azurewebsites.net` hostname.
Front Door is deliberately omitted: it adds a standing charge per deployment
without being needed for this temporary access gate.

The Terraform backend's storage, private endpoint and diagnostics still incur
charges.

We can and should reconsider this if it proves inconvenient; but at the same time
bear in mind that ephemeral deployments are not free.

## Database and readiness

Each deployment also provisions an Azure SQL logical server and a Basic-tier `Funding`
database (2 GB). These incur charges independently of the free App Service plan and are
removed with the deployment's application resource group.

Terraform generates a separate SQL administrator password for each deployment and injects
an encrypted, certificate-validated `ConnectionStrings__Funding` setting into the API
only. This credential is sensitive Terraform state and App Service configuration: do not
print it or export it to workflow outputs. The Web app has no direct database access.

For these temporary deployments, the SQL firewall allows Azure services (`0.0.0.0`).
This includes other Azure tenants, not just this deployment; SQL authentication is still
required. There is no client-IP rule for direct developer access. Private networking,
managed identity and a least-privilege application database user remain future deployment
design work before using real data.

The application workflow builds in Release, runs tests without rebuilding, then
publishes API and Web with `--no-build --no-restore`. It checks that published
first-party assemblies match the tested build outputs. It also creates a
self-contained Linux EF Core migration bundle with `--configuration Release --no-build`,
using placeholder configuration, without database access or deployment credentials.
EF tooling separately compiles the migration host and its runtime-specific project
dependencies, including the API. These are separate from the tested deployment
ZIPs; the tested application assembly checksums must remain unchanged.

API/Web ZIPs and the migration bundle are uploaded as one immutable artifact with
commit/run metadata and SHA-256 checksums. Deployment receives that artifact's ID
from the application job and downloads it from the current workflow run, verifying
its checksums and source commit/run before Azure login. Application code is not
restored, built or published during deployment.

Deployment reads the connection string from Terraform, exports
`ConnectionStrings__Funding`, and passes it to the downloaded bundle's
`--connection` option when applying migrations. The runner's SQL firewall rule is
removed when the migration step exits. Destroy operations do not download or run
application artifacts.

`/health` remains a dependency-free liveness check. `/health/ready` checks database
connectivity through the application's EF context, returning `200 Healthy` or
`503 Unhealthy` without connection details. Future required dependencies should join
the `ready` health-check tag. These routes do not require a bearer token, but deployed
API ingress restrictions still apply.

The existing App Service probe remains on `/health`; no workflow, monitor or external
caller for `/health/ready` is configured yet. How readiness will be called in deployment
is a separate decision.

## Shared-password access gate

The Web app follows Accessing Childcare's
[development Basic Auth approach](https://github.com/DFE-Digital/accessing-childcare-entitlement-checker/blob/main/src/Dfe.Acec.Web/DevelopmentExtensions.cs).
The browser prompts for a username and password before the DfE Sign-in test
login. Any username is accepted by the outer gate; only the shared password is
checked. The gate does not establish the application's user identity.

Terraform sets `DevelopmentBasicAuthEnabled=true` and supplies
`DevelopmentBasicAuthPassword` through App Service settings. When enabled, a
missing or blank password fails application startup rather than opening access.
The gate cannot be enabled outside the ASP.NET Core Development environment.
Local development leaves it disabled by default.

Share the password only through an approved
channel and rotate it when team access changes or disclosure is suspected.

## Identity-provider configuration

Deployed development sites use DfE Sign-in's test environment at
`https://test-oidc.signin.education.gov.uk`. Local development uses the HTTPS mock
OIDC provider. Both use the same authentication implementation: OIDC sign-in and
an application cookie in Web, access-token forwarding to the API, and UserInfo
verification in the API. There is no direct simulated login or application-issued
development JWT.

Terraform supplies `DfESignIn__Authority` to both apps, and `DfESignIn__ClientId`
and `DfESignIn__ClientSecret` to Web only. Client credentials are supplied through
the development GitHub environment. Each site's sign-in and post-logout callback
URLs must be registered with the test client; registration is not automated by
the deployment workflow. See the [deployment how-to](../how-to/deploy-development-sites.md).
Terraform validates the OIDC authority and requires non-blank client credentials
Both discovery and UserInfo require HTTPS in every environment.

The client secret is sensitive Terraform state and App Service configuration.
Restrict access to state and plan files, and never print the secret in logs.

## Environment safeguards

Terraform accepts `development`, `staging` and `production`, mapping them to the
ASP.NET Core environments `Development`, `Staging` and `Production`. The existing
deployment and cleanup workflows still target development only. Accepting other
environment identifiers does not establish a staging or production deployment:
their pipelines, real sign-in configuration, hosting and operational controls
remain separate work.

Development Basic Auth settings are omitted outside development, and its password
is not required for those environments. Staging and production must supply their
own appropriate OIDC authority and client credentials.

## Credentials and state

The browser password is supplied through
the development GitHub environment; see the [deployment how-to](../how-to/deploy-development-sites.md).

The workflow passes the shared site password as the sensitive Terraform variable
`development_basic_auth_password`, validates it before Azure login, and never
outputs it.

## API and deployment access

The API is not protected by the browser's Basic Auth header. It authenticates
forwarded DfE Sign-in access tokens through UserInfo. Its App Service ingress rules allow
the Web app's full possible outbound IPv4 pool and deny other callers. The
current outbound list alone did not cover the observed source address in a
development deployment. These addresses
can be shared with other Azure apps, so the allowlist supplements authentication;
it is not proof of caller identity or a private-network boundary.

Terraform derives the ingress rules from the Web app. Its API URL uses the
standard public-Azure App Service hostname so the Web app can be created before
the API, avoiding a dependency cycle. If the hosting model or hostname convention
changes, revisit both the URL and these ingress rules.

## Pipeline trust and teardown

The `workflow-ci.yml` entry point calls reusable validation and deployment workflows.
Documentation has a separate `workflow-docs.yml` workflow. See the
[continuous integration reference](continuous-integration.md) for workflow triggers
and branch-protection checks.
Application deployment waits for repository lint, application tests, security
scanning and infrastructure validation to pass. Every PR runs these checks, including
documentation-only PRs. Documentation-only pushes skip application deployment.
Pushes to `main` deploy to the main instance; eligible PRs deploy to their
`pr-<number>` instance. There is no release deployment workflow.

Only trusted same-repository, non-draft PRs deploy automatically. Fork PRs do not.

Internal contributors are deliberately trusted with permissions to stand up and tear
down environments in the `development` subscription.
