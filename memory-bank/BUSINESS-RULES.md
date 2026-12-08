# Business Rules

This document records the assessment-defined claim and reserve rules plus the six interpretations accepted by the project owner on 2026-12-03. Requirement IDs and source sections are in [REQUIREMENTS.md](REQUIREMENTS.md); decision rationale is in [DECISIONS.md](DECISIONS.md).

## FNOL and claim creation

- **BR-C-01:** Loss date cannot be in the future; report a Critical issue.
- **BR-C-02:** A loss date outside the linked policy effective period creates the Warning `Loss date is outside the policy effective period.` Acknowledge the warning before opening; retain its audit/history rather than deleting it.
- **BR-C-03:** At least one Claimant party is required before opening; missing claimant is Critical for the Open transition.
- **BR-C-04:** Claim numbers are unique per organisation and have format `CLM-{YYYY}-{7-digit-zero-padded-sequence}`. Allocate numbers atomically. Soft-deleted claims retain their allocated number.
- **BR-C-05:** Cause-of-loss code must exist and be active; otherwise Critical.
- **BR-C-06:** Missing PolicyId creates a policy-unknown Warning. Reserve creation is prohibited until a policy is linked, even if the warning is acknowledged to open the claim.
- **BR-C-07:** Loss description is required and at least 20 characters; otherwise Critical.
- **BR-C-08:** FNOL creates the claim and submitted child records transactionally. A failure must not leave a partial claim or consume a committed claim number.
- **BR-C-09:** No risk objects produces a Warning. Estimated loss is optional; loss location is free text.

### Validation severity and acknowledgement

- Active Critical issues block `Draft → Open`.
- Warnings are non-blocking unless a specific rule adds a condition. The policy-period warning must be acknowledged before opening.
- Record warning acknowledgement with the acting user and UTC timestamp. Preserve the underlying issue for audit/history.
- Recheck re-evaluates the issue against current claim and reference data. If the condition still applies, keep the issue unchanged. If it no longer applies, soft-delete the issue and audit the deletion; the audit event preserves its history. A soft-deleted issue is not reopened by the recheck endpoint.
- A no-policy warning may be acknowledged to open the claim, but it does not permit reserve creation without a linked policy.

## Claim lifecycle

Allowed states: `Draft`, `Open`, `UnderInvestigation`, `PendingPayment`, `Closed`, `Reopened`, `Withdrawn`.

Allowed transitions and conditions:

| From | To | Conditions |
|---|---|---|
| Draft | Open | No unresolved Critical issue; claimant exists; policy-period warning acknowledged if present |
| Open | UnderInvestigation | Valid transition; handler or supervisor |
| Open | PendingPayment | At least one Approved reserve |
| Open | Closed | All closure rules pass |
| Open | Withdrawn | Withdrawal reason code supplied |
| UnderInvestigation | Open | Handler manually reverts |
| UnderInvestigation | PendingPayment | Approved reserve and liability determined |
| UnderInvestigation | Closed | All closure rules pass |
| UnderInvestigation | Withdrawn | Withdrawal reason supplied |
| PendingPayment | Closed | All closure rules pass |
| Closed | Reopened | Supervisor or manager; reopen reason code supplied |
| Reopened | Open | Immediate transition on reopen |

- Reject unlisted transitions with HTTP 422 and include valid next statuses.
- Closure requires: no reserve in `PendingApproval`; no unresolved Critical issue; at least one Claimant.
- If any reserve component has a positive current amount at closure, require explicit confirmation and a justification note.
- For a transition whose role is not specified in the assessment, handler or supervisor may perform it; manager inherits supervisor permissions. Explicit transition-specific role restrictions take precedence.

## Reserve management

- Supported components: Indemnity, Expense, ALAE, SubrogationRecoverable.
- Reserve thresholds are based on the individual transaction, not running aggregate:

| Transaction amount | Required authority | Result on creation |
|---|---|---|
| ≤ $10,000 | Any role | Auto-approved; enqueue GL job immediately |
| > $10,000 and ≤ $100,000 | Supervisor or manager | PendingApproval; do not enqueue GL job |
| > $100,000 | Manager | PendingApproval; do not enqueue GL job |

