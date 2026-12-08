# Test Results

## 2026-12-03 — Requirements documentation update

- **Scope:** Documentation-only update to requirements, business rules, accepted decisions, acceptance scenarios, and status/task notes.
- **Tests/builds:** Not run. No application behavior or code was changed.
- **Result:** No test pass/fail claim.
- **Verification performed:** Reviewed the generated Markdown files and repository diff for scope and traceability.

## 2026-12-03 — Target architecture documentation

- **Scope:** Architect-reviewed target design and supporting logical database/API design docs.
- **Tests/builds:** Not run. No application source or behavior was changed.
- **Verification performed:** Reviewed the documentation diff and checked Markdown whitespace with `git diff --check`.
- **Issue disposition:** The soft-delete/immutable-history conflict was open during the architecture design and was later resolved by owner approval of DEC-07 before schema work.

## 2026-12-03 — .NET 9 backend foundation

- **SDK:** .NET SDK 9.0.200 selected through repository `global.json`.
- **Build:** `dotnet build ClaimsModule.sln --no-restore` — succeeded, 0 warnings, 0 errors.
- **Migration generation:** `dotnet tool run dotnet-ef migrations script --idempotent --project src/ClaimsModule.Persistence --startup-project src/ClaimsModule.Persistence --output migration-check.sql` — succeeded after final model update; generated a 35,154-byte idempotent SQL script, then removed the temporary script. It includes the organisation-scoped cause-code alternate key and LossEvent FK.
- **Dependency audit:** `dotnet list ClaimsModule.sln package --vulnerable --include-transitive` — no vulnerable packages reported across the five projects.
- **Tests:** Not run, per task instructions.
- **Database application:** Not run; no SQL Server connection was configured, so the migration remains unapplied.
- **Migration integrity note:** `ReserveHistory` is immutable. A future GL job must record posting outcomes append-only or via a separate projection; this scaffold does not yet include that job outcome model.
- **Environment note:** A first build attempt before adding `global.json` selected SDK 10.0.404 and failed because the .NET 9 targeting pack was unavailable to that SDK invocation. Pinning the supported SDK 9 line resolved it; all successful verification above used 9.0.200.

For future implementation work, record each command, environment, observed result, and known limitation here. The scenarios in `ACCEPTANCE-CRITERIA.md` are derived criteria, not evidence that corresponding tests exist or have passed.

## Backend folder relocation

The backend solution and its build/tool configuration now live under `backend/`. Commands in the earlier entries document the commands that were actually run before relocation. Run current backend commands from `backend/` (see `backend/README.md`) so the nested `global.json` and local tool manifest are used.

- **Build:** From `backend/`, `dotnet build ClaimsModule.sln --no-restore` — succeeded, 0 warnings, 0 errors, using the .NET 9 SDK selected by `backend/global.json`.
- **Tests:** Not run; the relocation changed project paths and documentation only.

## 2026-12-06 — T01 persistence model and migration

- **Build:** From `backend/`, `dotnet build ClaimsModule.sln --no-restore` — succeeded, 0 warnings, 0 errors.
- **Migration:** `dotnet tool run dotnet-ef migrations add AddReservePostingProjectionAndClaimQueryIndexes --project src/ClaimsModule.Persistence --startup-project src/ClaimsModule.Persistence --output-dir Migrations` — succeeded.
- **Migration script:** `dotnet tool run dotnet-ef migrations script --idempotent --project src/ClaimsModule.Persistence --startup-project src/ClaimsModule.Persistence --output migration-check.sql` — succeeded; generated 37,820 bytes. Checked for the posting projection table and handler/loss-date indexes, then removed the temporary script.
- **Model/migration consistency:** `dotnet tool run dotnet-ef migrations has-pending-model-changes --project src/ClaimsModule.Persistence --startup-project src/ClaimsModule.Persistence` — succeeded; no model changes remain outside the migration snapshot.
- **At T01 completion:** No test project existed (creation is T02); the new migration had not yet been applied. Local database setup and migration application are recorded in the following entry.

## 2026-12-06 — Local SQL configuration and database setup

