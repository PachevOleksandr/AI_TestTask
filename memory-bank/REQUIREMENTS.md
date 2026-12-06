# Claims Management System Requirements Traceability

## Source and status

This catalog translates the assessment documents into stable project IDs. **Explicit** means stated by the assessment; **Derived** means a proposed acceptance scenario based on explicit requirements. Section references are to the DOCX section numbering; page numbers are omitted because the source files do not provide reliable extracted page mapping.

- **Primary functional source:** `docs/requirements/Claims_Module_Candidate_Specification.docx`, v1.0, May 2026.
- **Cross-cutting technical and delivery source:** `docs/requirements/DICEUS_Fullstack_Technical_Assessment.docx`, v1.0, May 2026.
- **Accepted clarifications:** `memory-bank/DECISIONS.md`.
- **Canonical business rules:** `memory-bank/BUSINESS-RULES.md`.
- **Derived acceptance scenarios:** `memory-bank/ACCEPTANCE-CRITERIA.md`.

## Functional requirements

- **FR-01 — Explicit (§1.3, §2):** Implement FNOL intake, claim lifecycle transitions, reserve management and authority approval, simulated GL posting, document management, append-only audit logging, simulated policy lookup, SLA monitoring, claims dashboard, FNOL form, and claim detail screen.
- **FR-02 — Explicit (§1.3, §5.5):** Use a seeded policy dataset; no existing policy system integration is required.
- **FR-03 — Explicit (§2):** Coverage evaluation, claim payments, subrogation/recovery workflow, litigation management, fraud scoring, bulk operations, communications, and reinsurance are out of scope.
- **FR-04 — Explicit (§5.2, §10.1):** Create the claim, loss event, parties, risk objects, and optional initial reserve transactionally in one FNOL submission; return the generated claim number.
- **FR-05 — Explicit (§5.3, BR-C-04):** Generate unique organisation-scoped claim numbers as `CLM-{YYYY}-{7-digit-zero-padded-sequence}`. Allocate atomically; soft-deleted claims retain their number.
- **FR-06 — Explicit (§5.5–5.6):** Seed at least the five specified simulated policies and ten active cause-of-loss codes.
- **FR-07 — Explicit (§9):** Support claims, loss events, parties, risk objects, reserve components and history, documents, audit events, cause-of-loss codes, and simulated policy data.
- **FR-08 — Explicit (Fullstack Assessment §§3.8, 4, 8):** Submission requires a source repository, deployed frontend/backend URLs, test credentials, setup README, migrations/seed data, CI/CD definition, architecture documentation, and AI workflow report/history.

## User roles and permissions

Sources: Candidate Specification §3, §10.2, §11.4; BR-R-02–03 and BR-ST-04.

- **ROLE-01 — Explicit:** Claims Handler (`handler`) can create claims, manage parties, upload documents, view claim data, and open reserves within handler authority (≤ $10,000).
- **ROLE-02 — Explicit:** Claims Supervisor (`supervisor`) has handler capabilities, can approve/reject reserves up to $100,000, and can manage claim status transitions. Supervisor is required to reopen a closed claim.
- **ROLE-03 — Explicit:** Claims Manager (`manager`) has supervisor capabilities, can approve/reject reserves up to $10,000,000, and can set an override flag when aggregate reserves exceed the limit.
- **ROLE-04 — Explicit:** Backend reserve approval endpoints enforce role and amount authority. Frontend approval/rejection actions are role-gated to eligible supervisor/manager users, subject to pending status and submitter conditions.
- **ROLE-05 — Explicit:** A user cannot approve their own reserve. Reject with HTTP 422 and `Self-approval is not permitted.`
- **ROLE-06 — Explicit (Fullstack Assessment §11.4):** Mock authentication may provide handler, supervisor, and manager users; add a Bearer token through an HTTP interceptor and show the signed-in user and role. A role switcher is for testing.

## Claim state machine

Sources: Candidate Specification §§4.1–4.3; BR-ST-01–04. Role gaps are resolved by DEC-05.

- **SM-01 — Explicit states:** `Draft`, `Open`, `UnderInvestigation`, `PendingPayment`, `Closed`, `Reopened`, `Withdrawn`.
- **SM-02 — Explicit transitions and conditions:**
  - `Draft → Open`: no unresolved Critical issues; at least one claimant.
  - `Open → UnderInvestigation`: handler or supervisor.
  - `Open → PendingPayment`: at least one Approved reserve component.
  - `Open → Closed`: closure conditions pass.
  - `Open → Withdrawn`: withdrawal reason code supplied.
  - `UnderInvestigation → Open`: handler manually reverts.
  - `UnderInvestigation → PendingPayment`: approved reserve and liability determined.
  - `UnderInvestigation → Closed`: closure conditions pass.
  - `UnderInvestigation → Withdrawn`: withdrawal reason supplied.
  - `PendingPayment → Closed`: closure conditions pass.
  - `Closed → Reopened`: supervisor/manager and reopen reason code supplied.
  - `Reopened → Open`: immediate on reopen.
