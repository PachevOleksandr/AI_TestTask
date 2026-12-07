# Accepted Decisions

These decisions resolve open assessment interpretations. The project owner accepted all six on 2026-12-03. They govern implementation unless superseded by a later decision or clarified assessment source.

## DEC-01: Transactional claim number allocation

**Status:** Accepted | **Date:** 2026-12-03
**Source:** Candidate Specification §5.3, BR-C-04

### Context

Claim numbers must be generated atomically, have no gaps, and never be reused after soft deletion. The assessment allows a sequence object or a counter table, but non-transactional database sequences can leave gaps after rollback.

### Decision

Use a transactional counter row scoped to organisation/year. Increment it and insert the claim in the same database transaction. Serialize competing allocation through an atomic update/row lock. Commit both together; roll both back together. Soft delete never decrements or reuses the counter.

### Consequences

- Committed claim creation and number allocation remain aligned; concurrent creates serialize at the counter.
- A failed transaction consumes no committed number.
- The counter is a write-contention point per organisation/year; this is acceptable for this assessment workload.

## DEC-02: Validation warning acknowledgement

**Status:** Accepted | **Date:** 2026-12-03
**Source:** Candidate Specification §5.4, BR-C-02 and BR-C-06

### Context

Warnings are generally described as non-blocking, but the policy-period warning must be cleared or acknowledged before opening. The no-policy warning separately prohibits reserve creation until a policy is linked.

### Decision

Persist warning acknowledgement with the user and UTC timestamp while retaining the original validation issue. Require acknowledgement of the policy-period warning before `Draft → Open`. A no-policy warning may be acknowledged for opening, but reserve actions remain blocked until a policy is linked.

### Consequences

- The warning history remains visible and auditable.
- Acknowledgement does not imply the underlying condition has been corrected or grant financial authority.
- The API and frontend need an explicit way to record/display acknowledgement.

## DEC-03: Manager override for aggregate reserves

**Status:** Accepted | **Date:** 2026-12-03
**Source:** Candidate Specification §7.2 BR-R-05; Fullstack Assessment Appendix A.3

### Context

The assessment sets a $10,000,000 aggregate reserve limit and mentions a manager override flag, but does not state whether the flag only dismisses a warning or permits a higher total.

### Decision

The manager override permits the claim's approved aggregate reserves to exceed $10,000,000. A manager must set the flag before the transaction that crosses the limit and record a reason. The crossing reserve still follows its per-transaction authority threshold and approval flow.

### Consequences

- Aggregate override cannot be used to approve a transaction beyond the actor's transaction authority.
- Setting or changing the override is auditable.
- The UI should show the limit, projected total, override status, and reason.

## DEC-04: Negative recovery transaction thresholds

**Status:** Accepted | **Date:** 2026-12-03
**Source:** Candidate Specification §§6.2, 7.2 BR-R-01, 9.6

### Context

SubrogationRecoverable can be negative, but authority is based on transaction amount and the assessment does not define lower balance bounds or reversal constraints.

### Decision

Permit negative transactions only for SubrogationRecoverable and apply authority thresholds to the absolute transaction amount. Keep the signed value in history and balance calculations. Do not impose a minimum component or net claim balance without a new business requirement.

### Consequences

- A negative recovery transaction of $100,000.01 requires manager approval.
- Signed transaction values remain transparent in history and GL simulation.
- Net balances may be negative unless a later business rule defines a floor.

## DEC-05: Default role matrix for unspecified transitions

**Status:** Accepted | **Date:** 2026-12-03
**Source:** Candidate Specification §§3, 4.2

### Context

The role section grants supervisors claim status transition management, while some transition rows explicitly mention a handler. The assessment does not give a complete role-to-transition matrix.

### Decision

Honor every role explicitly named for a transition. For transitions without a stated role, allow handler or supervisor; manager inherits supervisor permissions. Reopening remains supervisor/manager-only. Conditions for the transition remain mandatory for every role.

### Consequences

- The role matrix is complete and consistent with stated handler transition actions and supervisor management capabilities.
- Backend authorization and frontend action visibility must use the same matrix.
- If the assessment owner later clarifies a narrower role policy, update this decision and the acceptance cases together.

## DEC-06: Secure local document download fallback

**Status:** Accepted | **Date:** 2026-12-03
**Source:** Candidate Specification §§7.4, 13

### Context

Azure retrieval requires a short-lived SAS URL and direct download, while local fallback is described as returning a local URL. The fallback's authorization mechanism is unspecified.

### Decision

For Azure, return a one-hour SAS URL and let the browser retrieve bytes directly. For local storage, return an application download URL whose handler verifies the caller may access the claim before serving the file. Do not expose the upload root as a public static directory.

### Consequences

- Cloud downloads do not proxy file bytes through the API.
- Local fallback requires an authorized download handler and appropriate content-disposition/type headers.
- Both providers preserve claim-level access control.

## DEC-07: Exclude immutable ledgers from soft-delete updates

**Status:** Accepted | **Accepted:** 2026-12-03
**Source:** Candidate Specification §15.1 and §14; Fullstack Assessment §3.2 and Candidate Specification §6.6

### Conflict

The assessment applies soft-delete columns broadly to tables, while it also requires the ClaimAuditLog to be immutable/append-only and reserve history to retain every transaction. Setting `IsDeleted` is an update and conflicts with a strict immutable ledger.

### Decision

Exclude `ClaimAuditLog` and immutable `ReserveHistory` from soft-delete mutation. Keep them retained and block update/delete operations in application code (and database permissions where practical). Continue soft delete for ordinary business records where allowed.