- **Local configuration:** Created gitignored `backend/local.settings.json` using the existing local `SERVER`, `Database`, and AutoMapper license inputs. The SQL connection uses Windows integrated authentication because no SQL username/password keys were provided. Secret values were not printed or added to tracked files.
- **Build:** From `backend/`, `dotnet restore ClaimsModule.sln` and `dotnet build ClaimsModule.sln --no-restore` — succeeded; build had 0 warnings and 0 errors.
- **Connectivity:** `dotnet tool run dotnet-ef migrations list --project src/ClaimsModule.Persistence --startup-project src/ClaimsModule.Persistence` connected successfully and showed both migrations pending before update.
- **Migration application:** `dotnet tool run dotnet-ef database update --project src/ClaimsModule.Persistence --startup-project src/ClaimsModule.Persistence` — succeeded; applied `InitialCreate` and `AddReservePostingProjectionAndClaimQueryIndexes`.
- **Post-update check:** `dotnet tool run dotnet-ef migrations list --project src/ClaimsModule.Persistence --startup-project src/ClaimsModule.Persistence` listed both migrations with no pending marker. API `/health/ready` returned HTTP 200 `Healthy` using the same settings file.
- **Seed verification:** `sqlcmd` using the same server/database and integrated authentication reported 5 Policies, 10 CauseOfLossCodes, 12 ClaimStatusTransitions, 1 ClaimNumberCounter, and 0 ReservePostingProjections.
- **Tests:** Not run; no test project exists yet (planned in T02).
- **Note:** PowerShell `Invoke-WebRequest` threw a local null-reference exception while probing the endpoint; the same endpoint was verified successfully with `curl.exe`.

## 2026-12-06 — T02 backend test foundation and domain rule coverage

- **Test project:** Added `backend/tests/ClaimsModule.Tests` targeting .NET 9, using xUnit v3 3.2.2, VSTest adapter 3.1.5, Microsoft.NET.Test.Sdk 18.12.0, and EF Core InMemory 9.0.2.
- **Coverage:** 28 tests cover seeded transition edges/roles, FNOL critical and warning rules, claim opening/closure and claimant-removal conditions, reserve thresholds and negative recoveries, approval authority/self-approval, aggregate limit override, SQL decimal amount boundaries, and append-only audit/reserve SaveChanges protection.
- **Tests:** From `backend/`, `dotnet test ClaimsModule.sln --no-restore` — passed, 28 passed, 0 failed, 0 skipped.
- **Build:** From `backend/`, `dotnet build ClaimsModule.sln --no-restore` — succeeded, 0 warnings, 0 errors.
- **Limit:** Persistence tests use EF Core InMemory and verify application-level SaveChanges guards. They do not verify SQL Server constraints or API handler behavior; those remain for later tasks.

## 2026-12-06 — T03 mock Bearer authentication and authorization

- **Restore:** From `backend/`, `dotnet restore ClaimsModule.sln` — succeeded after adding JwtBearer and ASP.NET Core TestHost package references.
- **Tests:** From `backend/`, `dotnet test ClaimsModule.sln --no-restore` — passed, 34 passed, 0 failed, 0 skipped.
- **Coverage:** TestServer exercises default authentication enforcement (401), valid signed JWT identity resolution including user and organisation claims, handler role denials (403), supervisor/manager policy access, and rejection of a tampered token (401).
- **Build:** From `backend/`, `dotnet build ClaimsModule.sln --no-restore` — succeeded, 0 warnings, 0 errors.
- **Limit:** HTTP tests exercise the shared authentication registration and policies in TestServer. They do not connect to SQL Server or exercise business endpoints, which are not implemented yet. Development-only token/probe endpoints are documented in `backend/README.md` for manual API testing.

## 2026-12-06 — T04 API errors, correlation, and idempotency

