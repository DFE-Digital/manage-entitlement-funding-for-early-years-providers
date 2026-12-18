---
title: Continuous integration reference
layout: sub-navigation
sectionKey: Reference
includeInBreadcrumbs: true
eleventyNavigation:
  parent: Reference
  key: Continuous integration reference
---

## Workflow entry points

| Workflow | Checks | Deployment |
| --- | --- | --- |
| [workflow-ci.yml](https://github.com/DFE-Digital/manage-entitlement-funding-for-early-years-providers/blob/main/.github/workflows/workflow-ci.yml) | Repository lint, application tests, security and infrastructure on every PR and non-docs-only push to `main` | Main instance for pushes to `main`; PR instance for eligible PRs labelled `deploy`; cleanup on close or when the label is removed |
| [workflow-docs.yml](https://github.com/DFE-Digital/manage-entitlement-funding-for-early-years-providers/blob/main/.github/workflows/workflow-docs.yml) | Markdown lint and docs build for documentation-related PRs and pushes to `main` | GitHub Pages from `main` only |

CI is the single entry point for application checks and development deployment.
It calls reusable workflows named by capability, such as `application.yml`,
`lint.yml` and `deploy.yml`. Documentation publishing
remains separate. There is no release deployment yet.

Docs-only changes have a separate workflow to reduce CI time on merges to
`main`. See the workflow files for details of which paths trigger which
runs.

## Branch protection rules & Deployments

A PR can only be merged when required checks pass, including an E2E test run
against a local instance. Checks run for all PRs, including docs-only.

It's also possible to deploy into Azure (under the `development` subscription)
from any same-repository PR. To do this, apply the `deploy` label; deployment
starts after the required validation jobs pass, and the workflow reports the
URL in the logs. Fork PRs and Dependabot PRs are not deployed.
A cleanup workflow runs automatically when the PR is closed or the label is
removed.

After the branch is merged into `main`; the workflow deploys the application
to the `main` instance in the `development` subscription.

## End-to-end tests

The E2E scenarios are tagged by the identity provider they need:

- `@local-identity` scenarios use the local mock OIDC server.
- `@deployed-identity` scenarios expect the real DfE Sign-in test environment.
  Signing in with real credentials is not covered yet, so these only check that
  the start button hands over to DfE Sign-in.

The application job runs local E2E tests on every PR, non-docs-only push to `main`
and manual CI run. It builds Release once on the runner, then uses `just deps-up`
to initialize credentials/certificates and start SQL Server, database initialization
and mock OIDC from `.devcontainer/compose.deps.yml`. No devcontainer image is built.
These tests need no repository secrets, so they also run for forks.

`just trust-dev-cert` creates and trusts the HTTPS development certificate that the
apps serve, and `just setup-e2e Release` installs Chromium and its system packages.
The test browser ignores certificate errors on localhost, so it needs no certificate
setup of its own.
`just test-e2e Release --no-build --no-restore` runs everything except
`@deployed-identity` against the Release API and Web apps, which the tests host
in-process with Kestrel on their usual ports after applying migrations. The job
reports dependency logs on failure and always removes the
containers with `just deps-down`. `just deps-logs` also shows their logs locally.
Local E2E failures block packaging and deployment.

The devcontainer's `.devcontainer/compose.yml` includes the same dependency file.
SQL Server owns the shared network namespace; mock OIDC and the devcontainer join
it. SQL Server and OIDC ports are published only on host loopback, so runner and
devcontainer clients use the same localhost addresses and OIDC issuer URL.

After a deployment, [e2e-deployed.yml](https://github.com/DFE-Digital/manage-entitlement-funding-for-early-years-providers/blob/main/.github/workflows/e2e-deployed.yml)
waits for the web app to respond, then runs `just test-e2e-deployed` (everything except
`@local-identity`) against the deployed URL using the development Basic Auth password.
This happens for `main` and for PRs labelled `deploy`.

## Build once, deploy the tested package

[application.yml](https://github.com/DFE-Digital/manage-entitlement-funding-for-early-years-providers/blob/main/.github/workflows/application.yml)
restores and builds the solution in Release once. Unit and integration tests use
`--no-build --no-restore`, as do local E2E tests against the Release apps.
After successful tests and coverage checks,
[package-dotnet.sh](https://github.com/DFE-Digital/manage-entitlement-funding-for-early-years-providers/blob/main/.github/scripts/package-dotnet.sh)
publishes API and Web with the same flags and packages their output into ZIP
files. It compares the published first-party assemblies against the build outputs,
then verifies that creating the self-contained Linux migration bundle did not
modify those outputs. EF tooling separately compiles its migration host and
runtime-specific project dependencies, including the API. Those are for the
migration executable only; they do not replace the tested assemblies in the
deployment ZIPs.

The immutable deployment artifact contains `Api.zip`, `Web.zip`, `efbundle`,
commit/run metadata and SHA-256 checksums. The application workflow returns its
artifact ID to CI, which passes it directly to deployment. Deployment downloads
that specific artifact from the current run and verifies checksums and commit/run
metadata before accessing Azure. It does not restore, build or publish application
code. Destroy operations need no application artifact.

The same flow applies to PRs, `main` and manual code checks. Rerunning deployment
uses the artifact ID returned by its application dependency, not the latest
artifact from another run. Future environments should promote that artifact
rather than rebuild it.

Unit and integration tests exercise build outputs, not the launched ZIP packages.
The deployed E2E tests are the check on the published apps.

## Workflows call the justfile

Workflow steps run `just` recipes from the `ci` group (see `just --list`) rather than
repeating the underlying commands, so CI and local runs stay identical. `just verify`
is the local pre-push equivalent, but CI runs its steps separately and does not call it.
It does not start containers or run browser tests; run the Release sequence above
to reproduce the local E2E stage.

## Deployment concurrency

CI no longer cancels an active run when a new commit arrives, so a deployment can
finish and release its Terraform state lock. Azure state leases do not expire
automatically.

## Validating workflows locally

The devcontainer includes actionlint. Rebuild the container after updating its
Dockerfile, then run `just lint-workflows` when changing workflows. `just lint`
also includes this check, and CI runs it in the repository-lint stage.

The container and CI pin actionlint to the same version. Its optional ShellCheck
integration is disabled so workflow validation is consistent across environments.
The configuration exempts only the `concurrency.queue` compatibility warning in
the Terraform deployment workflow: GitHub supports `queue: max`, but actionlint
1.7.12 does not yet recognise it. Remove the exception when upgrading to a version
that supports this property.
