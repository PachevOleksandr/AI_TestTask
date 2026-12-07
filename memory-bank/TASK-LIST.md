# Claims Management System Implementation Tasks

## Purpose and status convention

This is the ordered implementation backlog derived from `docs/requirements/`, `REQUIREMENTS.md`, `BUSINESS-RULES.md`, `ARCHITECTURE.md`, `DECISIONS.md`, `API-DESIGN.md`, `DATABASE-DESIGN.md`, and `ACCEPTANCE-CRITERIA.md`. Every task below starts with status **TODO**; change a task's status only as work is completed and verified. Acceptance scenarios are verification targets, not evidence that tests already exist or passed.

Backend solution files now live in `backend/`; run .NET commands from that directory.

The .NET 9 five-project solution, initial EF model/migration, reference/policy seed data, DI foundation, validation pipeline, exception handling, logging, and health endpoints are recorded as implemented in `CURRENT-STATUS.md`. The tasks below cover remaining implementation and verification. Confirm the foundation remains buildable as part of the final delivery task.

## Ordered task list

### T01 — Complete persistence model and migration setup

**Status:** DONE — 2026-12-06
**Scope:** Compare the implemented EF model and migration against the logical schema and DEC-07. Add only missing entities, mappings, indexes, constraints, concurrency columns, soft-delete filters, and seeds needed by planned workflows. Keep `ClaimAuditLog` and immutable `ReserveHistory` append-only. Include posting outcome/projection storage required before GL jobs. Add durable job-intent schema only if T09 selects an outbox.

**Acceptance:** Required claim, validation acknowledgement, reserve, document, audit, posting outcome/projection, and counter data can be persisted with documented precision, UTC types, organisation scope, relationships, and concurrency rules; a fresh database is reproducible from migrations and seed data. Outbox intent data is included only if selected in T09.
**Traceability:** X-03–04, FR-06–07, RES-06, AUD-01, DEC-01/02/07; AT-06, AT-12, AT-14, AT-17.
**Dependencies:** Existing backend foundation.

**Completion note:** Added the separate reserve posting projection, tenant filtering for claim-number counters, dashboard query indexes for handler/loss date, and an EF migration. Outbox intent storage remains conditional on T09's decision.

### T02 — Add backend test foundation and domain rule coverage

**Status:** DONE — 2026-12-06
**Scope:** Create appropriate test projects and establish focused unit/integration test conventions for domain invariants, validators, handlers, and persistence behavior.

**Acceptance:** Tests cover lifecycle transition matrix, FNOL critical/warning behavior, reserve thresholds/sign rules, claimant/closure rules, self-approval, aggregate limit/override, and immutable ledgers; test setup can run without production credentials or real personal data.
**Traceability:** SM-01–06, FNOL-01–10, RES-01–09, ROLE-05, X-01–04; AT-02, AT-04–10, AT-14.
**Dependencies:** T01.

**Completion note:** Added a .NET 9 xUnit test project and reusable domain policies for transitions, FNOL validation, opening/closure, claimant removal, reserve authority/approval, and aggregate override. Append-only SaveChanges behavior is covered with EF InMemory. Workflow-handler/API and SQL integration coverage remains with later vertical slices.

### T03 — Implement identity context, mock Bearer authentication, and authorization

**Status:** DONE — 2026-12-06
**Scope:** Implement assessment-appropriate mock Bearer users for handler, supervisor, and manager, current-user/organisation abstractions, policies, and server-side role/organisation checks.

**Acceptance:** Authenticated requests resolve trusted actor, role, and organisation context; unauthenticated/unauthorized requests map to 401/403; claim/document access is organisation-scoped; request bodies cannot choose actor identity.
**Traceability:** API-01, ROLE-01–06, X-09; AT-11, AT-15–17.
**Dependencies:** T02.

**Completion note:** Added signed 15-minute JWT Bearer validation, trusted user/organisation contexts from validated claims, handler/supervisor/manager authorization policies, and a default authenticated-endpoint policy. Mock token issuance and authorization probes exist only in Development. Health probes remain anonymous. See `TEST-RESULTS.md` for automated verification.

### T04 — Complete API error, validation, correlation, and idempotency contracts

**Status:** DONE — 2026-12-06
**Scope:** Implement consistent 422 Problem Details with field-keyed errors and workflow blockers/valid transitions, CorrelationId propagation, and supplied `Idempotency-Key` handling for writes.

**Acceptance:** API responses follow API-DESIGN; trace/correlation identifiers reach logs and audit events; repeated idempotent writes do not duplicate state or audit effects; internal exception details are not exposed.
**Traceability:** API-01, API-11, AUD-05, X-02; AT-11, AT-14.
**Dependencies:** T03.