- **Restore:** From `backend/`, `dotnet restore ClaimsModule.sln` — succeeded after adding EF Core SQLite for transaction-focused tests.
- **Tests:** From `backend/`, `dotnet test ClaimsModule.sln --no-restore` — passed, 51 passed, 0 failed, 0 skipped.
- **Coverage:** TestServer verifies 400 malformed/empty JSON and invalid Idempotency-Key responses, 422 field-keyed errors, opaque 500 errors, supplied/generated correlation identifiers, request fingerprint middleware and preserved request bodies. SQLite tests verify correlation propagation to audit rows, organisation-scoped keys, repeated command-result replay without repeating claim/audit writes, 409 payload conflicts, and rollback of business and idempotency data on handler failure.
- **Build:** From `backend/`, `dotnet build ClaimsModule.sln --no-restore` — succeeded, 0 warnings, 0 errors.
- **Migration:** Added and applied `AddIdempotencyRecords` to the configured local SQL Server database. `migrations has-pending-model-changes` reported none; migration list showed all three migrations applied. The idempotency table has a unique organisation/scope/key index.
- **Runtime smoke:** Started the Development API using `dotnet run --no-build --project src/ClaimsModule.API --launch-profile http --urls http://127.0.0.1:5299`. Mock token issuance and `/api/testing/identity` returned the handler identity/organisation; an unauthenticated identity request returned HTTP 401. The temporary token was not recorded.
- **Limit:** Idempotency database transaction behavior is covered with SQLite; SQL Server migration application was observed locally, but SQL Server concurrent duplicate-request behavior is not yet exercised. There are not yet production write endpoints; later MediatR write handlers must use the scoped context and the transaction contract in `ARCHITECTURE.md`.

## 2026-12-07 — T05 FNOL creation and reference lookup

- **Focused tests:** From `backend/`, `dotnet test tests/ClaimsModule.Tests/ClaimsModule.Tests.csproj --filter "FullyQualifiedName~CreateClaimHandlerTests|FullyQualifiedName~FnolPersistenceModelTests|FullyQualifiedName~ReferenceDataReaderTests|FullyQualifiedName~FnolValidationPolicyTests"` — passed, 10 tests.
- **Build:** From `backend/`, `dotnet build ClaimsModule.sln --no-restore` — succeeded, 0 warnings, 0 errors.
- **Full tests:** From `backend/`, `dotnet test ClaimsModule.sln --no-build` — passed, 57 passed, 0 failed, 0 skipped.
- **Migration:** `dotnet ef migrations add AllowUnknownFnolCauseCode --project src/ClaimsModule.Persistence --startup-project src/ClaimsModule.API` — succeeded. `dotnet ef database update --project src/ClaimsModule.Persistence --startup-project src/ClaimsModule.API` — succeeded and applied the migration to the configured local SQL Server.
- **Coverage:** Handler tests verify invalid cause retention as a Critical issue on a Draft, initial reserve policy-link enforcement and auto-approval, claimant validation, tenant-scoped reference reads, and policy coverage lookup. A persistence-model test verifies that unknown cause codes no longer violate an EF relationship.
- **Model consistency:** `dotnet ef migrations has-pending-model-changes --project src/ClaimsModule.Persistence --startup-project src/ClaimsModule.API` — no pending model changes. `git diff --check` reported no whitespace errors.
- **Limit:** SQL Server claim-number allocation and rollback/no-gap behavior were not exercised through concurrent API integration tests; that remains acceptance coverage for T15. Auto-approved initial reserves save a Pending posting projection; T09–T10 must dispatch and process it.

## 2026-12-07 — T06 claim reads and validation warning acknowledgement

- **Focused tests:** From `backend/`, `dotnet test tests/ClaimsModule.Tests/ClaimsModule.Tests.csproj --filter "FullyQualifiedName~ClaimReadStoreTests|FullyQualifiedName~AcknowledgeValidationWarningHandlerTests"` — passed, 7 tests.
- **Build:** From `backend/`, `dotnet build ClaimsModule.sln --no-restore` — succeeded, 0 warnings, 0 errors.
- **Full tests:** From `backend/`, `dotnet test ClaimsModule.sln --no-build` — passed, 64 passed, 0 failed, 0 skipped.
- **Model consistency:** `dotnet ef migrations has-pending-model-changes --project src/ClaimsModule.Persistence --startup-project src/ClaimsModule.API` — no pending model changes; T06 required no schema migration.
- **Coverage:** Tests exercise list filtering/pagination and summary projection, detail collections and reserve balances, reverse-chronological tenant-scoped audit paging, warning acknowledgement actor/time persistence and audit creation, duplicate acknowledgement idempotence, and rejection of Critical issue acknowledgement.
- **Limit:** Lifecycle persistence and API behavior are exercised with EF InMemory and TestServer contracts; SQL Server transaction/concurrency behavior for party removal and status changes remains for T15 acceptance verification.

## 2026-12-07 — T07 claim parties and lifecycle transitions

