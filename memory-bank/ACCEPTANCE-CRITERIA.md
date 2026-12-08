# Acceptance Criteria

These are traceable verification scenarios derived from the assessment; they are not claims that tests have already been implemented or run. Requirement definitions are in [REQUIREMENTS.md](REQUIREMENTS.md), business rules in [BUSINESS-RULES.md](BUSINESS-RULES.md), and accepted interpretations in [DECISIONS.md](DECISIONS.md).

## FNOL and claim lifecycle

- **AT-01 (FR-04, FR-05, FNOL-01–09):** Submit valid FNOL with policy, loss details, claimant, risk objects, and optional initial reserve. Verify one atomic creation, HTTP 201, all supplied children, and correctly formatted unique claim number.
- **AT-02 (FNOL-01, FNOL-03–04):** Future loss date, invalid/inactive cause code, or description shorter than 20 characters produces Critical validation errors and blocks opening. Recheck an issue after correcting its source data; if the condition no longer applies, soft-delete the issue and record the deletion in audit history. If it still applies, leave it unchanged.
- **AT-03 (FNOL-02, FNOL-05, DEC-02):** Out-of-period and unknown-policy claims produce the specified warnings. Policy-period warning must be acknowledged to open; acknowledgement records user/time and retains issue history. Recheck deletes any issue whose condition no longer applies; the deleted issue no longer appears in claim detail or can be rechecked by its former ID. Unknown-policy acknowledgement does not permit reserve creation.
- **AT-04 (SM-02–03, DEC-05):** Each listed valid transition succeeds when its conditions and role are satisfied. Every unlisted transition returns 422 and lists valid next statuses. Verify default and explicitly restricted transition roles.
- **AT-05 (SM-04–06):** Closing with pending approval, unresolved Critical issue, or no claimant is blocked with the applicable issues. Positive current reserve requires explicit confirmation and a justification note.
- **AT-06 (FR-05, DEC-01):** Run concurrent claim submissions and confirm unique sequential numbers. Roll back a failed creation and confirm it leaves no persisted claim-number gap. Soft-delete a committed claim and confirm its number is not reused.

## Reserve authority and approval

- **AT-07 (RES-01–05, DEC-03–04):** Exercise transaction amounts at $10,000, $10,000.01, $100,000, and $100,000.01; verify auto-approval, required role, pending status, and GL enqueue behavior. Test negative SubrogationRecoverable values using absolute amount for authority and reject negative values for other components.
- **AT-08 (ROLE-04–05, RES-02–04):** Unauthorized roles cannot approve; submitter cannot self-approve and receives the specified 422. Verify supervisor/manager approval boundaries, rejection reason, and retained history.
- **AT-09 (RES-03–06):** Pending transaction cannot be modified. Retract changes it to Cancelled; rejected/retracted transactions remain in history; a revised submission creates a separate transaction.
- **AT-10 (RES-05, RES-09, DEC-03):** Attempt to cross the $10m aggregate limit without override and verify the specified warning. Set manager override with reason before crossing, verify audit entry, allow aggregate total above $10m, and still enforce individual transaction authority.

## API, jobs, documents, and audit

- **AT-11 (API-01–11):** Verify authentication, supplied idempotency key behavior, create status/body, filtering/pagination, detail response, party removal rules, reference endpoints, and structured 422 error shape.
- **AT-12 (JOB-01–05):** Execute GL job twice with one idempotency key and verify one posting/audit effect. Verify success fields, Hangfire job ID, retries, and final failed state/event. Verify SLA scan cadence and 24-hour deduplication for stale Draft/Open claims without status change.
- **AT-13 (DOC-01–06, API-08, DEC-06):** Verify MIME allowlist and 50 MB limit, sanitized storage key, document metadata and audit event, one-hour Azure SAS, and local fallback download authorization. Confirm the local uploads root is not public.
- **AT-14 (AUD-01–05):** Verify every required event is written with correct details, UTC `DATETIMEOFFSET(7)` timestamp and request CorrelationId. Verify application paths cannot update or delete existing audit entries.

## Frontend

- **AT-15 (UI-01–09):** Verify list filters, paging, empty state, claim detail navigation, and new-claim route; each FNOL step validates before continuing; threshold preview changes with amount; warnings prompt acknowledgement/confirmation; success shows claim number and opens detail. Verify role-gated reserve actions, valid status options, loading/error states, and document/audit displays.
- **AT-16 (UI-08–09, DOC-03, DOC-06):** Verify Bearer interceptor and user/role context; Azure download opens a SAS URL in a new tab; local download uses authorized fallback URL; responsive layout is usable at 1280px+.

## Assessment delivery

- **AT-17 (X-01–09):** Verify clean build and reproducible database setup from migrations; seed data is applied; README covers setup/configuration/deployment; architecture and AI workflow documents meet the specified contents; CI/CD builds backend, runs migrations, builds frontend, and deploys both; deployment URLs and handler/supervisor credentials are available for review.

## Test evidence

No tests were run while recording these criteria. Update `memory-bank/TEST-RESULTS.md` with commands, observed outputs, and any failures when verification is performed.