**Completion note:** Added consistent 400/422/409/500 Problem Details, field-key normalization, trace/correlation identifiers, and a SQL-backed idempotency record/pipeline with replay and payload-conflict behavior. DEC-09 records the persistence and replay contract. See `TEST-RESULTS.md` for automated and migration verification.

### T05 — Implement FNOL creation and policy/reference lookup vertical slice

**Status:** DONE — 2026-12-07
**Scope:** Implement `POST /api/claims`, transactional claim-number allocation, policy/cause lookup, FNOL validation issue recording, parties/risk objects, optional initial reserve handling, audit events, and the read-only reference/search endpoints.

**Acceptance:** One submission atomically creates claim and supplied children with the generated claim number; sequence is organisation/year scoped, transactional, unique, and never reused after soft deletion; required warnings/issues and policy lookup rules are returned and retained; optional reserve is subject to policy-link rules.
**Completion note:** Added transactional FNOL creation with organisation/year claim-number allocation, parties/risk objects, persisted Critical/Warning issues, audit events, optional reserve validation/persistence, and policy/cause reference endpoints. Unknown cause codes are retained on Draft claims; the LossEvent cause-code FK was removed by migration `AllowUnknownFnolCauseCode`. Approved initial reserves persist a pending posting projection for later GL dispatch work in T09–T10. Build and 57 backend tests passed; the migration was applied to the configured local SQL Server.
**Traceability:** FR-02, FR-04–07, FNOL-01–10, API-02/API-10, AUD-03, DEC-01/02; AT-01–03, AT-06, AT-11, AT-14.
**Dependencies:** T01–T04.

### T06 — Implement claim list/detail and validation acknowledgement queries/actions

**Status:** DONE — 2026-12-07
**Scope:** Implement paginated/filtered/searchable claim list, claim detail projection, paginated reverse-chronological audit query, and warning acknowledgement command that records actor and UTC time.

**Acceptance:** List filters/search and summary fields match the assessment; detail includes parties, risk objects, reserve summary, documents, and recent audit; acknowledgement retains original issue and enforces DEC-02 before opening.
**Traceability:** API-03/04/06, FNOL-02/05/10, DEC-02; AT-03, AT-11, AT-14.
**Dependencies:** T05.

**Completion note:** Added filtered/paginated claim summaries, claim detail projections, paginated reverse-chronological audit reads, and idempotent warning acknowledgement that retains the issue and records trusted actor/UTC time plus an audit event. List pages default to 20 items (max 100); detail includes the 10 latest audit events. Build and 64 backend tests passed.

### T07 — Implement claim parties and lifecycle transitions

**Status:** DONE — 2026-12-07
**Scope:** Implement party add/soft-remove and status transition command with role matrix, valid-next-state response, transition conditions, closure checks, confirmation/justification, and audit.

**Acceptance:** All listed transitions enforce conditions and roles; unlisted transitions return 422 with valid next statuses; final claimant cannot be removed; closure blocks pending approvals, unresolved critical issues, and missing claimant; open positive reserve requires explicit confirmation and note; reopen requires supervisor/manager and reason.
**Traceability:** SM-01–06, FNOL-06–07, API-05/07, ROLE-02, DEC-05, AUD-03/04; AT-04/05, AT-11, AT-14.
**Dependencies:** T05–T06.

**Completion note:** Added tenant-scoped party add/soft-remove endpoints with role/type validation, final-claimant protection, trusted actor attribution, and audit records. Added role-filtered status transition listing and lifecycle commands with opening/closure/approved-reserve/liability/reason checks, immediate `Closed → Reopened → Open`, and transactional audit. Workflow 422 responses include valid next statuses and blockers. Build and 93 backend tests passed; no migration was required.

### T08 — Implement reserve submission, authority, override, and decisions

**Status:** DONE
**Scope:** Implement reserve create/list/history, transaction-level authority and approval states, pending retraction, rejection reason, manager aggregate override, balance calculations, concurrency protection, and audit events.

**Acceptance:** Authority is based on individual transaction amount (absolute amount for negative recovery); only SubrogationRecoverable may be negative; policy link is required; pending entries cannot be edited; submitter cannot self-approve; approved aggregate cannot cross $10m without pre-set manager override/reason; histories remain append-only and balances derive from approved/posted transactions.
**Traceability:** RES-01–09, ROLE-01–05, API-09, DEC-03/04/07, AUD-03/04; AT-07–10, AT-11, AT-14.
**Dependencies:** T01–T04, T05.

