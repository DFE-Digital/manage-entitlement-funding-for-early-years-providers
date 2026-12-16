---
title: "ADR-0026: Forward DfE Sign-in access tokens from the web application to the API"
---

* Status: accepted

## Context and Problem Statement

Users authenticate to the web application through DfE Sign-in. The web application
and API are separately deployed components of the same service. The API is a
backend for this frontend, not an API offered to other consumers.

The API needs the authenticated user's identity to enforce provider-level
authorisation, as required by [ADR-0014](0014-tenant-isolation.md).

User authentication and calling-application authentication are separate concerns.
A user access token represents a user; it does not by itself establish that the
caller is our web application. Private connectivity restricts network reachability
but does not by itself establish the calling application's identity.

## Decision Drivers

* Retain a simple integration for the current single-consumer API.
* Keep provider and resource authorisation within the API.
* Reuse DfE Sign-in rather than introduce an application-specific token issuer.
* Allow workload authentication to be added without changing how users sign in.

## Considered Options

* Forward the DfE Sign-in access token to the API.
* Authenticate the web application using managed identity as well as conveying
  the authenticated user's identity.
* Exchange the DfE Sign-in identity for an application-issued user token.
* Remove the deployment boundary and use an in-process application boundary.

## Decision Outcome

For now, the web application will forward the authenticated user's DfE Sign-in
access token to the API as a bearer credential over HTTPS. The web application
will manage token renewal as part of the user's authentication session.

Use this same flow in every environment: the HTTPS mock OIDC provider locally,
DfE Sign-in's test environment for deployed development sites, and the appropriate
DfE Sign-in environment elsewhere. Do not maintain a separate direct development
login or locally signed development-token path.

The API will establish the user's identity through DfE Sign-in's UserInfo
endpoint rather than assume that the access token is a locally verifiable JWT.
The API will continue to enforce authorisation for the requested provider,
resource and operation. Authentication alone does not grant access to data.

This decision retains the current integration without adding token exchange or a
separate application-issued token. It is not a decision to support other API
consumers or a claim that the access token was issued specifically for this API.
The intended use and client-binding guarantees of DfE Sign-in tokens should be
confirmed against its integration contract.

### Planned follow-up: managed-identity authentication

We should add authentication of the web application's workload using its Azure
managed identity, in addition to the user's identity.

The API should validate an Entra token intended for the API and explicitly
authorise the web application's managed identity through an application
permission or equivalent identity restriction. Accepting any valid Entra token
would not establish the intended single-consumer boundary.

The workload credential and user credential or context will need to be conveyed
and validated separately. The precise application or platform enforcement
mechanism, and how both identities are carried, will be decided when this
follow-up is implemented. Users will continue to authenticate through DfE Sign-in.

Private networking should complement workload authentication, not replace it.
Network design must account for public access settings and alternative routes
to the API.

## Consequences

* The current user identity flow remains unchanged.
* API authentication depends on DfE Sign-in's UserInfo service; any caching must
  balance availability against the freshness of authentication information.
* Managed-identity authentication is follow-up work, not a control introduced
  by this ADR.
* Adding workload authentication will require changes to infrastructure, API
  authentication and the web application's HTTP client.
* Workload authentication will not replace user-level authorisation.

## Review

Review the timing and implementation of managed-identity authentication during
deployment and security design. Reconsider the wider approach if:

* The API gains another consumer or its network exposure changes.
* The web application and API become separate trust boundaries.
* DfE Sign-in's documented token contract requires a different arrangement.
* Token lifecycle, UserInfo availability or operational complexity makes the
  current approach unsuitable.

If independent deployment no longer provides sufficient benefit, an in-process
boundary remains an option: [ADR-0012](0012-capabilities-through-api.md) does not
require HTTP between components.
