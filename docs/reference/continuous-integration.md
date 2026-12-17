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
| [workflow-ci.yml](https://github.com/DFE-Digital/manage-entitlement-funding-for-early-years-providers/blob/main/.github/workflows/workflow-ci.yml) | Repository lint, application tests, security and infrastructure on every PR and non-docs-only push to `main` | Main instance for pushes to `main`; PR instance for eligible PRs; cleanup on close |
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
non-draft PRs targeting `main`, excluding Dependabot. The deployment target is
`main` for the main branch and `pr-<number>` for an eligible PR.
Other branch pushes do not trigger CI; their pull requests do.
Docs-only PRs still run all checks and eligible PR deployments; docs-only pushes
do not redeploy the application.

PR cleanup runs on close through `pull_request_target`; that event does not run
checks or deploy. Manual CI runs validate code without deploying; manual docs
runs publish Pages only when run on `main`.

PR validation cancels superseded runs for the same PR. Main pushes and manual
runs are not cancelled by subsequent runs. PR cleanup uses a separate concurrency
group, so closing a PR does not cancel its cleanup.

## Build once, deploy the tested package

[application.yml](https://github.com/DFE-Digital/manage-entitlement-funding-for-early-years-providers/blob/main/.github/workflows/application.yml)
restores and builds the solution in Release once. Unit and integration tests use
`--no-build --no-restore`. After successful tests and coverage checks,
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

Tests currently exercise build outputs, not the launched ZIP packages. Smoke or
E2E tests against the published apps would be a separate verification stage.

## Workflows call the justfile

Workflow steps run `just` recipes from the `ci` group (see `just --list`) rather than
repeating the underlying commands, so CI and local runs stay identical. `just verify`
is the local pre-push equivalent, but CI runs its steps separately and does not call it.

## Recovering the stale PR 84 deployment lock

CI no longer cancels an active run when a new commit arrives, so a deployment can
finish and release its Terraform state lock. Azure state leases do not expire
automatically.

For the existing PR 84 lock, first confirm that the previous deployment has stopped
before triggering another CI run. Deployment of `pr-84` temporarily releases only the known lock
`bfd7dd00-5b61-f346-348f-a7d343ad97c3` on `pr-84`, and redeploys using CI's Azure
credentials. The recovery runs inside the usual deployment concurrency group and
backend network access window. It fails if the lock ID no longer matches.
Do not trigger it while another apply is running. Remove this temporary recovery step
after the deployment succeeds.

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