**Completion note:** Implemented tenant-scoped reserve create/list/history and approve/reject/retract commands, transaction-level authority, policy-link gate, manager aggregate override, audit events, concurrency checks, and aggregate balance projections. Reserve decisions append immutable events keyed by `ReserveTransactionId` (DEC-10); approved balances count before GL posting. Migration backfills existing history row IDs. Local SQL Server migration applied; full backend suite passed, 110 tests.

### T09 — Decide and implement reliable reserve approval to Hangfire enqueue

**Status:** DONE
**Scope:** Choose direct enqueue or the recommended transactional outbox, record the choice in `DECISIONS.md`, then implement approval enqueue with reserve ID, claim ID, and required idempotency key.

**Acceptance:** Approval cannot silently lose its required GL work; retries/re-dispatch are safe and deduplicated; approved reserve history remains immutable; any outbox choice and tradeoff are documented.
**Traceability:** RES-03, JOB-01, ARCHITECTURE Hangfire enqueue reliability, DECISIONS recommendation; AT-07, AT-12.
**Dependencies:** T01, T08.

**Completion note:** Accepted DEC-11 and added the transactional `ReservePostingOutbox` for manually approved reserves and auto-approved initial reserves. A hosted dispatcher retries enqueue failures with capped exponential backoff and records Hangfire job IDs; jobs carry stable reserve ID, approved history-event ID, claim ID, and `Reserve:{ReserveId}:Change:{ChangeSequence}`. Hangfire Server execution remains for T10 so queued jobs cannot run before the posting handler exists.

### T10 — Implement GL posting outcomes and SLA monitoring jobs

**Status:** DONE
**Scope:** Implement idempotent simulated journal posting with append-only outcome/projection records, retry/final-failure handling and audit; schedule SLA scan every 15 minutes with rolling 24-hour event deduplication.

**Acceptance:** GL replay has one posting/audit effect; success records simulated journal and Hangfire job ID; exhausted retries record Failed and one failure event; SLA job detects Draft/Open claims stale for 48 hours without changing status and suppresses repeat events within 24 hours.
**Traceability:** JOB-01–05, RES-03/06, AUD-03/04; AT-12, AT-14.
**Dependencies:** T01, T04, T09.

**Completion note:** Added a Hangfire worker for `default` and `reserve-posting` queues, idempotent simulated GL posting and final-failure audit handling, and a recurring 15-minute SLA scan. Posting projection rowversion and the per-claim SLA breach state serialize duplicate effects; SLA state and audit event commit together. The unspecified retry count uses Hangfire's standard 10 automatic retries. Local SQL migration and API startup smoke check passed.

### T11 — Implement document storage and authorized download vertical slice

**Status:** DONE
**Scope:** Implement `IStorageService`, Azure Blob, Azurite-backed local development (start with the command in `SECRETS-AND-LOCAL-DEV.md`), and local filesystem providers, upload validation, metadata/audit persistence, compensation on SQL failure, Azure SAS generation, and authorized local download endpoint.

**Acceptance:** Allow only listed MIME types and files up to 50 MB; sanitize filename/storage path; persist metadata and upload audit; local development stores/retrieves through Azurite; Azure download returns one-hour SAS without proxying bytes; local filesystem fallback download checks organisation/claim access and upload root is not public.
**Traceability:** DOC-01–06, API-08/12, DEC-06, AUD-03/04; AT-13–14.
**Dependencies:** T01, T03–04, T05.

**Completion note:** Added multipart upload with MIME/extension and 50 MB validation, tenant-scoped metadata/audit persistence with storage compensation, Azure Blob storage with a private container and one-hour read SAS (shared-key SAS for Azurite, user-delegation SAS for managed identity), and a root-confined local filesystem provider. Claim document listing returns direct SAS URLs for Azure and authenticated API download URLs for local storage. Azurite runtime integration remains to be verified in T15.

### T12 — Implement Angular application foundation and shared API/auth experience

**Status:** DONE
**Scope:** Create Angular 18+ application, Angular Material theme, lazy routes, typed API services, mock auth role/user context, Bearer interceptor, error/snackbar handling, and shared loading/disabled states.

**Acceptance:** Frontend builds and routes lazily; API calls use typed services and auth interceptor; signed-in user/role is visible; API errors and pending states are consistently presented; responsive baseline supports 1280px+.
**Completion note:** Added an Angular 22 standalone shell with a lazy workspace route, Angular Material button/snackbar theme, typed API client, Development mock-role session flow, tab-scoped Bearer token storage/interceptor, API error snackbar, shared pending indicator, and reactive role control. Vitest verifies role-token/session behavior and API-only token attachment. Node 22.22.3 is required by Angular 22; the project pins it in `.nvmrc`.
**Traceability:** UI-08/09, ROLE-06, X-01; AT-15–17.
**Dependencies:** T03–06 API contracts.

