# Target Architecture

## Status and scope

This is the solution-architect's target design, based on the assessment and accepted clarifications. The repository currently has no backend solution, Angular project, or application source to review; this design is not evidence that any architecture has been implemented. The soft-delete policy for immutable history is a pending owner decision before schema implementation (see the open question at the end).

## Required stack

- .NET 9 / C# 13; ASP.NET Core Web API.
- Clean Architecture, CQRS with MediatR, EF Core 9, SQL Server 2022/Azure SQL, FluentValidation, AutoMapper, Hangfire.
- Angular 18+, Angular Material or equivalent, reactive forms.
- Azure Blob Storage with local filesystem fallback.

## Solution/project boundaries

Use the assessment's five backend projects. References point inward; API may reference outer projects only in its composition root for dependency registration.

```text
ClaimsModule.Domain
        ↑
ClaimsModule.Application
     ↑           ↑
ClaimsModule.Persistence   ClaimsModule.Infrastructure
     ↑           ↑
        ClaimsModule.API

Angular frontend calls the API through typed feature services.
```

- **ClaimsModule.Domain:** claim and reserve domain model, value objects, enums, invariants, domain events. No EF Core, ASP.NET, Hangfire, or storage SDK dependency.
- **ClaimsModule.Application:** MediatR commands/queries and handlers, validators, DTOs, use-case interfaces, current-user/organisation abstractions, `IAuditLogService`, `IStorageService`, mapping profiles, and transaction orchestration contracts.
- **ClaimsModule.Persistence:** EF Core DbContext/configuration, migrations, query projections, transaction implementation, transactional claim-number counter, and only repositories that express aggregate persistence needs. DbContext is the unit of work; avoid generic repository wrappers that add no behavior.
- **ClaimsModule.Infrastructure:** Azure Blob and local storage implementations, Hangfire setup/job implementations, and other external adapters.
- **ClaimsModule.API:** controllers, authentication setup, middleware, error mapping, and composition root. Controllers translate HTTP requests to commands/queries; business rules stay outside controllers.
- **Angular:** lazy-loaded Claims List, FNOL, and Claim Detail features. Services own API calls; components handle display and user interaction, not authoritative business rules.

## Domain entities and aggregate boundaries

- **Claim aggregate root:** claim number, policy reference, loss event, status, handler assignment, validation issues and acknowledgement metadata, parties, and risk objects. Owns lifecycle transitions and claimant/closure invariants. Load only the graph needed for the command; do not include unbounded history collections.
- **LossEvent:** claim's loss date, description, cause code, location, and optional estimate. Owned by Claim for FNOL atomicity.
- **ClaimParty / ClaimRiskObject:** owned claim records with supported role/type values and soft removal where applicable.
- **Reserve component/balance:** claim and component type with a concurrency token/current approved balance projection. The projection is not the financial source of truth.
- **ReserveHistory transaction:** immutable reserve submission/approval/rejection/retraction and posting history, with amount/delta, prior/new balance, actor, reason, timestamps, approval reference, idempotency key, and posting status. Reserve balances are derived from history; the history must not be overwritten to represent a change.
- **ClaimDocument metadata:** claim association, storage key, file metadata, uploader, and timestamp. Binary bytes live behind `IStorageService`.
- **ClaimAuditLog:** separate append-only record, not an editable Claim child collection. Never load all audit records with Claim.
- **Policy, CauseOfLossCode, and transition/status references:** seeded/read-only data. Policy is simulated; do not create a full Policy bounded context.

Concurrent aggregate reserve checks span multiple reserve components. Serialize approval/creation decisions using the Claim rowversion or a transaction-level lock and recompute the aggregate within the same transaction. A projection can accelerate reads but must be reconciled to immutable reserve history.

## CQRS use cases

Each state-changing operation is a MediatR command; reads are queries. Keep handlers focused on one use case.

**Commands:** `CreateClaimCommand`, `TransitionClaimStatusCommand`, `AcknowledgeValidationWarningCommand`, `AddClaimPartyCommand`, `RemoveClaimPartyCommand`, `CreateReserveCommand`, `ApproveReserveCommand`, `RejectReserveCommand`, `RetractReserveCommand`, `SetReserveOverrideCommand`, `UploadClaimDocumentCommand`.