- **Focused tests:** From `backend/`, `dotnet test tests/ClaimsModule.Tests/ClaimsModule.Tests.csproj --no-restore --filter FullyQualifiedName~ClaimLifecycle` — passed, 22 tests. `dotnet test tests/ClaimsModule.Tests/ClaimsModule.Tests.csproj --no-restore --filter FullyQualifiedName~ClaimParty` — passed, 6 tests. `dotnet test tests/ClaimsModule.Tests/ClaimsModule.Tests.csproj --no-restore --filter FullyQualifiedName~Workflow_validation_exposes` — passed, 1 test.
- **Build:** From `backend/`, `dotnet build ClaimsModule.sln --no-restore` — succeeded, 0 warnings, 0 errors.
- **Full tests:** From `backend/`, `dotnet test ClaimsModule.sln --no-restore` — passed, 93 passed, 0 failed, 0 skipped.
- **Coverage:** Tests exercise every seeded transition, Draft opening gates, closure blockers and open-reserve confirmation, approved-reserve/liability requirements, reason-code requirements, role-filtered valid statuses, immediate reopen to Open, 422 valid-status/blocker extensions, tenant-scoped party writes, final-claimant protection, soft removal, and transactional audit effects.
- **Persistence:** No schema changes were required. Lifecycle/party workflows use SQL transactions and existing tenant filters; SQL Server transaction/concurrency behavior remains for T15 integration verification.
- **Whitespace:** `git diff --check` reported no whitespace errors.

## 2026-12-07 — T08 reserve submission and decisions

- **Full tests:** From `backend/`, `dotnet test ClaimsModule.sln` — passed, 110 passed, 0 failed, 0 skipped.
- **Model consistency:** `dotnet ef migrations has-pending-model-changes --project src/ClaimsModule.Persistence --startup-project src/ClaimsModule.API` — no pending model changes.
- **Migration:** `dotnet ef database update --project src/ClaimsModule.Persistence --startup-project src/ClaimsModule.API` — applied `20261207155126_AddReserveTransactionIdentity` to the configured local SQL Server database.
- **Coverage:** Tests exercise transaction-level reserve authority, recovery sign/component constraints, approval thresholds, self-approval prevention, policy-link gate, rejection/retraction history, manager override, aggregate warnings, latest-event status/balance derivation, EF identity/index mapping, and API validation warning extensions.
- **Accepted interpretation:** DEC-10 models each submission/decision as an immutable event with a stable transaction ID; approved reserves count in balances before GL posting completes.
- **Limit:** SQL Server local migration was applied. Reserve workflows use transactional persistence and concurrency checks, but concurrent SQL Server command behavior remains part of T15 integration verification. GL posting remains T10.

## 2026-12-07 — T09 reliable reserve enqueue

- **Full tests:** From `backend/`, `dotnet test ClaimsModule.sln` — passed, 113 passed, 0 failed, 0 skipped.
- **Build:** From `backend/`, `dotnet build ClaimsModule.sln` — succeeded, 0 warnings, 0 errors.
- **Model consistency:** `dotnet ef migrations has-pending-model-changes --project src/ClaimsModule.Persistence --startup-project src/ClaimsModule.API` — no pending model changes.
- **Migration:** `dotnet ef database update --project src/ClaimsModule.Persistence --startup-project src/ClaimsModule.API` — applied `20261207161304_AddReservePostingOutbox` to the configured local SQL Server.
- **Coverage:** Tests verify an outbox intent accompanies auto-approved and manually approved reserve projections, pending approvals have no GL intent, dispatch passes reserve-history ID/claim ID/stable key to Hangfire, and enqueue failures are retried with a later attempt time.
- **Design:** DEC-11 adopts SQL transactional outbox + Hangfire SQL storage. Hangfire 1.8.25 is configured with auto-prepared `Hangfire` schema. The outbox dispatcher enqueues durable jobs; Hangfire Server processing is deferred to T10 with the posting handler.
- **Limit:** Dispatch uses at-least-once delivery; a crash after Hangfire accepts a job and before the outbox mark can create a duplicate job. T10 must make posting and audit effects idempotent by the supplied key. Multi-instance SQL Server concurrency remains for T15.

## 2026-12-07 — T10 GL posting and SLA monitoring