- A reserve approver cannot be the submitter. Reject self-approval with HTTP 422 and message `Self-approval is not permitted.`
- PendingApproval transactions cannot be changed. The submitter may retract to Cancelled and submit a new transaction.
- Rejected transactions remain in history. Revised amounts create new transaction records.
- Approval changes the transaction status to Approved and enqueues its GL posting. Rejection records a reason and does not enqueue posting.
- Keep reserve history append-only. Current component balances are computed from approved/posted transactions; record amount/delta, previous/new amount, reason, user, timestamp, approval reference, and GL status.
- Only SubrogationRecoverable may have a negative transaction. Apply authority threshold to the absolute value. No minimum component or net claim balance is imposed because the assessment does not define one.
- Reserve creation requires a linked policy.
- Approved aggregate reserves should not exceed $10,000,000 unless a manager override is set. A manager override permits the claim to exceed this aggregate limit, but does not bypass per-transaction authority. A manager must set the override before the crossing transaction, provide a reason, and generate an audit event.

## GL posting

- Every approved reserve transaction is posted through Hangfire using idempotency key `Reserve:{ReserveId}:Change:{ChangeSequence}`.
- Job execution checks for a prior successful posting before any write. Duplicate execution with the same key is a no-op.
- On success, write `GL_POSTING_SIMULATED`, describing DR Change in Outstanding Reserves / CR Outstanding Loss Reserves and the amount; update PostingStatus to Posted and store the Hangfire job ID.
- Hangfire retries failures. After retries are exhausted, mark Failed and write `GL_POSTING_FAILED` with failure details.
- A manual retry is allowed only for a Failed posting. Reset its existing outbox item and posting projection transactionally, retain the original reserve history and idempotency key, and write `GL_POSTING_RETRY_REQUESTED`. Repeated retry requests while Pending are no-ops.

## SLA monitoring

- Run every 15 minutes.
- Find claims in Draft or Open that have not been updated in 48 hours.
- Write `SLA_BREACH_DETECTED`; do not change claim status or send external notification.
- Do not add a duplicate event for the same claim until at least 24 hours after its last breach event.

## Document storage and retrieval

- Azure Blob is primary storage; local filesystem is the development fallback behind `IStorageService`.
- Azure container: `claim-documents`; key: `{organisationId}/{claimId}/{sanitisedFilename}`.
- Local storage root: `/uploads/{organisationId}/{claimId}/`.
- Limit uploads to 50 MB and allow only PDF, JPEG, PNG, DOCX, XLSX, TXT, and CSV MIME types.
- Azure downloads use a one-hour SAS URL and file bytes are not proxied through the API.
- Local fallback URLs route through an application download handler that authorizes claim access before serving the file. Do not expose the uploads root as a public static directory.
- Every upload creates `DOCUMENT_UPLOADED` with the document ID as related entity.

## Audit

- Claim audit log is immutable and append-only. No application update/delete operations are allowed.
- All writes use `IAuditLogService`; handlers must not write audit rows directly through DbContext.
- Record claim create, status change, party add/remove, reserve create/auto-approve/approve/reject/retract, GL success/failure, document upload, close/reopen, SLA breach, and validation issue events.
- Include old/new values for status changes, rejection reason for reserve rejection, journal details for GL success, and related entity ID for document upload.
- Store UTC timestamps as `DATETIMEOFFSET(7)` and propagate request CorrelationId to audit events in the same request.

## Accepted interpretations

These are decisions, not additional assessment quotes. See [DECISIONS.md](DECISIONS.md) for alternatives and rationale.

- **DEC-01:** Transactional counter increment and claim insert commit together to meet the no-gap/no-reuse requirement for committed claim numbers.
- **DEC-02:** Persist warning acknowledgement metadata; acknowledging a no-policy warning does not enable financial actions.
- **DEC-03:** Manager override permits aggregate reserves above $10m but leaves transaction-level approvals in force.
- **DEC-04:** Use absolute value for threshold checks on negative recovery transactions; do not invent a balance floor.
- **DEC-05:** Use explicitly named transition roles where supplied; otherwise handler/supervisor, with manager inheriting supervisor permissions.
- **DEC-06:** Azure uses SAS downloads; local storage uses an authorized application download URL.
