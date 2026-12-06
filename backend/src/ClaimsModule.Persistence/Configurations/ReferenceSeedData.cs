using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Policy;

namespace ClaimsModule.Persistence.Configurations;

public static class ReferenceSeedData
{
    public static readonly Guid OrganisationId = Guid.Parse("a0a00000-0000-0000-0000-000000000001");

    private static readonly DateTimeOffset SeedCreatedAt = new(2026, 5, 1, 0, 0, 0, TimeSpan.Zero);

    public static readonly Policy[] Policies =
    [
        Policy("b1000000-0000-0000-0000-000000000001", "POL-2024-001001", "Meridian Transport LLC", new(2024, 1, 1), new(2026, 12, 31), "Active"),
        Policy("b1000000-0000-0000-0000-000000000002", "POL-2024-001002", "Harborview Properties Inc", new(2024, 6, 1), new(2026, 5, 31), "Expired"),
        Policy("b1000000-0000-0000-0000-000000000003", "POL-2025-002001", "Coastal Builders Group", new(2025, 3, 1), new(2027, 2, 28), "Active"),
        Policy("b1000000-0000-0000-0000-000000000004", "POL-2025-002002", "Stanton Medical Group", new(2025, 1, 1), new(2026, 12, 31), "Active"),
        Policy("b1000000-0000-0000-0000-000000000005", "POL-2023-000099", "Archived Corp", new(2020, 1, 1), new(2021, 12, 31), "Expired")
    ];

    public static readonly PolicyCoverage[] PolicyCoverages =
    [
        Coverage("b2000000-0000-0000-0000-000000000001", "b1000000-0000-0000-0000-000000000001", "Vehicle"),
        Coverage("b2000000-0000-0000-0000-000000000002", "b1000000-0000-0000-0000-000000000001", "Cargo"),
        Coverage("b2000000-0000-0000-0000-000000000003", "b1000000-0000-0000-0000-000000000002", "Property"),
        Coverage("b2000000-0000-0000-0000-000000000004", "b1000000-0000-0000-0000-000000000002", "Liability"),
        Coverage("b2000000-0000-0000-0000-000000000005", "b1000000-0000-0000-0000-000000000003", "Property"),
        Coverage("b2000000-0000-0000-0000-000000000006", "b1000000-0000-0000-0000-000000000003", "Equipment"),
        Coverage("b2000000-0000-0000-0000-000000000007", "b1000000-0000-0000-0000-000000000004", "Liability"),
        Coverage("b2000000-0000-0000-0000-000000000008", "b1000000-0000-0000-0000-000000000004", "Vehicle"),
        Coverage("b2000000-0000-0000-0000-000000000009", "b1000000-0000-0000-0000-000000000005", "Property")
    ];

    public static readonly CauseOfLossCode[] CauseOfLossCodes =
    [
        Cause("c1000000-0000-0000-0000-000000000001", "COL-FIRE", "Fire", "Property"),
        Cause("c1000000-0000-0000-0000-000000000002", "COL-FLOOD", "Flood", "Weather"),
        Cause("c1000000-0000-0000-0000-000000000003", "COL-THEFT", "Theft", "Crime"),
        Cause("c1000000-0000-0000-0000-000000000004", "COL-VEH-COL", "Vehicle Collision", "Auto"),
        Cause("c1000000-0000-0000-0000-000000000005", "COL-VEH-COMP", "Vehicle Comprehensive", "Auto"),
        Cause("c1000000-0000-0000-0000-000000000006", "COL-LIAB", "Third Party Liability", "Liability"),
        Cause("c1000000-0000-0000-0000-000000000007", "COL-EQUIP", "Equipment Breakdown", "Equipment"),
        Cause("c1000000-0000-0000-0000-000000000008", "COL-WIND", "Wind / Storm", "Weather"),
        Cause("c1000000-0000-0000-0000-000000000009", "COL-INJURY", "Bodily Injury", "Liability"),
        Cause("c1000000-0000-0000-0000-000000000010", "COL-OTHER", "Other / Unknown", "General")
    ];

    public static readonly ClaimStatusTransition[] StatusTransitions =
    [
        Transition("d2000000-0000-0000-0000-000000000001", "Draft", "Open", "handler|supervisor|manager"),
        Transition("d2000000-0000-0000-0000-000000000002", "Open", "UnderInvestigation", "handler|supervisor|manager"),
        Transition("d2000000-0000-0000-0000-000000000003", "Open", "PendingPayment", "handler|supervisor|manager"),
        Transition("d2000000-0000-0000-0000-000000000004", "Open", "Closed", "handler|supervisor|manager"),
        Transition("d2000000-0000-0000-0000-000000000005", "Open", "Withdrawn", "handler|supervisor|manager"),
        Transition("d2000000-0000-0000-0000-000000000006", "UnderInvestigation", "Open", "handler|supervisor|manager"),
        Transition("d2000000-0000-0000-0000-000000000007", "UnderInvestigation", "PendingPayment", "handler|supervisor|manager"),
        Transition("d2000000-0000-0000-0000-000000000008", "UnderInvestigation", "Closed", "handler|supervisor|manager"),
        Transition("d2000000-0000-0000-0000-000000000009", "UnderInvestigation", "Withdrawn", "handler|supervisor|manager"),
        Transition("d2000000-0000-0000-0000-000000000010", "PendingPayment", "Closed", "handler|supervisor|manager"),
        Transition("d2000000-0000-0000-0000-000000000011", "Closed", "Reopened", "supervisor|manager"),
        Transition("d2000000-0000-0000-0000-000000000012", "Reopened", "Open", "system")
    ];

    public static readonly ClaimNumberCounter Counter2026 = new()
    {
        Id = Guid.Parse("d1000000-0000-0000-0000-000000000001"),
        OrganisationId = OrganisationId,
        ClaimYear = 2026,
        LastSequence = 0,
        CreatedAt = SeedCreatedAt
    };

    private static Policy Policy(
        string id,
        string number,
        string client,
        DateOnly effective,
        DateOnly expiration,
        string status) => new()
    {
        Id = Guid.Parse(id),
        OrganisationId = OrganisationId,
        PolicyNumber = number,
        ClientName = client,
        EffectiveDate = effective,
        ExpirationDate = expiration,
        Status = status,
        CreatedAt = SeedCreatedAt
    };

    private static PolicyCoverage Coverage(string id, string policyId, string coverageType) => new()
    {
        Id = Guid.Parse(id),
        OrganisationId = OrganisationId,
        PolicyId = Guid.Parse(policyId),
        CoverageType = coverageType,
        CreatedAt = SeedCreatedAt
    };

    private static CauseOfLossCode Cause(string id, string code, string name, string perilCategory) => new()
    {
        Id = Guid.Parse(id),
        OrganisationId = OrganisationId,
        Code = code,
        Name = name,
        PerilCategory = perilCategory,
        IsActive = true,
        CreatedAt = SeedCreatedAt
    };

    private static ClaimStatusTransition Transition(string id, string from, string to, string permission) => new()
    {
        Id = Guid.Parse(id),
        OrganisationId = OrganisationId,
        FromStatus = from,
        ToStatus = to,
        RequiredPermission = permission,
        CreatedAt = SeedCreatedAt
    };
}