- **SM-03 — Explicit:** Any unlisted transition returns HTTP 422 and identifies valid next statuses.
- **SM-04 — Explicit closure checks:** No reserve remains `PendingApproval`; no unresolved Critical validation issue remains; at least one claimant exists.
- **SM-05 — Explicit closure warning:** If a component has a positive current amount, require a justification note and explicit confirmation to close with open reserves.
- **SM-06 — Explicit:** Failed closure checks return HTTP 422 with blocking conditions.

## FNOL validation rules

Sources: Candidate Specification §§5.1–5.6, 7.1, 8; BR-C-01–07 and BR-P-01–02.

- **FNOL-01 — Explicit, Critical:** Loss date is valid, required, and not in the future.
- **FNOL-02 — Explicit, Warning:** A linked policy whose effective period excludes the loss date produces `Loss date is outside the policy effective period.` It must be cleared or acknowledged before opening.
- **FNOL-03 — Explicit, Critical:** Cause-of-loss code exists and is active.
- **FNOL-04 — Explicit, Critical:** Loss description is required and at least 20 characters.
- **FNOL-05 — Explicit, Warning:** No linked policy produces a policy-unknown warning; reserve creation remains blocked until a policy is linked.
- **FNOL-06 — Explicit, Critical for opening:** At least one Claimant is required before transition to `Open`. Multiple claimants and multiple parties of the same role are permitted.
- **FNOL-07 — Explicit:** Supported party roles: Claimant, Insured, ThirdParty, Witness, Attorney. Supported party types: Person, Company.
- **FNOL-08 — Explicit:** Supported risk object asset types: Vehicle, Property, Person, Equipment, Other. Risk objects are optional; absence produces a Warning.
- **FNOL-09 — Explicit:** Estimated loss amount is optional; loss location is free text.
- **FNOL-10 — Explicit:** Validation issues are Critical (block opening) or Warning (generally non-blocking); apply FNOL-02’s acknowledgment condition.

## Reserve authority and financial rules

Sources: Candidate Specification §§6.1–6.6, 7.2, 8; BR-R-01–06; clarifications in DEC-03 and DEC-04.

- **RES-01 — Explicit:** Components are Indemnity, Expense, ALAE, and SubrogationRecoverable. Only SubrogationRecoverable transactions may be negative.
- **RES-02 — Explicit:** Authority applies to the individual transaction, not running total: ≤ $10,000 auto-approved; > $10,000 to $100,000 requires supervisor or manager; > $100,000 requires manager.
- **RES-03 — Explicit:** Pending approval does not enqueue a GL job. Approval changes status to Approved and enqueues it; rejection records a reason and retains the transaction.
- **RES-04 — Explicit:** Pending approval transactions cannot be modified. The submitter may retract to Cancelled, then submit a new transaction.
- **RES-05 — Explicit:** Approved reserve total across components may not exceed $10,000,000 unless a manager sets a claim override flag; exceeding the limit produces a Warning. The override permits the claim to exceed the aggregate limit but does not bypass transaction-level authority.
- **RES-06 — Explicit:** Reserve transactions are append-only history; compute current balance from approved/posted transactions. Record amount/delta, previous/new balance, reason, submitter, timestamp, approval/rejection data, and posting status.
- **RES-07 — Explicit:** Reserve creation is blocked until a policy is linked to the claim.
- **RES-08 — Clarification (DEC-04):** Apply authority thresholds to the absolute transaction amount for a negative SubrogationRecoverable transaction. No minimum component or net claim balance is added because the assessment defines none.
- **RES-09 — Clarification (DEC-03):** A manager override must be set before the transaction that would exceed the aggregate limit, with a reason and audit record.

## API behavior

Source: Candidate Specification §§10.1–10.4.

