---
title: Deploy development sites
layout: sub-navigation
sectionKey: How-to guides
includeInBreadcrumbs: true
eleventyNavigation:
  parent: How-to guides
  key: Deploy development sites
---

Use this guide to configure the persistent development site and disposable
internal PR sites. Use synthetic data only. For the configuration model and
security limits, see the [development deployment reference](../reference/development-deployments.md).

## Azure Prerequisites

- A subscription to deploy into
- A deployment identity with permission to register resource providers at
  subscription scope (`*/register/action`). Terraform registers the providers
  listed in `resource_providers_to_register` in
  `infrastructure/terraform/providers.tf`; add to that list when using a new Azure service.
- Sufficient quota for required resources e.g. F1 VMs
  - You may need to request quota in order to nudge total regional quota
- An app registration configured to allow OIDC access from GitHub

## Configure deployment access

1. In the repository's **Settings > Environments > development**, configure:

   | Secret | Purpose |
   | --- | --- |
   | `AZURE_CLIENT_ID` | Existing Azure deployment identity's client ID |
   | `AZURE_TENANT_ID` | Tenant used for Azure deployment OIDC |
   | `AZURE_SUBSCRIPTION_ID` | Development subscription |
   | `DEVELOPMENT_BASIC_AUTH_PASSWORD` | Generated shared password of at least 32 characters |
   | `DFE_SIGN_IN_CLIENT_ID` | Registered DfE Sign-in **test** client ID |
   | `DFE_SIGN_IN_CLIENT_SECRET` | Client secret for that test client |

2. Generate and distribute the site password using approved password-management
   tooling.

3. Configure the client in DfE Sign-in's test environment. Deployments use
   `https://test-oidc.signin.education.gov.uk`, not the local mock or the production
   identity provider. The client must support the authorization-code flow and
   the `openid`, `profile`, `email`, `organisation` and `offline_access` scopes.

4. Register the exact URLs for **each** deployed Web app, including PR sites:

   - Sign-in redirect: `https://<web-app-name>.azurewebsites.net/auth/cb`
   - Post-logout redirect: `https://<web-app-name>.azurewebsites.net/signout-callback-oidc`

   Development Web app names are `eyentitlementfunding-main-web` or
   `eyentitlementfunding-pr-<number>-web`. The workflow does not register these URLs
   with DfE Sign-in. Arrange registration before testing sign-in on a new PR site;
   do not assume wildcard redirect URLs are supported. Remove obsolete PR URLs
   when their sites are deleted.

## Deploy and verify a site

1. Review the infrastructure changes before triggering deployment.
2. Open or update a trusted, same-repository, non-draft PR to deploy its site.
   Updates to `main` deploy the persistent site.
3. Once deployed, the workflow outputs the web url in the job summary.
4. Access the web site and use HTTP basic auth for the initial gate.
5. Follow the application sign-in flow using a DfE Sign-in test account. Verify
   that a linked test organisation is available, protected API-backed pages
   load, and sign-out ends the application and identity-provider sessions.

The workflow fails before Azure login if the client credentials are missing or
blank. Updating the GitHub secrets requires redeploying each affected site.

Closing a PR removes an ephemeral PR instance. The site deployed from `main` is never
torn down.

## Rotate the shared site password

1. Generate a new password of at least 32 characters.
2. Update `DEVELOPMENT_BASIC_AUTH_PASSWORD` in the development GitHub environment.
3. Redeploy `main` and every active PR site that needs the new password. Updating
   the GitHub secret alone does not change running apps.
4. Distribute the replacement using approved password-management tooling.

## Check the gate locally

Set `DevelopmentBasicAuthPassword` in the Web project's user secrets and enable
`DevelopmentBasicAuthEnabled` for the local process. Never put credentials in
checked-in application settings. Unset the flag afterwards to restore the normal
local flow.
