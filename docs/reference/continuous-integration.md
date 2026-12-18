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
remains separate. There is no release deployment workflow.

Build, test and coverage steps live together in the .NET workflow rather than
separate local composite actions. Native GitHub path filters handle docs-only
pushes; no custom change-detection script is needed. Docs-only means every changed
path matches `docs/**`, `**/*.md`, or a root `.markdownlint*` configuration.
Mixed code/docs pushes run both workflows. Changes to the docs workflow or
`justfile` also trigger documentation checks.

## Branch protection and deployment eligibility

Require the individual checks from CI:

- **Repository lint / lint**
- **Application / Build, test and package**
- **Security / Trivy Scan**
- **Infrastructure / Validate infrastructure**

PR validation has no path filtering, so these checks are produced for every PR.
Confirm their displayed names from a first GitHub run when configuring protection.
Do not require the path-filtered documentation workflow: skipped workflow checks
can remain pending. Repository lint still checks all Markdown on every PR.
Application deployment waits for all four validation jobs to pass.

Development deployment is restricted to pushes to `main` and same-repository,
non-draft PRs targeting `main`, excluding Dependabot, that carry the `deploy`
label. Nothing is deployed from forks. The deployment target is
`main` for the main branch and `pr-<number>` for an eligible PR.
Other branch pushes do not trigger CI; their pull requests do.
Docs-only PRs still run all checks, and eligible PR deployments if labelled; docs-only pushes
do not redeploy the application. Adding or removing any label re-runs the PR checks.

PR cleanup runs on close, or when the `deploy` label is removed, through
`pull_request_target`; that event does not run checks or deploy. Manual CI runs validate code without deploying; manual docs
runs publish Pages only when run on `main`.

PR validation cancels superseded runs for the same PR. Main pushes and manual
runs are not cancelled by subsequent runs. PR cleanup uses a separate concurrency
group, so closing a PR does not cancel its cleanup.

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

## SDK alignment

`global.json` selects the SDK for local commands and `actions/setup-dotnet`.
Its `latestPatch` roll-forward permits servicing patches within the specified
feature band, not later feature bands. The devcontainer .NET feature declares the
same SDK version explicitly. Update both declarations together: `just lint-sdk`
checks equality and the roll-forward policy, and runs in `just lint`, `just verify`
and the CI lint job.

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