**Queries:** `ListClaimsQuery`, `GetClaimDetailQuery`, `GetClaimAuditQuery`, `GetReserveHistoryQuery`, `ListClaimDocumentsQuery`, `SearchPoliciesQuery`, `GetPolicyCoverageQuery`, `ListCauseOfLossCodesQuery`, `GetValidStatusTransitionsQuery`.

Validation that persists issue/acknowledgement state is a command. A read-only validation preview may be a query. Reads use projections and `AsNoTracking`; aggregate loading is reserved for use cases enforcing invariants.

## Transaction boundaries and concurrency

- **FNOL:** one SQL transaction contains transactional counter increment, claim, loss event, parties, risk objects, optional reserve history, persisted validation issues, and audit event(s). Counter increment and claim insert commit or roll back together. The counter serializes claim creation per organisation/year; this is the accepted trade-off for committed sequential numbers without gaps.
- **Status change:** evaluate allowed transition and preconditions, update status, and write associated audit record in one transaction.
- **Reserve submission/decision:** write immutable history, update any current-balance projection, enforce aggregate limit/override and rowversion, write audit, and record durable GL enqueue intent in one transaction when approved.
- **Warning acknowledgement / reserve override:** state change and audit record commit together.
- **GL job:** posting outcome/projection and success/failure audit record commit together in its own transaction.
- Use SQL transactions plus optimistic concurrency (`rowversion`) on Claim and reserve balance projection. A stale write returns 409 Conflict; the caller refreshes and retries after re-evaluating business rules.
- Blob storage and SQL do not share a transaction. Upload the binary, then persist metadata/audit. If SQL persistence fails, attempt compensating blob deletion; retain cleanup/reconciliation information if compensation also fails.

### Hangfire enqueue reliability

The assessment requires an immediate Hangfire job after approval but does not require an outbox. Recommended design: persist a GL job intent in the same SQL transaction as approval, then have a dispatcher enqueue the Hangfire job and mark the intent dispatched. This avoids committed approval with a lost enqueue if Hangfire is unavailable. It adds a small outbox/dispatcher path; direct enqueue after commit is simpler but leaves a reliability gap. Keep this choice explicit during implementation planning.

## EF Core mapping and persistence

- Use `IEntityTypeConfiguration<T>` Fluent mappings, migrations, `DECIMAL(19,4)`, UTC `DATETIMEOFFSET(7)`, sequential GUID defaults, audit columns, organisation/tenant key, and rowversion on aggregate roots.
- Add unique constraint/index for `(OrganisationId, ClaimNumber)` and appropriate lookup/filter indexes (status/loss date/assignee/cause/policy; claim ID plus created time for histories).
- Configure foreign keys and delete behaviors deliberately; use soft removal for business records where allowed, not cascade physical deletion of history.
- Apply tenant/organisation and soft-delete filters to ordinary business records. Query handlers use explicit projections and no tracking.
- Claim number counter is keyed by organisation and year, incremented in the same transaction as claim persistence.
- Seed policies, causes, statuses, and reference values through `HasData` or migrations; no schema creation SQL at application startup.
- **Pending owner decision:** the assessment applies soft-delete columns broadly, yet audit and reserve history must be immutable and append-only. Recommended interpretation is to exempt these immutable ledgers from soft deletion; any privacy/retention need should use a separate controlled retention policy that does not mutate audit history. Do not finalize schema until this conflict is confirmed.

## Validation pipeline

- Register a MediatR `IPipelineBehavior` that runs FluentValidation validators for command/request shape and basic constraints before handlers.
- Keep business invariants in Domain/Application logic: transition rules, reserve authority, self-approval, policy link, aggregate override, closure checks, and concurrency re-evaluation.
- FNOL validation returns Critical and Warning issues. Persist issues whose lifecycle/acknowledgement must be tracked. Critical issues block opening; policy-period warning requires acknowledgement; no-policy acknowledgement does not enable reserves.
- Angular may mirror simple field feedback but API/domain logic is authoritative; do not duplicate reserve authority or transition behavior only in the UI.

