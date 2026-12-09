---
title: "ADR-0024: Public Ingress and Application Delivery Service"
---

## Status

**Status:** Preferred option identified; decision pending DfE network/platform review and confirmation of requirements.

**Date:** 6 December 2026

**Author:** Robin Appleton-Power

## Context

MEFEYP is a DfE digital service intended to support early-years providers and childminders in England with parental declarations, eligibility-code validation and the preparation and submission of funding headcount information to their Local Authority.

The service will be public facing, internet-accessible to authorised users acting on behalf of Early Years provider organisations. Users will access the service through a public HTTPS endpoint, with authentication and application-level authorisation controlling access to the service and its data.

The underlying Azure App Service origin will not need to be directly accessible from the public internet; connectivity from Azure Front Door Premium to the origin will use Private Link.

The proposed Azure hosting design uses App Service and supporting PaaS services in UK South, with the application origin intended to be privately accessible. App Service VNet Integration provides outbound connectivity from the application into the DfE/MEFEYP VNet, where the application can access private endpoints for services such as Azure SQL, Key Vault and Storage.

The wider application design may require several related public-facing endpoints in addition to the provider web application; potentially a separate parental-declarations application and integration APIs for approved nursery-management or commercial funding systems. These are anticipated logical components; the final endpoint boundaries, hostnames and whether each is a separate deployed origin remain to be confirmed.

The outgoing Technical Architect Robert Gammon (RG) initially favoured Application Gateway, partly due to familiarity with the service. However following discussions RG considered that Front Door could be justified by the wider endpoint pattern, potential third-party API integrations and the managed Private Link integration to App Service. RG also raised public IP and DNS flexibility as points to consider.

Both Front Door Premium and Application Gateway WAF_v2 provide Layer 7 ingress, WAF and host/path-based routing. Application Gateway can connect privately to App Service through an App Service Private Endpoint in the VNet. Front Door Premium provides a different model: it creates a Private Endpoint in Microsoft's Front Door-managed network for supported private origins. The distinction is implementation, placement and operational ownership, not whether private connectivity is possible.

The decision must consider DfE enterprise ingress patterns, security and origin protection, DNS and public-IP requirements, endpoint and third-party integration needs, resilience, performance, cost and operational support.

## Decision

**Preferred option:** Azure Front Door Premium as the public ingress and application delivery service for MEFEYP, subject to architectural review (by Network Architect John Carter) and confirmation of DfE ingress standards, DNS/public-IP requirements, operational ownership and comparative cost.

The proposed decision is to use Front Door Premium to provide public HTTPS ingress, WAF inspection and routing to the configured MEFEYP application origins. Premium Private Link may be used for supported App Service and Function App origins where private origin connectivity is required.

Application Gateway WAF_v2 remains a valid alternative. The decision is based on the overall fit of the ingress and origin model, not on a unique capability in any one area.

## Options Considered Summary

| Option | Architecture | Concise description |
| ---------- | ------------- | --------------------- |
| **Option 1 – Preferred** | Azure Front Door Premium → MEFEYP origins | Use Front Door Premium as the common public HTTPS ingress, WAF and routing service. Use Premium Private Link for supported App Service/Function origins where private origin connectivity is required. |
| **Option 2** | Azure Application Gateway WAF_v2 → MEFEYP origins | Deploy a regional Application Gateway in a dedicated Core VNet subnet. Use multi-site listeners and/or path-based routing to route to backend pools. Use App Service Private Endpoints in the VNet where private origin connectivity is required. |
| **Option 3** | DfE-provided or mandated shared ingress pattern | Adopt an existing DfE shared Front Door, Application Gateway or other approved ingress service if one exists and meets MEFEYP's requirements, governance and operational needs. |

## Consequences

The consequences below are the current architectural assessment. They should be refined following DfE Network/Platform review, confirmation of endpoint requirements and cost assessment.

### Option 1 – Azure Front Door Premium

#### Option 1 Potential benefits

- Provides a managed public HTTPS entry point with WAF inspection at Microsoft's edge before requests are routed to the application origins.
- Premium supports Private Link connectivity to supported App Service and Function App origins. The Front Door private endpoint is provisioned in Microsoft's managed network rather than in the DfE Core VNet.
- Can provide a common ingress and route requests by hostname and/or URL path to the provider web application, a separate declarations application and approved provider integration APIs if these are implemented as separate origins.
- Offers global application delivery and the option of routing between origins/regions if future resilience or hosting requirements justify it; this is not required by the current England-focused user scope.
- May avoid the need to deploy and operate a separate regional Application Gateway if no additional regional gateway capability is required.
- Can provide origin groups, health-based routing and weighted/priority origin selection, subject to the chosen configuration.

#### Option 1 Potential consequences / risks

- Front Door Premium has a distinct pricing model. Cost must be compared with Application Gateway using realistic traffic, request and data-transfer assumptions and any DfE enterprise pricing.
- The Front Door frontend IP is Microsoft-managed; it does not provide a customer-configured static frontend IP in the same way as Application Gateway. This may be a disadvantage if partner systems require a fixed IP for allow-listing.
- Custom-domain onboarding, DNS records, domain validation and certificate arrangements must fit DfE DNS and certificate processes.
- Front Door is not API Management. It does not by itself provide API product publishing, consumer onboarding, subscriptions, quotas, API lifecycle/version governance or the full API policy capability set that may be required for external APIs.
- The application team and DfE platform/network teams must agree ownership of Front Door profiles, endpoints, routes, origin groups, WAF policies, certificates, Private Link approvals, monitoring and incident response.
- The App Service origin must be configured to prevent unintended direct access or bypass of the intended Front Door/WAF path. Private Link should not be treated as a complete origin-protection design without checking alternate access paths and App Service access settings.
- Global edge delivery may offer limited business benefit for an England-only service if no other edge acceleration or resilience requirements are identified.

