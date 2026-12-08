# API Design

## Status and conventions

Target REST/JSON API based on the assessment and architect review. The API project has a host, middleware, Swagger, health checks, and global error handling. FNOL, claim list/detail, audit query, validation warning acknowledgement, party management, and claim lifecycle endpoints are implemented; financial workflows remain future implementation. Route details should remain aligned with `REQUIREMENTS.md`; business rules are in `BUSINESS-RULES.md`.

- Prefix: `/api`.
- Authentication: signed JWT Bearer token; derive user and organisation from validated claims. API endpoints require authentication by default, with health checks explicitly anonymous.
- Commands and queries dispatch through MediatR. Controllers perform HTTP binding, response/status mapping, and file multipart handling only.
- Use explicit request/response DTOs. Do not bind EF entities directly.
- State-changing requests may supply `Idempotency-Key` (1–255 characters). For keyed MediatR writes, the response DTO, business changes, audit entries, and idempotency record commit in one SQL transaction. Repeating the same key with the same request target and exact request body replays the saved command result; reusing it for different input returns 409. Records are organisation-scoped and currently have no expiry.
- Paginated endpoints use `page` (default 1) and `pageSize` (default 20, maximum 100), returning items plus total count. Audit/history are ordered newest first.
- Claim detail includes the 10 most recent audit events. Claim-list `clientName` and `policyNumber` come from the linked policy; they are null when no policy is linked. `totalReserves` is the sum of current component balances.

## Endpoint-to-use-case map

| Route | Operation | MediatR use case |
|---|---|---|
| `POST /api/claims` | Create FNOL and children transactionally; return 201 and claim number | `CreateClaimCommand` |
| `GET /api/claims` | Filtered/paginated claim summaries | `ListClaimsQuery` |
| `GET /api/claims/{id}` | Claim detail with parties, risk objects, reserve summary, documents, and recent audit | `GetClaimDetailQuery` |
| `GET /api/claims/{id}/audit` | Paginated reverse-chronological audit events | `GetClaimAuditQuery` |
| `PUT /api/claims/{id}/validation-issues/{issueId}/acknowledgement` | Acknowledge a warning, retaining the issue and recording actor/time | `AcknowledgeValidationWarningCommand` |
| `POST /api/claims/{id}/validation-issues/{issueId}/recheck` | Re-evaluate the issue against current claim/reference data; returns `{ issueId, deleted }`, keeping it if the condition still applies or soft-deleting and auditing it otherwise | `RecheckValidationIssueCommand` |
| `GET /api/claims/{id}/status-transitions` | List valid next statuses for the claim and authenticated role | `GetValidClaimStatusTransitionsQuery` |
| `PUT /api/claims/{id}/status` | Validate and apply allowed status transition | `TransitionClaimStatusCommand` |
| Claim party endpoints under `/api/claims/{id}/parties` | Add or soft-remove party; removal of final claimant is rejected | `AddClaimPartyCommand`, `RemoveClaimPartyCommand` |
| `POST /api/claims/{id}/reserves` / `GET /api/claims/{id}/reserves` | Submit a reserve / read current balances and transaction states | `CreateReserveCommand`, `ListReservesQuery` |
| `GET /api/claims/{id}/reserves/history` | Paginated immutable reserve decision events | `GetReserveHistoryQuery` |
| `POST /api/claims/{id}/reserves/{reserveId}/approve` | Approve a pending reserve transaction | `ApproveReserveCommand` |
| `POST /api/claims/{id}/reserves/{reserveId}/reject` | Reject a pending transaction with reason | `RejectReserveCommand` |
| `POST /api/claims/{id}/reserves/{reserveId}/retract` | Retract a pending transaction as its submitter | `RetractReserveCommand` |
| `POST /api/claims/{id}/reserves/{reserveId}/retry-posting` | Reschedule a failed approved posting through its existing outbox record and stable idempotency key | `RetryReservePostingCommand` |
| `PUT /api/claims/{id}/reserve-override` | Set a manager aggregate-limit override with reason | `SetReserveOverrideCommand` |
| `POST /api/claims/{id}/documents` | Multipart upload (`file`, optional `documentType`); returns metadata | `UploadClaimDocumentCommand` |
| `GET /api/claims/{id}/documents` | List claim documents with Azure SAS or local authorized download URLs | `ListClaimDocumentsQuery` |
| `GET /api/claims/{id}/documents/{documentId}` | Redirects to one-hour Azure read SAS or streams authorized local file | `GetClaimDocumentQuery` |
| `GET /api/policies/search` | Search seeded policies by policy number/client name | `SearchPoliciesQuery` |
| `GET /api/policies/{id}/coverage` | Read policy coverages for FNOL | `GetPolicyCoverageQuery` |
| Cause-code/status reference endpoints | Read active causes and available transitions | `ListCauseOfLossCodesQuery`, `GetValidStatusTransitionsQuery` |

