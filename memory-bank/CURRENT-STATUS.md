# Current Status

## As of 2026-12-07

### Completed work

- Extracted assessment requirements into traceable IDs covering functional scope, roles/permissions, lifecycle, FNOL validation, reserve authority, API, frontend, background jobs, documents, audit, architecture/data conventions, and delivery requirements.
- Recorded derived acceptance scenarios linked to requirement IDs.
- Recorded the eight owner-approved interpretations in `DECISIONS.md` and reflected relevant rules in `BUSINESS-RULES.md`.
- Had the Solution Architect review the requested architecture areas and documented the target design in `ARCHITECTURE.md`, with supporting logical schema and HTTP contract in `DATABASE-DESIGN.md` and `API-DESIGN.md`.
- Added the .NET 9 backend solution foundation: five projects, DI, SQL Server/EF Core configuration, MediatR validation pipeline, API exception handling, JSON console logging, health checks, initial migration, and seeded policy/reference data.
- Added the .NET 9 xUnit test project and domain rule policies for lifecycle transitions, FNOL validation, opening/closure, claimant removal, reserve authority/approval, and aggregate overrides. Append-only persistence guards have database-independent tests.

### Implementation status

Backend foundation and T01–T15 work are implemented. Claim creation, policy/reference lookup, claim list/detail, audit queries, validation warning acknowledgement, party management, lifecycle transitions, reserve submission/decisions, durable reserve posting, simulated GL outcomes, SLA monitoring, document handling, and the Angular application foundation/auth experience are available. T13 dashboard and FNOL are complete; T14 claim detail workflows and T15 acceptance verification are complete. Remaining live checks are documented in `TEST-RESULTS.md`. The local database is configured through the gitignored `backend/local.settings.json`; all current EF migrations have been applied. See `TEST-RESULTS.md` for observed build/package/migration checks.

The backend now lives under `backend/`. T01 persistence work is complete: current reserve posting state is stored in a separate `ReservePostingProjection`, claim-number counter queries are organisation-filtered, claim handler/loss-date query indexes are mapped, and EF migrations have been applied to the configured local database. T02 domain rule coverage, T03 mock JWT authentication/authorization, T04 error/correlation/idempotency contracts, T05 FNOL/reference endpoints, T06 claim reads/warning acknowledgement, and T07 party/lifecycle endpoints are complete. T05 removed the cause-code FK so invalid codes can be retained as Critical issues on Draft claims.

### Accepted implementation choices

- Owner accepted DEC-07: append-only `ClaimAuditLog` and immutable `ReserveHistory` are excluded from soft-delete updates; the initial EF model follows this.
- DEC-11 adopts a transactional reserve posting outbox. Dispatch is at least once; GL posting and audit effects deduplicate by `Reserve:{ReserveId}:Change:{ChangeSequence}`.
- T10 uses Hangfire's standard 10 automatic retries because no different attempt count is specified in the assessment.
- AutoMapper 15.1.4 uses the local license key in gitignored settings; no key is committed.
- GL posting must update `ReservePostingProjection`; Hangfire must not update immutable ReserveHistory posting fields.

### Current source-of-truth files

- Assessment source: `docs/requirements/`.
- Requirement catalog: `memory-bank/REQUIREMENTS.md`.
- Business rules: `memory-bank/BUSINESS-RULES.md`.
- Accepted decisions: `memory-bank/DECISIONS.md`.
- Acceptance scenarios: `memory-bank/ACCEPTANCE-CRITERIA.md`.
- Verification evidence: `memory-bank/TEST-RESULTS.md`.

### Next implementation work

Continue with T16 setup, architecture, AI workflow, CI/CD, and deployment work. T15 verified Azurite and local fallback downloads; see `TEST-RESULTS.md` for remaining checks.
