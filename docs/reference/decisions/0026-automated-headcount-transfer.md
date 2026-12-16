---
title: "ADR-0026: Automated transfer of headcount data to local authorities"
---

* Status: proposed

## Context and Problem Statement

A provider's *headcount* is the list of children for whom the provider wishes to claim funding in a particular term. Providers submit their headcount to the local authority (LA) that funds them.

For the MVP, a provider will produce a manual export of their headcount and upload it to the portal. The portal then makes that headcount available to the relevant local authority. This is the baseline and is not in question.

We would prefer to also support automated transfer of headcount to local authorities, so that providers do not need to submit files by hand. This ADR considers how that might be achieved. It does not replace the manual route, which remains available as a fallback.

The decision has a hierarchical structure, because the choices in later steps only arise from the choice in the first:

1. **Approach:** should automated transfer use a granular HTTP API, or file transfer?
2. **File transfer mechanism:** if file transfer, what carries the file?
3. **File transfer companion interface:** a file transfer on its own gives no way to tell the LA a file is ready, or to tell us whether it was accepted. How are *discovery* and *receipt/error reporting* handled? A granular API would not need these, because availability and the outcome are part of the HTTP exchange.

## Decision Drivers

* Deliverable within the MVP timeframe, or shortly after, without blocking the MVP.
* Minimal bespoke integration work for local authorities, who have varied systems and capabilities.
* Reuse of mechanisms already used elsewhere in DfE.
* Simplicity of implementation and operation for this team.
* Security: strong authentication, least privilege, short-lived credentials and no secrets in the public repository (see [ADR-0010](0010-security-privacy.md)).
* Auditability of what was sent, to whom and when (see [ADR-0011](0011-audit.md)).
* Automation where possible (see [ADR-0007](0007-automate-where-possible.md)).

## Considered Options

### 1. Approach

* **A. Granular HTTP API.** We send headcount records to an API provided by each LA, or they pull records from an API we provide.
* **B. File transfer.** We make headcount files (as produced for the manual route) available for the LA to collect automatically.

### 2. File transfer mechanism (if B)

* **B1. Galaxkey.** Automated transfer through the Galaxkey secure file sharing product.
* **B2. SFTP.** Files transferred over SFTP, either to an LA-hosted endpoint or collected from one we host.
* **B3. Azure Blob Storage with Shared Access Signatures (SAS).** We place each file in blob storage and give the LA a time-limited, read-only SAS URL from which to download it.

### 3. File transfer companion interface (if B)

Discovery, so the LA knows a file is available and where to get it:

* **Pull:** the LA's system makes a `GET` request to our API to list available files and obtain a download location.
* **Push:** our service makes a `POST` request to an endpoint (webhook) hosted by the LA, notifying it that a file is available.

Receipt and error reporting, so that we learn whether the LA accepted the file:

* **Callback to our API:** the LA `POST`s a receipt, or error details, to an endpoint on our API, referencing the file.
* **Polling the LA:** we `GET` the outcome from an endpoint hosted by the LA.
* **Report file:** the LA returns an outcome file through a return file channel.

## Pros and Cons of the Options

### 1. Approach

#### A. Granular HTTP API

* Good: immediate validation and feedback in the HTTP response; no separate discovery or receipt mechanism.
* Good: aligns with [ADR-0012](0012-capabilities-through-api.md).
* Bad: requires agreeing a schema with each LA. This needs extensive discussion and is unlikely to be possible in the timeframe.
* Bad: each LA must build and maintain a record-level integration.

#### B. File transfer

* Good: reuses the file format of the manual export, so no record-level schema needs agreeing with each LA.
* Good: the LA-facing route can be the same whether a provider's file arrived by manual upload or otherwise.
* Bad: feedback is asynchronous, and a companion interface is needed (see 3).

### 2. File transfer mechanism

#### B1. Galaxkey

* Good: already known to some local authorities.
* Bad: does not appear to support automated upload. A query has been raised with Galaxkey and the answer is pending.
* Bad: introduces a third-party dependency and cost.

#### B2. SFTP

* Good: widely understood, and LAs can use existing tooling.
* Good: used elsewhere in DfE.
* Bad: someone must host and operate an SFTP service. Azure Blob Storage SFTP is possible, but has an ongoing hosting cost and requires managing local users and keys per LA.
* Bad: long-lived credentials and keys are a heavier operational and security burden than short-lived tokens.