The assessment specifies reserve and party endpoint behaviors but does not require the design doc to invent route variants for each approve/reject/retract action. Keep those actions under the claim resource and use consistent resource-oriented routes when implementing; document the final route paths in OpenAPI.

## Validation and error contract

Use the assessment-required HTTP 422 structured validation shape:

```json
{
  "type": "https://example.invalid/problems/validation",
  "title": "One or more validation errors occurred.",
  "status": 422,
  "errors": {
    "lossDate": ["Loss date must not be in the future."]
  },
  "code": "VALIDATION_FAILED",
  "traceId": "..."
}
```

The `type` URI must be stable and owned by the application; the sample host is illustrative, not a required domain. `errors` is field-keyed. Workflow failures may additionally include structured blockers or `validNextStatuses`. Keep reserve self-approval's specified text: `Self-approval is not permitted.`

Malformed JSON and invalid idempotency headers return 400 Problem Details. Semantically invalid request models and FluentValidation errors return 422 with camelCase field keys. Unexpected errors return an opaque 500 response; details remain in server logs.

Map errors consistently:

- 400: malformed request/binding failure.
- 401: unauthenticated.
- 403: authenticated but unauthorized.
- 404: claim/policy/document not found or outside caller's visible organisation scope.
- 409: stale rowversion/concurrency conflict or idempotency key reused for a different payload.
- 422: field/business validation failure, disallowed transition, reserve authority or self-approval violation, closure blockers.
- Lifecycle 422 responses include `validNextStatuses`; closure/opening and reserve-state gates include `blockers` when applicable.
- 500: unexpected failure with opaque public details and server-side trace ID.

Use one API exception handler to map application exceptions/results to Problem Details. Never return stack traces, SQL details, storage credentials, or raw provider errors.

## Authorization

- Authenticate through assessment mock Bearer auth; expose stable `UserId`, `OrganisationId`, and role claims.
- Apply endpoint/policy checks and repeat financial/workflow checks in Application handlers. `ICurrentUser` and `ICurrentOrganisation` abstractions supply trusted context.
- Never accept `SubmittedBy`, `ApprovedBy`, organisation ID, or caller role as trusted request-body values.
- Apply organisation scoping to claim, audit, reserve, and document access. Frontend role gating does not secure API endpoints.
- Use the accepted transition role matrix and reserve threshold rules from `BUSINESS-RULES.md`.
- Available role policies: `Handler` permits handler/supervisor/manager, `Supervisor` permits supervisor/manager, and `Manager` permits manager.
- Development-only test routes issue short-lived tokens for the seeded test organisation and expose identity/role probes. They accept only a role selector; actor and organisation IDs are generated server-side. The routes do not exist outside Development.
- Configure `Authentication:SigningKey` with at least 32 UTF-8 bytes outside Development. Development generates a temporary in-memory key when none is configured; tokens expire after 15 minutes and become invalid after an API restart.
- Requests may carry `X-Correlation-ID` as a non-empty GUID. Missing or invalid values are replaced with a generated GUID and returned in the same response header. The value is available to application services through `ICorrelationContext`, included in request logging scopes and Problem Details, and should be copied to each audit event written by that request. `traceId` remains the ASP.NET request trace identifier.

## Transaction and audit contract

- `POST /api/claims` is one transaction for counter, claim/child rows, initial reserve, validation issues, and audit records.
- Every command that changes business state writes its required audit event through `IAuditLogService` in the same SQL transaction as the state change.
- Reserve approval and auto-approved initial reserves record durable Hangfire intent transactionally in `ReservePostingOutbox` (DEC-11).
- Document bytes are stored externally. A successful upload is followed by metadata/audit persistence; compensate or schedule cleanup if SQL persistence fails.

## Related documents

- `ARCHITECTURE.md`: boundaries, validation pipeline, authorization, transactions, jobs, audit, and storage.
- `REQUIREMENTS.md`: requirement IDs and source sections.
- `ACCEPTANCE-CRITERIA.md`: API verification scenarios.
