# Manage entitlement funding for early-years providers

A service that allows authenticated early years providers to manage the data
they need to submit claims to local authorities for their provision of statutory
childcare entitlements.

## Project structure

```text
manage-entitlement-funding-for-early-years-providers/
├─ docs/ -- Technical documentation, including architecture decisions under reference/decisions/
├─ prototypes/ -- Proofs of concept and prototype implementations
├─ src/
├─ infrastructure/ -- Bicep Terraform-backend bootstrap and Terraform configuration.
├─ tests/
```

## Documentation

The [technical documentation](https://dfe-digital.github.io/manage-entitlement-funding-for-early-years-providers/) is automatically published and hosted on GitHub Pages.

The documentation site covers:

- [Getting Started Guide](https://dfe-digital.github.io/manage-entitlement-funding-for-early-years-providers/tutorials/getting-started/).
- [Architecture decisions](docs/reference/decisions/README.md).
- [Development deployment how-to](docs/how-to/deploy-development-sites.md).
- [Development deployment reference](docs/reference/development-deployments.md).

### Previewing the documentation

With Node.js 22.16 or later installed:

```powershell
cd docs
npm ci --ignore-scripts
npm start
```

Open the local URL printed by Eleventy. Markdown lives directly under `docs/`;
`npm run build` writes generated output to `artifacts/docs/` in the repository
root. Dependencies remain in `docs/node_modules/`. Both directories are ignored
by Git.

## Continuous integration

There are three triggered workflow entry points:

| Workflow | Checks | Deployment |
| --- | --- | --- |
| [workflow-pr.yml](.github/workflows/workflow-pr.yml) | Repository lint, application tests, security and infrastructure on every PR, including docs-only PRs | Development for eligible PRs; cleanup on close |
| [workflow-main-release.yml](.github/workflows/workflow-main-release.yml) | The same checks on pushes to `main` and `release/**`, except docs-only changes | Development from `main`; release placeholder from `release/**` |
| [workflow-docs.yml](.github/workflows/workflow-docs.yml) | Markdown lint and docs build for documentation-related PRs and pushes to `main` or `release/**` | GitHub Pages from `main` only |

Entry points use the `workflow-` prefix; reusable workflows use capability names,
such as `check-dotnet.yml`, `lint-repository.yml` and `deploy-development.yml`.
Build, test and coverage steps live together in the .NET workflow rather than
separate local composite actions. Native GitHub path
filters handle docs-only pushes; no custom change-detection script is needed.
Docs-only means every changed path matches `docs/**`, `**/*.md`, or a root
`.markdownlint*` configuration. Mixed code/docs pushes run both workflows.
Changes to the docs workflow or `justfile` also trigger documentation checks.

### Branch protection

Require the individual checks from PR validation:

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
non-draft PRs targeting `main`, excluding Dependabot. Docs-only PRs still run all
checks and eligible PR deployments; docs-only pushes do not redeploy the application.
PR cleanup runs on close through `pull_request_target`; that event does not run
checks or deploy.
Release deployment deliberately only logs a placeholder, without Azure access.
Manual main/release runs validate code without deploying; manual docs runs publish
Pages only when run on `main`.

### Build once, deploy the tested package

[check-dotnet.yml](.github/workflows/check-dotnet.yml) restores and builds the
solution in Release once. Unit and integration tests use `--no-build --no-restore`.
After successful tests and coverage checks,
[package-dotnet.sh](.github/scripts/package-dotnet.sh) publishes API and Web with
the same flags and packages their output into ZIP files. It compares the
published first-party assemblies against the build outputs, then verifies that
creating the self-contained Linux migration bundle did not modify those outputs.
EF tooling separately compiles its migration host and runtime-specific project
dependencies, including the API. Those are for the migration executable only;
they do not replace the tested assemblies in the deployment ZIPs.

The immutable deployment artifact contains `Api.zip`, `Web.zip`, `efbundle`,
commit/run metadata and SHA-256 checksums. The application workflow returns its
artifact ID to the entry point, which passes it directly to deployment. Deployment
downloads that specific artifact from the current run and verifies checksums and
commit/run metadata before accessing Azure. It does not restore, build or publish
application code. Destroy operations need no application artifact.

The same flow applies to PRs, `main`, release branches and manual code checks.
Rerunning deployment uses the artifact ID returned by its application dependency,
not the latest artifact from another run. Release deployment currently only
reports the artifact ID; future environments should promote that artifact rather
than rebuild it.

Tests currently exercise build outputs, not the launched ZIP packages. Smoke or
E2E tests against the published apps would be a separate verification stage.

### Validating workflows locally

The devcontainer includes actionlint. Rebuild the container after updating its
Dockerfile, then run `just lint-workflows` when changing workflows. `just lint`
also includes this check, and CI runs it in the repository-lint stage.

The container and CI pin actionlint to the same version. Its optional ShellCheck
integration is disabled so workflow validation is consistent across environments.
The configuration exempts only the `concurrency.queue` compatibility warning in
the Terraform deployment workflow: GitHub supports `queue: max`, but actionlint
1.7.12 does not yet recognise it. Remove the exception when upgrading to a version
that supports this property.