- **Full tests:** From `backend/`, `dotnet test ClaimsModule.sln` — passed, 122 passed, 0 failed, 0 skipped.
- **Build:** From `backend/`, `dotnet build ClaimsModule.sln --no-restore` — succeeded, 0 warnings, 0 errors.
- **Model consistency:** `dotnet ef migrations has-pending-model-changes --project src/ClaimsModule.Persistence --startup-project src/ClaimsModule.API` — no pending model changes.
- **Migration:** `dotnet ef database update --project src/ClaimsModule.Persistence --startup-project src/ClaimsModule.API` — applied `20261207163508_AddReservePostingConcurrencyAndSlaState` to the configured local SQL Server.
- **Runtime smoke:** Started the API against local SQL Server. Hangfire SQL objects installed; server started and listened on `default` and `reserve-posting`; `/health/ready` and `/health/live` both returned HTTP 200. The server was stopped after the smoke check.
- **Coverage:** Tests verify simulated journal accounts/amount/job ID, duplicate posting replay, mismatch rejection, one final-failure audit, ten-retry configuration, SLA stale boundary, fresh/closed exclusions, unchanged claim status, 24-hour rolling deduplication, and cross-organisation processing.
- **Assumption:** The assessment specifies retries but not a count; implementation uses Hangfire's documented standard 10 automatic retries.
- **Limit:** Posting and SLA handler behavior is tested directly with EF InMemory; startup/storage are verified against local SQL Server. Concurrent SQL Server job execution and failure-retry exhaustion through a live Hangfire worker remain T15 integration checks.

## 2026-12-07 — T11 document storage and authorized downloads

- **Full tests:** From `backend/`, `dotnet test ClaimsModule.sln` — passed, 132 passed, 0 failed, 0 skipped.
- **Build:** Included in `dotnet test`; all backend and test projects built successfully with no warnings or errors.
- **Model consistency:** `dotnet ef migrations has-pending-model-changes --project src/ClaimsModule.Persistence --startup-project src/ClaimsModule.API` — no pending model changes; T11 reuses the existing document metadata table.
- **Coverage:** Tests verify the MIME/extension allowlist, 50 MB limit, path/name rejection, and local filesystem storage containment/readback.
- **Limit:** Azure Blob/Azurite runtime upload, SAS redirect, and SQL-failure compensation were not exercised end to end; retain these as T15 integration checks. Azurite configuration keys are documented in `SECRETS-AND-LOCAL-DEV.md`; local settings remain untracked and were not printed.

## 2026-12-07 — T12 Angular foundation and shared API/auth experience

- **Install:** From `frontend/`, `npm ci` passed with Node 22.22.3; 0 vulnerabilities reported.
- **Tests:** From `frontend/`, `npm test` passed, 3 tests across 2 files.
- **Production build:** From `frontend/`, `npm run build` passed without warnings; 442 kB initial raw bundle and a 1.93 kB lazy workspace chunk.
- **Runtime note:** Angular 22 requires Node 22.22.3 or later supported versions. The host Node 21.1.0 is unsupported; these commands were run using Node 22.22.3 and npm 10.9.4 via `npx`.

## 2026-12-07 — T13 dashboard and FNOL UI

- **Tests:** From `frontend/`, `npm test` passed, 9 tests across 4 files, using Node 22.22.3.
- **Production build:** `npm run build` succeeded. Dashboard, FNOL, and claim-created pages are lazy-loaded. Angular reports one component stylesheet budget warning: FNOL component styles are 5.02 kB against the 4 kB warning budget (8 kB error budget).
- **Coverage:** API query/payload mapping; future loss dates; reserve role thresholds and recovery sign rules; party identity validation.
- **Limit:** Browser-level interaction and API-connected end-to-end flows have not been exercised.

## 2026-12-07 — T14 claim detail UI and failed posting retry

- **Frontend tests:** From `frontend/`, `npm test` passed, 11 tests across 4 files.
- **Frontend production build:** `npm run build` succeeded with 491.75 kB initial raw bundle and lazy claim-detail chunk. Component stylesheet warnings remain: FNOL 5.02 kB and claim detail 7.90 kB exceed the 4 kB warning budget but remain below the 8 kB error budget.
- **Backend tests:** From `backend/`, `dotnet test ClaimsModule.sln --no-restore` passed, 133 tests, 0 failed, 0 skipped.
- **Backend build:** `dotnet build ClaimsModule.sln --no-restore` succeeded with 0 warnings and 0 errors.
- **Retry behavior:** The failed posting retry resets the existing outbox dispatch state and posting projection in one transaction, preserves the approved reserve event and original idempotency key, records `GL_POSTING_RETRY_REQUESTED`, and safely treats a repeated request while Pending as a no-op.
- **Limit:** Browser-level interactions, live API workflow, and the Hangfire retry endpoint against SQL Server remain unverified end to end.

