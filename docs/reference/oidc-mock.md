---
title: OIDC Mock
layout: sub-navigation
sectionKey: Reference
order: 5
includeInBreadcrumbs: true
eleventyNavigation:
  parent: Reference
  key: OIDC Mock
---

The web app stores OIDC tokens in the authenticated session and forwards the access
token to the API. The API discovers the identity provider's UserInfo endpoint from
`Authority` to establish the user's identity and organisation; it does not accept
the ID token as an API bearer credential. The local mock provides synthetic user
and organisation details. The API does not require the client secret for UserInfo
requests.

The web app automatically renews access tokens when needed. If the identity
provider rejects renewal with `invalid_grant`, the session has no saved access or
refresh token, or the API rejects the access token with HTTP 401, the web app clears
its local session and starts OIDC sign-in again, returning to the requested URL
afterwards. Other token acquisition failures, API permission denials (HTTP 403),
and upstream outages remain errors rather than triggering sign-in.

Successful UserInfo responses are cached in memory per access-token hash for five
minutes, without sliding expiration. A replacement access token requires a new
lookup. This intentionally permits up to five minutes of delayed token expiry,
revocation or organisation changes, since opaque access-token expiry cannot be
checked locally. Invalid responses are not cached, and a DSI outage after a cache
miss returns HTTP 503 rather than using stale authentication. Both local development
and deployed environments use HTTPS for the identity provider.