### Option 2 – Azure Application Gateway WAF_v2

#### Option 2 Potential benefits

- Provides regional Layer 7 ingress, TLS termination, WAF and load balancing within the DfE Core VNet.
- Supports multiple hostnames through multi-site listeners and multiple application backends; supports URL path-based routing through routing rules and path maps.
- Can connect to an App Service privately using an App Service Private Endpoint placed in the VNet, with appropriate DNS and backend configuration.
- Supports configurable public and/or private frontend IP addresses. A static public IP can be useful for partner allow-listing and defined network dependencies.
- May be a natural fit for a single-region UK South application where global delivery, CDN caching and cross-region routing are not required.
- May align with DfE's existing network architecture, operational skills or established gateway patterns, if confirmed.

#### Option 2 Potential consequences / risks

- Requires deployment into a dedicated subnet in the Core VNet and consumes VNet address space.
- The gateway, subnet, frontend IP, listeners, routing rules, backend pools, probes, WAF policy, scaling and monitoring must be configured and operated.
- Private App Service connectivity requires an App Service Private Endpoint in the VNet and correct private DNS/backend configuration; this is a different implementation from Front Door Premium's managed Private Link integration.
- It is a regional service. Additional components or a different architecture would be needed for multi-region global routing and failover.
- If Front Door is later introduced for edge delivery, using both services adds another hop, cost and operational complexity; that combination should only be adopted for a defined requirement.
- The gateway's regional WAF inspection point means requests reach the region before WAF inspection, unlike Front Door's edge inspection.

### Option 3 – DfE-provided or mandated shared ingress pattern

#### Option 3 Potential benefits

- May align with DfE enterprise architecture, security controls, DNS/certificate processes and established operational support.
- Could avoid MEFEYP deploying and operating a separate ingress service if a suitable shared capability already exists.
- May provide a more consistent approach for onboarding, monitoring, incident response and cost management.

#### Option 3 Potential consequences / risks

- The availability, capabilities, service boundaries, onboarding process and ownership of any shared service have not yet been confirmed.
- A shared pattern may constrain custom-domain, routing, WAF or Private Link configuration.
- Dependencies on another platform team and its delivery/change processes may affect project timescales and operational autonomy.
- This option cannot be assessed fully until the Network/Platform team confirms what shared ingress capabilities are available and whether they meet MEFEYP's requirements.

## Advice

This section records advice already raised and identifies the specialist input still required. It should be updated as the ADR is reviewed; it must not imply that an approval has been given where none has been recorded.

### Outgoing Technical Architect

The outgoing TA RG initially favoured Application Gateway, partly because it was familiar and considered straightforward. Following discussion, RG considered that Front Door could be justified by the potential for multiple public-facing MEFEYP endpoints (front end and possibly a separate parental-declarations application), potential APIs for nursery-management/commercial funding systems, and the managed Private Link integration to App Service. RG also raised public IP and DNS flexibility as considerations.

### DfE Network Lead / Network Architecture

Review required. Confirm the preferred DfE ingress pattern; whether a shared Front Door or Application Gateway service exists; compatibility with the Core VNet, DNS and routing design; the Private Link approval/ownership model; and any fixed-IP or allow-listing requirements.

### DfE Platform / Security Architecture

Review required. Confirm WAF policy requirements, origin protection, App Service public network/access settings, certificate and custom-domain arrangements, operational monitoring, support ownership and any security constraints.

### Decision criteria

- Fit with DfE enterprise ingress, network and security standards.
- Ability to provide the required public HTTPS entry point and WAF protection.
- Origin protection and private connectivity to App Service/Function origins.
- Required hostname/path routing and actual number of independently deployed public origins.
- Third-party API consumer requirements, including fixed-IP allow-listing, authentication, throttling and API governance.
- DNS, custom-domain, TLS certificate and public IP requirements.
- Regional resilience, availability, performance and future hosting requirements.
- Ongoing service cost and total implementation/operational cost.
- Infrastructure deployment, permissions, Terraform ownership and operational support.

### Key questions for architectural review

- Are the web app and parental declarations application genuinely separate public origins, or are some logical endpoints within one App Service?
- Will external nursery-management systems call MEFEYP directly, and what API-management capabilities will those integrations require?
- Does DfE require or prefer a fixed public IP for partner allow-listing?
- Is there an existing DfE Front Door or Application Gateway capability that should be reused?
- Who owns the ingress resource and its configuration, DNS, certificates, WAF policy, Private Link approvals and ongoing support?
- What is the comparative cost under realistic usage assumptions?

## References

- Microsoft Learn – Secure your origin with Private Link in Azure Front Door Premium  
  <https://learn.microsoft.com/en-us/azure/frontdoor/private-link>

- Microsoft Learn – Connect Front Door Premium to App Service  
  <https://learn.microsoft.com/en-us/azure/frontdoor/standard-premium/how-to-enable-private-link-web-app>