#### B3. Azure Blob Storage with SAS

* Good: natively supported by Azure, and used elsewhere in DfE.
* Good: easy to implement; no additional servers to run.
* Good: credentials are short-lived and scoped to a single blob, so there are no long-lived shared secrets. A user delegation SAS can be backed by Microsoft Entra ID rather than a storage account key.
* Good: access and download events can feed our audit trail.
* Bad: the LA must be able to make an HTTPS `GET` to a SAS URL. This is simple, but not as familiar as SFTP for some.
* Bad: the LA must be told the SAS URL, so a discovery step is required.

### 3. File transfer companion interface

#### Discovery: pull (`GET`)

* Good: simpler for us to implement. We expose an authenticated endpoint and hold no state about each LA's endpoint.
* Good: the LA does not need to host a publicly reachable endpoint.
* Good: the LA controls when it collects.
* Bad: the LA must poll, so there is a delay between a file being ready and being collected.

#### Discovery: push (`POST` to an LA webhook)

* Good: the LA is told immediately when a file is available.
* Bad: requires every LA to host and secure an endpoint, and for us to store, validate and retry against each one.
* Bad: more failure modes (unreachable endpoints, retries, authenticating our calls) and an additional server-side request forgery (SSRF) risk, since we make requests to LA-supplied URLs.

#### Receipt: LA `POST`s to our API

* Good: we host one endpoint that all LAs use, which we control; no per-LA endpoint to store or call.
* Good: consistent with pull-based discovery, since the LA only needs an HTTP client.
* Bad: LAs must build the callback. LAs that cannot do so give us no automated feedback.

#### Receipt: we poll an LA endpoint

* Good: we control when and how often we ask.
* Bad: needs an LA-hosted endpoint, with the same costs as push discovery.

#### Receipt: report file

* Good: reuses a file channel.
* Bad: awkward to parse and correlate, and needs a return transfer path in the opposite direction.

## Decision Outcome

Proposed:

1. **Approach:** use **file transfer (B)**. A granular HTTP API is deferred until a schema can be agreed with local authorities, and may supersede this decision later.
2. **Mechanism:** use **Azure Blob Storage with SAS (B3)**. It is the simplest to implement, is natively supported, is already used elsewhere in DfE and avoids long-lived credentials. SFTP (B2) is the fallback if an LA cannot use HTTPS downloads and the team accepts the operational overhead. Galaxkey (B1) is not pursued unless the pending query shows it supports automated upload.
3. **Companion interface:**
   * **Discovery:** use **pull**. The LA's system calls an authenticated `GET` endpoint on our API to list the files available to it and obtain short-lived, read-only SAS download URLs. Push is not provided initially, and can be added later if there is a demonstrated need.
   * **Receipt and error reporting:** each file has an identifier. The LA `POST`s a receipt, or error details, to an authenticated endpoint on our API, referencing that identifier. We record the outcome and surface it to the provider. The format of error details will need to be agreed, and should be designed so that providers can act on them.

The manual export, upload and LA download remains available for the MVP and afterwards.

### Consequences

* **Positive:** an automated route can be delivered without agreeing a record-level schema with each LA. The file format used by the manual export is reused.
* **Positive:** no new server infrastructure to operate, and only short-lived, narrowly scoped credentials.
* **Positive:** LAs need only an HTTP client, not a hosted endpoint.
* **Negative:** LAs must implement a multi-step process (list files, download, report outcome) rather than a simple file drop.
* **Negative:** feedback is asynchronous, so providers learn about problems after the LA has processed the file rather than immediately. LAs that never post receipts leave us without confirmation of receipt.
* **Negative:** we must authenticate LA callers to the discovery and receipt endpoints, and ensure each LA can only see files and report outcomes for its own providers (see [ADR-0014](0014-tenant-isolation.md)).

### Open questions

* How will LA systems authenticate to the discovery and receipt endpoints (for example client credentials)?
* What is the file format and size limit, and is it identical to the manual export?
* Does Galaxkey's response change the assessment? Is there a DfE-wide preference or an existing shared pattern for SAS-based transfers to align with?
* Do LAs in practice prefer SFTP, or need push notifications?
* How long do files, which contain personal data about children, remain downloadable, and what is the retention period (see [ADR-0010](0010-security-privacy.md))?
* How do we treat a file that has not been acknowledged within an agreed time?