## 2026-12-07 - T15 acceptance verification

- Backend tests: From `backend/`, `dotnet test ClaimsModule.sln --no-restore` passed 133 tests, 0 failed, 0 skipped.
- Backend build: `dotnet build ClaimsModule.sln --no-restore` succeeded with 0 warnings and 0 errors.
- EF checks: `dotnet ef migrations has-pending-model-changes --project src/ClaimsModule.Persistence --startup-project src/ClaimsModule.API` reported no pending model changes. `dotnet ef database update` reported the configured local database was current. A randomly named temporary SQL database was migrated from all seven migrations for API smoke checks. The API was stopped afterward; environment policy rejected the cleanup command, so the isolated temporary database and local document test directory may remain and should be removed manually.
- Frontend: With Node 22.22.3 and npm 10.9.4, `npm test` passed 12 tests across 5 files; `npm run build` succeeded with a 491.75 kB initial bundle. Angular emitted stylesheet budget warnings for FNOL (5.02 kB) and claim detail (7.79 kB), both below the 8 kB error budget.
- API smoke checks on temporary SQL: Readiness; unauthenticated 401 and role-based 403; reference lookups; structured validation errors; 12 concurrent claim creations with unique contiguous numbers; idempotency replay and payload mismatch 409; detail/parties/risk; valid and invalid transitions; claimant-removal and reserve gates; reserve creation and Hangfire GL posting to `Posted`; warning acknowledgement actor/time; and newest-first audit listing.
- Document storage: Against Azurite, uploaded a synthetic document, retrieved its SAS URL, and downloaded its contents. Against local filesystem storage, uploaded a synthetic document; unauthenticated download returned 401, authenticated download returned the expected bytes, and the upload root was not directly mapped. This uncovered a UI defect: relative local download URLs were opened without the Bearer-authenticated API call. The UI now uses authenticated blob download for relative URLs and opens absolute SAS URLs directly; `document-download.spec.ts` covers that split.
- Limits: AT-06 rollback-after-persistence-failure and soft-delete number reuse were not exercised end to end. Reserve decision races, a live failed-Hangfire-job retry cycle, production Azure credentials/SAS, MIME/50 MB boundary uploads, SQL compensation on metadata failure, and browser layout/interactions remain unverified live scenarios; related rule paths have automated unit coverage where present. The 12-request SQL concurrency smoke is not a load/soak test. One synthetic Azurite test blob may remain in the existing emulator data directory. T16 deployment verification remains outstanding.

## 2026-12-08 - Claim validation issue recheck

- Backend tests: From `backend/`, `dotnet test ClaimsModule.sln --no-restore` passed 137 tests, 0 failed, 0 skipped. The focused validation issue tests passed 11 tests.
- Backend build: `dotnet build ClaimsModule.sln --no-restore` succeeded with 0 warnings and 0 errors.
- EF model check: `dotnet ef migrations has-pending-model-changes --project src/ClaimsModule.Persistence --startup-project src/ClaimsModule.API` reported no pending model changes.
- Frontend tests: `npm run test` passed 13 tests across 5 files.
- Frontend production build: `npm run build` succeeded. Existing stylesheet budget warnings remain for FNOL (5.02 kB) and claim detail (7.86 kB), below the 8 kB error budget.
- Coverage: Rechecking an issue whose condition still applies leaves it unchanged. When the condition no longer applies, it soft-deletes the issue and records `VALIDATION_ISSUE_DELETED` with the actor and issue reference. Tests verify the soft-deleted issue is hidden from normal claim reads, including for a corrected Critical claimant issue. The UI reports removal and refreshes claim detail.
- Migration: `RemoveResolvedValidationIssueState` converts previously resolved issues to soft-deleted rows before dropping the resolved-state columns, preventing those issues from reappearing as active.