## Authorization model

- Use the assessment-permitted mock Bearer authentication for the assessment. Claims carry authenticated user ID, role, and organisation context.
- Resolve caller through an `ICurrentUser`/`ICurrentOrganisation` abstraction; never trust submitter/approver IDs from request bodies.
- Enforce role policies at API boundaries and recheck financial/workflow authorization in the Application/domain use case.
- Reserve approval checks role threshold, pending state, and self-approval prohibition. Status transitions use the accepted role matrix in `BUSINESS-RULES.md`.
- Scope claim and document reads/writes by organisation and claim access. UI role gating is for usability only and never replaces server-side checks.

## Error response format

Use one API exception handler and ASP.NET Core Problem Details responses. Preserve the assessment's 422 shape (`type`, `title`, `status`, field-keyed `errors`) and add stable application `code` plus `traceId` where useful. Workflow failures include structured blockers/valid next statuses. Map authentication to 401, authorization to 403, missing resources to 404, validation/workflow-rule failures to 422, and stale concurrency to 409. Do not expose stack traces, SQL details, storage credentials, or internal exception text.

## Audit design

- Application writes audit only through `IAuditLogService`; enforce append-only access in code and, where practical, database permissions.
- Business state and corresponding audit event commit in the same SQL transaction. Domain events may trigger audit creation before transaction commit.
- Include event type, actor, UTC timestamp, request CorrelationId, old/new values and related entity details where required by `REQUIREMENTS.md`.
- Hangfire outcomes write audit in the job's posting transaction. Idempotency must cover the audit write as well as status/projection updates.
- Never update or delete audit entries. The unresolved soft-delete conflict is documented under EF Core mapping.

## Background job idempotency

- GL key is `Reserve:{ReserveId}:Change:{ChangeSequence}`. Enforce uniqueness in persistence. In one database transaction, check prior success, persist posting result, update projection/status, and write one `GL_POSTING_SIMULATED` event. Replays after commit are no-ops.
- Failure handling is also idempotent: exhausted retries produce one failed state and one `GL_POSTING_FAILED` event.
- SLA scans run every 15 minutes for Draft/Open claims stale by 48 hours. Serialize duplicate detection by locking/claiming the claim's deduplication window and checking the last event timestamp. Deduplication is rolling 24 hours, not calendar-day bucketing.

## Document storage abstraction

Define `IStorageService` in Application; implement `AzureBlobStorageService` and `LocalFileSystemStorageService` in Infrastructure.

- Validate allowlisted MIME type, size (50 MB max), and sanitized filename before storing.
- Azure uses container `claim-documents`, organisation/claim path, and one-hour SAS download; bytes are fetched directly from Blob Storage.
- Local storage uses the configured upload root and returns an application download URL. The handler authorizes organisation/claim access before serving; never expose the upload root as static content.
- Persist metadata and `DOCUMENT_UPLOADED` audit event after successful binary write. On SQL failure, compensate by removing the blob or record cleanup work.

## Risks and open decisions

1. **Soft delete vs immutable history (owner confirmation required before schema implementation):** broad soft-delete convention conflicts with append-only audit/reserve ledgers. Architect recommends no soft-delete mutation for these ledger tables.
2. **Outbox (recommendation, assessment does not require it):** improves reserve approval/job enqueue reliability but adds an intent table and dispatcher.
3. **Reserve aggregate concurrency:** per-transaction authority alone does not prevent concurrent approvals from crossing the aggregate limit; serialize/recompute within the transaction.
4. **Claim-number contention:** strict no-gap numbering serializes claim allocation per organisation/year.

## Related documents

- `REQUIREMENTS.md`: traceable assessment requirements.
- `BUSINESS-RULES.md`: business invariants and accepted interpretations.
- `DECISIONS.md`: six owner-approved resolutions; new choices above are recommendations or pending, not accepted decisions.
- `DATABASE-DESIGN.md`: logical entities, keys, indexes, mappings, and open schema conflict.
- `API-DESIGN.md`: endpoint/use-case mapping and HTTP error contract.
- `ACCEPTANCE-CRITERIA.md`: derived verification scenarios.