- **API-01 — Explicit:** REST JSON API with Bearer JWT authentication. Writes are idempotent when an `Idempotency-Key` header is supplied.
- **API-02 — Explicit:** `POST /api/claims` creates FNOL and child records in one transaction; returns HTTP 201 and claim number.
- **API-03 — Explicit:** `GET /api/claims` supports pagination and filters for status, date range, handler, cause, and policy, plus partial claim-number/client-name search; returns summary rows.
- **API-04 — Explicit:** `GET /api/claims/{id}` returns detail, parties, risk objects, reserve summary, documents, and recent audit events.
- **API-05 — Explicit:** `PUT /api/claims/{id}/status` validates transitions and returns 422 with blockers when invalid.
- **API-06 — Explicit:** Audit endpoint is paginated and reverse chronological.
- **API-07 — Explicit:** Party endpoints add and soft-remove parties; removing the final claimant returns 422.
- **API-08 — Explicit:** Document upload is multipart; document listing returns short-lived download URLs.
- **API-09 — Explicit:** Reserve endpoints create/adjust, list summary/history, approve, reject, and retract; enforce authority and self-approval rules.
- **API-10 — Explicit:** Reference endpoints list active cause codes, statuses with valid transitions, and searchable simulated policies (including policy coverage lookup).
- **API-11 — Explicit:** Validation errors use HTTP 422 with structured `type`, `title`, `status`, and field-keyed `errors`.
- **API-12 — Clarification (DEC-06):** Azure downloads use direct SAS URLs. Local fallback downloads use an application URL that authorizes claim access before serving the file.

## Frontend behavior

Source: Candidate Specification §§11.1–11.4.

- **UI-01 — Explicit:** Claims dashboard is paginated/filterable; shows required claim summary columns, count, page-size selector, empty state, clickable rows, and “Log New Claim”. Filters include status, date range, assigned handler, and cause of loss.
- **UI-02 — Explicit:** FNOL is a three-step reactive form (policy/loss; parties/risk objects; optional reserve/review). Each step validates before advancing.
- **UI-03 — Explicit:** Provide policy typeahead, policy-period indicator, Unknown Policy option, cause-code dropdown, 20-character description indicator, optional estimated loss, inline errors, and claimant/risk-object prompts.
- **UI-04 — Explicit:** Reserve threshold indicator updates as amount is entered. Show review summary before submission; warnings trigger confirmation. On success, navigate to detail and show claim number.
- **UI-05 — Explicit:** Claim detail has Overview, Parties, Reserves, Documents, and Audit Log tabs; status transition choices reflect valid next statuses and use a confirmation dialog.
- **UI-06 — Explicit:** Reserve view shows balances, pending amounts, history, status, submitter/approver, and GL status. Show approve/reject only to eligible roles; retract only to the submitter; failed posting has a retry action.
- **UI-07 — Explicit:** Document upload shows progress; download opens SAS URL in a new tab. Audit view is reverse chronological, paginated, and immutable.
- **UI-08 — Explicit:** Use typed Angular services for API calls, lazy-loaded feature routes, and mock auth for handler/supervisor/manager. A Bearer interceptor adds tokens; UI shows user and role context.
- **UI-09 — Explicit:** Angular Material theme, snackbar API error handling, loading states, disabled buttons during pending calls, reactive form validation patterns, and responsive usability at 1280px or greater.

## Background jobs

Sources: Candidate Specification §§6.5, 12.1–12.2; BR-R-06.

- **JOB-01 — Explicit:** Enqueue `PostGLReserveChangeJob` on reserve approval with reserve history ID, claim ID, and idempotency key `Reserve:{ReserveId}:Change:{ChangeSequence}`.
- **JOB-02 — Explicit:** Check idempotency before writes. On success, record `GL_POSTING_SIMULATED` with simulated DR/CR journal and amount, mark PostingStatus Posted, and record Hangfire job ID.
- **JOB-03 — Explicit:** Hangfire retries failures; after retries are exhausted, mark Failed and log `GL_POSTING_FAILED`.
- **JOB-04 — Explicit:** `SlaMonitoringJob` runs every 15 minutes. Find Draft/Open claims not updated in 48 hours and log `SLA_BREACH_DETECTED`; do not change claim status.
- **JOB-05 — Explicit:** Avoid duplicate SLA events; log another breach only when 24 or more hours have elapsed since the previous breach for that claim.

## Document management

Sources: Candidate Specification §§7.4, 9.7, 13; clarification in DEC-06.

- **DOC-01 — Explicit:** Store binaries in Azure Blob Storage, container `claim-documents`, using `{organisationId}/{claimId}/{sanitisedFilename}`; sanitize path traversal characters.
- **DOC-02 — Explicit:** Use `IStorageService` with Azure and configurable local filesystem providers. Fallback path is `/uploads/{organisationId}/{claimId}/`.
- **DOC-03 — Explicit:** Azure retrieval generates a one-hour SAS URL; do not proxy Azure file bytes through the API. Local fallback returns a local download URL.
- **DOC-04 — Explicit:** Implement a reasonable 50 MB limit; reject MIME types outside PDF, JPEG, PNG, DOCX, XLSX, TXT, and CSV.
- **DOC-05 — Explicit:** Persist document metadata and create `DOCUMENT_UPLOADED` audit event with related document ID.
- **DOC-06 — Clarification (DEC-06):** Local download URL must authorize the caller against the claim before serving the file; do not expose the upload folder as a public static directory.