### T13 — Implement claims dashboard and FNOL UI

  **Status:** DONE
**Scope:** Build dashboard with filters/paging/empty state and the three-step reactive FNOL flow including policy/cause search, parties/risk objects, optional reserve preview, acknowledgement/confirmation, and success navigation.

**Acceptance:** Dashboard matches required columns and interactions; each FNOL step validates before continuing; threshold preview updates with amount; warnings prompt acknowledgement/confirmation; successful submit displays claim number and opens detail.
**Traceability:** UI-01–04, FNOL-01–10; AT-01–03, AT-15.
**Dependencies:** T05–06, T12.

**Completion note:** Added a paginated, filterable claims dashboard and a responsive three-step FNOL flow with policy search/Unknown Policy handling, loss validation, party and risk entry, reserve authority preview, warning acknowledgement, and create-then-navigate confirmation. Claim detail route displays the submitted claim number and fetches its summary.

### T14 — Implement claim detail, lifecycle, reserves, documents, and audit UI

**Status:** DONE
**Scope:** Build claim detail tabs and connect status actions, party management, reserve balances/history/role-gated actions, document upload/download, and paginated audit display.

**Acceptance:** Tabs show required data; valid statuses/actions reflect server permissions; reserve actions are role/submitter gated in UI while enforced by API; GL retry is available for failed posting; document flows support Azure/local links; audit is reverse chronological and read-only.
**Traceability:** UI-05–07, API-04–09; AT-15–16.
**Dependencies:** T07–12.

**Completion note:** Implemented the five claim tabs, lifecycle transition confirmation, party updates, reserve balances/decisions/history, multipart document upload and authorized downloads, and paginated audit. Added an authorized retry operation that requeues the failed posting through its existing outbox entry with the original idempotency key and retry audit event.

### T15 — Complete assessment acceptance coverage and resolve defects

**Status:** DONE
**Scope:** Build and execute focused unit/integration/API/frontend verification for all acceptance scenarios; fix defects and record exact commands, environment, outcomes, and limitations in `TEST-RESULTS.md`.

**Acceptance:** AT-01–16 have automated or clearly documented manual evidence appropriate to each behavior; concurrency, authorization, idempotency, append-only guarantees, local download authorization, and error shapes are exercised; no test result is claimed without observed output.
**Traceability:** AT-01–16, X-01–04.
**Dependencies:** T02–T14.

**Completion note:** Recorded backend/frontend automated results and isolated SQL Server + Azurite/local filesystem API smoke evidence in `TEST-RESULTS.md`. Fixed local document downloads to use the authenticated blob endpoint; documented remaining live verification gaps there.

### T16 — Complete setup, architecture, AI workflow, CI/CD, and deployment

**Status:** TODO  
**Scope:** Finish README setup/configuration/migration/deployment walkthrough; ensure architecture documentation matches implementation; prepare assessment AI workflow report/history; configure pipeline to build backend, apply migrations, build frontend, and deploy; provision review URLs and test credentials without committing secrets.

**Acceptance:** Fresh setup is reproducible; docs describe the delivered design and tradeoffs; required AI workflow evidence is available; pipeline covers required build/migration/deployment steps; public frontend/backend, database, blob storage, and handler/supervisor review credentials are available; deployment smoke check is recorded.
**Traceability:** FR-08, X-05–09; AT-17.
**Dependencies:** T01–T15.

## Checkpoints

- **After T01–T04:** Persistence and shared security/error contracts are ready for vertical slices; focused backend tests establish core invariants.
- **After T05–T08:** FNOL, claim lifecycle, and financial reserve flows are end-to-end available through the API.
- **After T09–T11:** GL, SLA, and secure document workflows are operational and idempotent.
- **After T12–T14:** Assessment UI is connected to backend workflows.
- **After T15–T16:** Acceptance evidence, documentation, CI/CD, and deployment requirements are complete.

## Assumptions and open planning items

- Task statuses reflect current implementation progress; reconcile them against `CURRENT-STATUS.md` when starting new work.
- Hangfire outbox is not mandated. T09 requires an explicit documented choice before implementation.
- AutoMapper license configuration must be supplied through user secrets/environment; no credential belongs in this backlog or source control.
- Exact live deployment environment, URL ownership, and credentials are delivery inputs; deployment task includes provisioning but does not embed secrets in repository files.