### Consequences

- The immutable ledgers omit mutable `IsDeleted`/`DeletedAt` columns; this is the accepted exception to the broad table convention.
- Ordinary business/master records retain soft-delete fields and query filters where applicable.
- Ledger retention and any future privacy redaction must be designed separately without mutating audit history.

## Architecture recommendation: transactional Hangfire outbox

**Status:** Recommended, not an assessment requirement | **Raised:** 2026-12-03

Persist a GL job intent in the reserve-approval transaction, then dispatch it to Hangfire. This closes the failure window between committing approval and successfully enqueuing the job. The trade-off is one intent table and dispatcher. Evaluate and record the choice during implementation planning; this recommendation is not yet an owner-approved decision.

## DEC-08: Use Azurite for local blob development

**Status:** Accepted | **Date:** 2026-12-06

### Decision

Local development uses Azurite as the Azure Blob Storage emulator instead of a live Azure storage account. Keep the Azure Blob provider so the same integration can target Azure in deployment. Retain the configurable local filesystem provider as a fallback.

### Consequences

- Local storage development needs an Azurite endpoint/connection setting, but no Azure account credential.
- Deployment still needs Azure storage configuration or an appropriate managed identity.
- Keep all local credentials and endpoint configuration out of tracked files; see `SECRETS-AND-LOCAL-DEV.md`.

## DEC-09: Persist keyed command results transactionally

**Status:** Accepted | **Date:** 2026-12-06
**Source:** API-01; owner clarification during T04.

### Context

The assessment requires writes with a supplied `Idempotency-Key` to be idempotent, but does not define persistence or replay behavior. In-memory tracking would lose protection on restart and cannot atomically prevent duplicate business and audit writes.

### Decision

Persist a generic `IdempotencyRecord` in SQL Server, uniquely scoped by organisation, hashed request target, and key. Store a hash of the content type/body and the serialized MediatR command result. The application pipeline replays the saved result for identical input and returns 409 when the key is reused with a different payload or response contract. The record and command effects commit in the same SQL transaction. Keys are limited to 255 characters and records do not expire currently.

### Consequences

- Retried writes do not repeat claim/reserve/audit effects after completion or process restart.
- Keyed handlers use the scoped `ClaimsDbContext`; the idempotency store owns the transaction unless an outer transaction already exists.
- Request bodies are hashed rather than stored. Saved command results remain in the database, so write responses should contain only fields needed for replay; no cleanup/expiry policy is implemented yet.
- Raw request body and content type are hashed, so syntactically different bodies are treated as different input even when they deserialize to equivalent values.

## DEC-10: Model reserve decisions as immutable transaction events

**Status:** Accepted | **Date:** 2026-12-07
**Source:** RES-03/04/06, DEC-07; owner clarification during T08.

### Context

Reserve submission, approval, rejection, and retraction each change the current state of a reserve transaction. `ReserveHistory` must remain append-only, and the original model had no stable link between status events for one transaction. Reserve balances also need to include approved amounts before their GL posting finishes.

### Decision

Add a stable `ReserveTransactionId` to every immutable `ReserveHistory` event. A transaction's current state is its latest event by component change sequence. Submission and each decision append a new event; no history row is updated or deleted. Derive component balances by summing the amounts of each transaction whose latest event is `Approved`, regardless of GL posting status. GL outcomes remain in `ReservePostingProjection`.

### Consequences

- Reserve status history can represent pending, approved, rejected, and cancelled decisions while preserving every event.
- `ReserveTransactionId` is the reserve identifier used by approval/retraction APIs and the GL idempotency key.
- Reserve component balances remain stable while GL posting is pending or fails; posting status is reported separately.
- Existing reserve rows require a migration that assigns a transaction ID to each existing transaction row.

## DEC-11: Use a transactional outbox for reserve posting enqueue

**Status:** Accepted | **Date:** 2026-12-07
**Source:** JOB-01, RES-03, ARCHITECTURE Hangfire enqueue reliability; implementation choice in T09.

### Context

Reserve approval must create durable GL work, while approval and Hangfire storage cannot be assumed to share one atomic transaction. Direct enqueue after commit can lose work if the process stops between those operations.

### Decision

Insert one `ReservePostingOutbox` item with the approved `ReserveHistory` event and `ReservePostingProjection` in the same SQL transaction. A hosted dispatcher polls the outbox, enqueues `ReservePostingJob` into Hangfire's SQL-backed `reserve-posting` queue, and records the Hangfire job ID. Failed dispatches keep the intent pending and retry with capped exponential backoff. The outbox has a unique `(OrganisationId, IdempotencyKey)` index, where the key is `Reserve:{ReserveId}:Change:{ChangeSequence}`.

Dispatch is at least once: a process crash after Hangfire accepts a job but before the outbox is marked dispatched can enqueue a duplicate on retry. T10's posting handler must use the same idempotency key to deduplicate posting and audit effects. Hangfire Server execution is enabled with the T10 handler so this task can persist queued jobs without running an incomplete GL implementation.

### Consequences

- Committed approval and its durable job intent cannot diverge.
- Hangfire enqueue failures are retried; exception text is not stored in the outbox, only the exception type.
- Duplicate Hangfire job delivery is possible in the narrow enqueue/mark crash window and must remain harmless through T10 idempotency.
- Hangfire's SQL schema is prepared by Hangfire storage on startup; reserve outbox schema is managed by EF migrations.