## Audit requirements

Sources: Candidate Specification §§7.6, 9.8, 14.

- **AUD-01 — Explicit:** Audit log is append-only; application must not update or delete entries.
- **AUD-02 — Explicit:** All writes go through a dedicated `IAuditLogService`, not direct DbContext writes from handlers.
- **AUD-03 — Explicit:** Log claim creation, status changes, party add/remove, reserve create/auto-approve/approve/reject/retract, GL success/failure, document upload, close/reopen, SLA breach, and recorded validation issue.
- **AUD-04 — Explicit:** Status changes include old/new values; reserve rejection includes reason; GL success includes journal; document upload includes related entity ID.
- **AUD-05 — Explicit:** Audit timestamps are UTC `DATETIMEOFFSET(7)`; propagate request CorrelationId to audit events in the same request.

## Cross-cutting architecture, data, and delivery requirements

Sources: Fullstack Technical Assessment §§2.3–2.4, 3.2, 3.8, 4, 8; Candidate Specification §15.

- **X-01 — Explicit:** .NET 9/C# 13, ASP.NET Core Web API, MediatR 12+, EF Core 9, FluentValidation, AutoMapper, Hangfire, SQL Server 2022/Azure SQL, Azure Blob Storage, Angular 18+, Angular Material or equivalent, and reactive forms.
- **X-02 — Explicit:** Clean Architecture project boundaries: Domain, Application, Infrastructure, Persistence, and API. Commands/queries use MediatR; writes are commands and reads are queries; use domain events for significant transitions and Unit of Work for persistence coordination.
- **X-03 — Explicit:** Use EF Core migrations; no runtime raw SQL schema creation. Seed reference/policy data through `HasData` or migration-time inserts. A fresh database must be reproducible with migrations.
- **X-04 — Explicit with accepted exception (DEC-07):** Database conventions: GUID keys with sequential defaults; monetary fields `DECIMAL(19,4)`; timestamps `DATETIMEOFFSET(7)` in UTC; soft delete; audit columns; tenant/organisation identifier on business tables; rowversion concurrency on aggregate roots; global soft-delete filters; EF Fluent configurations. `ClaimAuditLog` and immutable `ReserveHistory` omit soft-delete fields to preserve append-only behavior.
- **X-05 — Explicit:** Azure deployment must include a public backend and frontend, database, and Blob Storage; a basic CI/CD pipeline must build backend, run migrations, build frontend, and deploy. Manually triggered pipelines are acceptable.
- **X-06 — Explicit:** README documents prerequisites, local setup, configuration keys/examples, migrations/seeding, Azure deployment, and application walkthrough.
- **X-07 — Explicit:** Architecture documentation describes solution structure, data model, CQRS flow, domain events, Hangfire jobs/idempotency, Azure architecture, and design tradeoffs.
- **X-08 — Explicit:** AI workflow report documents tools, workflow, at least three representative prompts, AI-generated versus manually refined work, at least two corrections to AI output, and a conversation-history link/export.
- **X-09 — Explicit:** Provide at least handler and supervisor test credentials and keep the deployed app accessible for live review.

## Known source ambiguities

Accepted interpretations for items 1–6 are recorded in `memory-bank/DECISIONS.md` and `BUSINESS-RULES.md`.

1. Claim number “no gaps” alongside atomic generation (§5.3): a transactional counter is selected; number allocation and claim insertion commit together.
2. Warnings are generally non-blocking (§5.4), but policy-period warning must be cleared or acknowledged (BR-C-02): acknowledgment metadata is selected.
3. Aggregate reserve override (BR-R-05): manager override permits exceeding the $10m aggregate limit, while per-transaction authority remains.
4. Negative recovery transaction rules (§6.2, BR-R-01): thresholds use absolute transaction amount; no undocumented balance floor is added.
5. Incomplete role matrix (§4.2 and §3): specified roles govern where stated; remaining transitions allow handler/supervisor, with manager inheriting supervisor permissions.
6. Azure SAS versus local download (§7.4 and §13): Azure uses SAS; local fallback uses an authenticated application download URL.
7. Broad soft-delete convention versus immutable audit/reserve history (§15.1, §14, §6.6): resolved by DEC-07; the ledgers have no soft-delete fields and application updates/deletes are rejected.
