using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Claims;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Policy;
using Xunit;

namespace ClaimsModule.Tests.Application;

public sealed class CreateClaimHandlerTests
{
    [Fact]
    public async Task Unknown_cause_code_creates_draft_and_retains_critical_issue()
    {
        var store = new RecordingClaimCreationStore();
        var handler = new CreateClaimHandler(
            new EmptyReferenceDataReader(), store, new TestCurrentUser(), new FixedTimeProvider());
        var command = new CreateClaimCommand(
            PolicyId: null,
            LossDate: new DateOnly(2026, 6, 1),
            CauseOfLossCode: "COL-UNKNOWN",
            LossDescription: "A sufficiently detailed loss description.",
            LossLocation: "Warehouse",
            EstimatedLossAmount: null,
            Parties: [new CreateClaimParty("Claimant", "Person", "Alex", "Example", null, null, null)],
            RiskObjects: [],
            InitialReserve: null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.Equal("Draft", result.Status);
        Assert.Equal("CLM-2026-0000001", result.ClaimNumber);
        Assert.Equal("COL-UNKNOWN", store.Claim!.LossEvent!.CauseOfLossCode);
        Assert.Contains(result.Issues, issue =>
            issue.Code == FnolIssueCodes.CauseOfLossInvalid && issue.Severity == ValidationSeverities.Critical);
        Assert.Contains(store.AuditEvents, audit => audit.EventType == "VALIDATION_ISSUE_RECORDED");
        Assert.Contains(store.AuditEvents, audit => audit.EventType == "PARTY_ADDED");
    }

    [Fact]
    public async Task Initial_reserve_without_linked_policy_is_rejected()
    {
        var handler = new CreateClaimHandler(
            new EmptyReferenceDataReader(), new RecordingClaimCreationStore(),
            new TestCurrentUser(), new FixedTimeProvider());
        var command = new CreateClaimCommand(
            null, new DateOnly(2026, 6, 1), "COL-FIRE", "A sufficiently detailed loss description.",
            null, null, [], [], new CreateInitialReserve(ReserveComponents.Indemnity, 100m, "Initial estimate"));

        var exception = await Assert.ThrowsAsync<FluentValidation.ValidationException>(
            () => handler.Handle(command, CancellationToken.None));
        Assert.Equal("initialReserve", Assert.Single(exception.Errors).PropertyName);
    }

    [Fact]
    public async Task Linked_policy_allows_low_authority_initial_reserve_auto_approval()
    {
        var store = new RecordingClaimCreationStore();
        var policy = new Policy
        {
            Id = Guid.NewGuid(), PolicyNumber = "POL-1", ClientName = "Example",
            EffectiveDate = new DateOnly(2026, 1, 1), ExpirationDate = new DateOnly(2026, 12, 31), Status = "Active"
        };
        var handler = new CreateClaimHandler(
            new PolicyReferenceDataReader(policy), store, new TestCurrentUser(), new FixedTimeProvider());
        var command = new CreateClaimCommand(
            policy.Id, new DateOnly(2026, 6, 1), "COL-FIRE", "A sufficiently detailed loss description.",
            null, null, [new CreateClaimParty("Claimant", "Person", "Alex", "Example", null, null, null)], [],
            new CreateInitialReserve(ReserveComponents.Indemnity, 1_000m, "Initial estimate"));

        await handler.Handle(command, CancellationToken.None);

        var reserve = Assert.Single(store.Claim!.ReserveComponents);
        Assert.Equal(1_000m, reserve.CurrentAmount);
        Assert.Equal("Approved", Assert.Single(reserve.History).Status);
        Assert.Contains(store.AuditEvents, audit => audit.EventType == "RESERVE_AUTO_APPROVED");
    }

    private sealed class RecordingClaimCreationStore : IClaimCreationStore
    {
        public Claim? Claim { get; private set; }
        public IReadOnlyList<ClaimAuditEvent> AuditEvents { get; private set; } = [];

        public Task CreateAsync(Claim claim, int claimYear, IReadOnlyList<ClaimAuditEvent> auditEvents, CancellationToken cancellationToken)
        {
            Claim = claim;
            Claim.ClaimNumber = $"CLM-{claimYear}-0000001";
            AuditEvents = auditEvents;
            return Task.CompletedTask;
        }
    }

    private class EmptyReferenceDataReader : IReferenceDataReader
    {
        public Task<IReadOnlyList<CauseOfLossCode>> ListActiveCausesAsync(CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<CauseOfLossCode>>([]);
        public Task<CauseOfLossCode?> FindCauseAsync(string code, CancellationToken cancellationToken) => Task.FromResult<CauseOfLossCode?>(null);
        public virtual Task<Policy?> FindPolicyAsync(Guid policyId, CancellationToken cancellationToken) => Task.FromResult<Policy?>(null);
        public Task<IReadOnlyList<Policy>> SearchPoliciesAsync(string? search, CancellationToken cancellationToken) => Task.FromResult<IReadOnlyList<Policy>>([]);
        public Task<Policy?> GetPolicyWithCoveragesAsync(Guid policyId, CancellationToken cancellationToken) => Task.FromResult<Policy?>(null);
    }

    private sealed class PolicyReferenceDataReader(Policy policy) : EmptyReferenceDataReader
    {
        public override Task<Policy?> FindPolicyAsync(Guid policyId, CancellationToken cancellationToken) =>
            Task.FromResult<Policy?>(policyId == policy.Id ? policy : null);
    }

    private sealed class TestCurrentUser : ICurrentUser
    {
        public Guid UserId { get; } = Guid.NewGuid();
        public string Role => "handler";
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => new(2026, 6, 15, 12, 0, 0, TimeSpan.Zero);
    }
}
