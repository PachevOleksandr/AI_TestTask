# Target Database Design

## Status

Logical target design based on the assessment and architect review. No EF model or migration exists yet. The treatment of soft-delete columns on immutable history is a pending owner decision; see the open issue below and `ARCHITECTURE.md`.

## Conventions

- SQL Server 2022/Azure SQL, EF Core 9 migrations, Fluent API configurations (`IEntityTypeConfiguration<T>`).
- GUID primary keys with sequential defaults; monetary fields `DECIMAL(19,4)`; UTC `DATETIMEOFFSET(7)`; short codes `NVARCHAR(50)`, names `NVARCHAR(255)`, free text `NVARCHAR(MAX)`.
- Business records carry `OrganisationId` (or the assessment's equivalent convention), audit columns, and soft-delete fields where allowed.
- Use `rowversion` concurrency tokens on Claim and reserve balance/projection roots.
- Global query filters cover tenant/organisation and ordinary soft-deleted records. Audit and immutable reserve-history handling is pending resolution of the conflict below.
- Seed policies, causes, statuses, and reference values through `HasData` or migrations, not startup-time schema/data mutation.

## Logical entities and ownership

| Entity | Ownership / purpose | Key mapping notes |
|---|---|---|
| Claim | Aggregate root for claim identity, status, policy link, assignment, loss event, parties, risk objects, and validation issues | Unique `(OrganisationId, ClaimNumber)`; `rowversion`; claim number allocated by transactional counter |
| LossEvent | Claim's reported incident | Claim FK; loss date, description, location, cause code, optional estimate |
| ClaimParty | Claimant, insured, witness, third party, attorney | Claim FK; role and party type codes; soft removal where business rules permit |
| ClaimRiskObject | Simplified affected vehicle/property/person/equipment/other asset | Claim FK; type and description/reference; no deep asset hierarchy |
| ClaimValidationIssue | Critical/Warning issue and resolution/acknowledgement state | Claim FK; severity/code/message; acknowledgement actor/time; preserve issue history |
| ClaimReserveComponent | Component/balance projection for claim | Claim FK; component type, current approved balance, concurrency token; recomputable from history |
| ReserveHistory | Immutable transaction, decision, and posting history | Claim/component FKs; signed amount, change sequence, reason, actor, timestamps, approval data, status, posting key/status |
| ClaimDocument | Metadata only; blob bytes remain external | Claim FK; safe file name, storage provider/key, MIME, size, uploader, timestamp |
| ClaimAuditLog | Append-only business event ledger | Claim FK; event, old/new data, actor, UTC timestamp, correlation ID, related entity; no update/delete path |
| CauseOfLossCode | Seeded active reference | Unique code; active flag and category |
| Policy | Minimal simulated seeded reference data | Policy number, client, effective/expiry dates, status, coverages |
| ClaimNumberCounter | Transactional sequence by organisation/year | Composite key `(OrganisationId, ClaimYear)`; increment in the claim creation transaction |
| ReservePostingOutbox (recommended) | Durable intent to enqueue a GL job | Unique idempotency key, payload/reference, enqueue state, retry metadata; not explicitly required by assessment |

The current reserve balance is a projection/read model. Immutable ReserveHistory remains the authoritative source for amount changes and approvals. Avoid putting the full reserve or audit history into the Claim navigation graph.

## Keys and indexes

- Unique: `(OrganisationId, ClaimNumber)`; `PolicyNumber` in seeded policy set; active reference code.
- Claim dashboard: indexes aligned with status, loss date, assigned handler, cause code, and policy filters. Consider composite indexes after implementation query shape is known.
- Audit/history: `(ClaimId, CreatedAt DESC)` and related entity lookup.
- Reserve posting: unique idempotency key `Reserve:{ReserveId}:Change:{ChangeSequence}`.
- Counter: primary/composite key `(OrganisationId, ClaimYear)`; atomic update under transaction.
- Add FK indexes for claim-owned records and document metadata.

Avoid adding indexes before observing actual EF query plans where the filter combinations make index choice uncertain.

## Transaction and concurrency model

- FNOL transaction includes counter increment, claim and child rows, initial reserve if present, validation records, and audit records. Rollback reverts the counter and all rows together.
- Claim status and reserve aggregate-changing commands check Claim `rowversion` and enforce current invariants within one transaction.
- A reserve approval that changes aggregate exposure must serialize/recompute the current approved total before commit; a read-then-write without concurrency protection is unsafe.
- Reserve History inserts are append-only. Current balance projection can update atomically with the new history record.
- Hangfire enqueue intent should be committed with approval and dispatched from an outbox if that reliability option is adopted.

## EF Core mapping guidance

- Use explicit precision, length, requiredness, enum/code conversions, FK delete behavior, and index definitions in Fluent configs.
- Do not cascade delete from Claim to audit/history. Claim soft delete must not silently erase ledger evidence.
- Use no-tracking projections for dashboard, detail sections, and audit/history pages; paginate unbounded history.
- Use database uniqueness as the final guard for claim numbers and job idempotency, alongside application checks.
- Define provider-specific SQL Server defaults such as sequential GUID generation in migrations/configuration; keep schema reproducible from a clean database.

## Pending schema question: soft-delete versus immutable ledgers

The assessment's conventions apply `IsDeleted`/`DeletedAt` broadly, while separate rules require audit and reserve history to be immutable and append-only. Updating `IsDeleted` is still an update and conflicts with a strict immutable ledger.

**Architect recommendation:** exclude `ClaimAuditLog` and immutable `ReserveHistory` from soft-delete mutation and never physically delete them through application paths. Apply ordinary soft deletion to business/master records where permitted. Confirm this interpretation before generating schema/migrations. If retention or privacy deletion is required later, design a separate controlled redaction/retention policy rather than silently changing ledger rows.

## Related documents

- `ARCHITECTURE.md` for boundaries, use-case and job flows.
- `REQUIREMENTS.md` for traceable assessment rules and source references.
- `BUSINESS-RULES.md` for claim/reserve invariants.
- `DECISIONS.md` for owner-approved interpretations; the pending soft-delete choice is not yet a decision.
