# API Design

## Status and conventions

Target REST/JSON API based on the assessment and architect review. The API project now has a host, middleware, Swagger, health checks, and global error handling; claim workflow endpoints and handlers remain future implementation. Route details should remain aligned with `REQUIREMENTS.md`; business rules are in `BUSINESS-RULES.md`.

- Prefix: `/api`.
- Authentication: signed JWT Bearer token; derive user and organisation from validated claims. API endpoints require authentication by default, with health checks explicitly anonymous.
- Commands and queries dispatch through MediatR. Controllers perform HTTP binding, response/status mapping, and file multipart handling only.
- Use explicit request/response DTOs. Do not bind EF entities directly.
- State-changing requests may supply `Idempotency-Key`; writes are idempotent when this key is provided as required by the assessment.
- Paginated endpoints should use consistent page/pageSize and return items plus total count. Audit/history are ordered newest first.

## Endpoint-to-use-case map

| Route | Operation | MediatR use case |
|---|---|---|
| `POST /api/claims` | Create FNOL and children transactionally; return 201 and claim number | `CreateClaimCommand` |
| `GET /api/claims` | Filtered/paginated claim summaries | `ListClaimsQuery` |
| `GET /api/claims/{id}` | Claim detail with parties, risk objects, reserve summary, documents, and recent audit | `GetClaimDetailQuery` |
| `PUT /api/claims/{id}/status` | Validate and apply allowed status transition | `TransitionClaimStatusCommand` |
| Claim party endpoints under `/api/claims/{id}/parties` | Add or soft-remove party; removal of final claimant is rejected | `AddClaimPartyCommand`, `RemoveClaimPartyCommand` |
| Reserve endpoints under `/api/claims/{id}/reserves` | Create, list summary/history, approve, reject, retract | `CreateReserveCommand`, `ListReservesQuery`, `GetReserveHistoryQuery`, `ApproveReserveCommand`, `RejectReserveCommand`, `RetractReserveCommand` |
| `GET /api/claims/{id}/audit` | Paginated reverse-chronological audit events | `GetClaimAuditQuery` |
| `POST /api/claims/{id}/documents` | Multipart upload and metadata creation | `UploadClaimDocumentCommand` |
| `GET /api/claims/{id}/documents` | List claim documents and download URLs | `ListClaimDocumentsQuery` |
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

Map errors consistently:

- 400: malformed request/binding failure.
- 401: unauthenticated.
- 403: authenticated but unauthorized.
- 404: claim/policy/document not found or outside caller's visible organisation scope.
- 409: stale rowversion/concurrency conflict or idempotency key reused for a different payload.
- 422: field/business validation failure, disallowed transition, reserve authority or self-approval violation, closure blockers.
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

## Transaction and audit contract

- `POST /api/claims` is one transaction for counter, claim/child rows, initial reserve, validation issues, and audit records.
- Every command that changes business state writes its required audit event through `IAuditLogService` in the same SQL transaction as the state change.
- Reserve approval records durable Hangfire intent transactionally if the outbox recommendation in `ARCHITECTURE.md` is adopted.
- Document bytes are stored externally. A successful upload is followed by metadata/audit persistence; compensate or schedule cleanup if SQL persistence fails.

## Related documents

- `ARCHITECTURE.md`: boundaries, validation pipeline, authorization, transactions, jobs, audit, and storage.
- `REQUIREMENTS.md`: requirement IDs and source sections.
- `ACCEPTANCE-CRITERIA.md`: API verification scenarios.
