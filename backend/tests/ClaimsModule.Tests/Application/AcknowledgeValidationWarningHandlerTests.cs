using ClaimsModule.Application.Abstractions;
using ClaimsModule.Application.Claims;
using Xunit;

namespace ClaimsModule.Tests.Application;

public sealed class AcknowledgeValidationWarningHandlerTests
{
    [Fact]
    public async Task Acknowledges_warning_using_authenticated_actor_and_utc_time()
    {
        var store = new RecordingAcknowledgementStore(CreateIssue("Warning"));
        var user = new TestCurrentUser();
        var timeProvider = new FixedTimeProvider();
        var handler = new AcknowledgeValidationWarningHandler(store, user, timeProvider);

        var result = await handler.Handle(
            new AcknowledgeValidationWarningCommand(Guid.NewGuid(), store.Issue.Id), CancellationToken.None);

        Assert.Equal(user.UserId, store.ActorId);
        Assert.Equal(timeProvider.GetUtcNow(), store.AcknowledgedAt);
        Assert.Equal(user.UserId, result.AcknowledgedBy);
    }

    [Fact]
    public async Task Critical_issue_cannot_be_acknowledged()
    {
        var store = new RecordingAcknowledgementStore(CreateIssue("Critical"));
        var handler = new AcknowledgeValidationWarningHandler(store, new TestCurrentUser(), new FixedTimeProvider());

        var exception = await Assert.ThrowsAsync<FluentValidation.ValidationException>(() => handler.Handle(
            new AcknowledgeValidationWarningCommand(Guid.NewGuid(), store.Issue.Id), CancellationToken.None));

        Assert.Equal("issueId", Assert.Single(exception.Errors).PropertyName);
        Assert.Null(store.ActorId);
    }

    [Fact]
    public async Task Repeated_acknowledgement_does_not_repeat_the_write()
    {
        var userId = Guid.NewGuid();
        var issue = CreateIssue("Warning") with { AcknowledgedBy = userId, AcknowledgedAt = DateTimeOffset.UtcNow };
        var store = new RecordingAcknowledgementStore(issue);
        var handler = new AcknowledgeValidationWarningHandler(store, new TestCurrentUser(), new FixedTimeProvider());

        var result = await handler.Handle(
            new AcknowledgeValidationWarningCommand(Guid.NewGuid(), store.Issue.Id), CancellationToken.None);

        Assert.Equal(userId, result.AcknowledgedBy);
        Assert.Null(store.ActorId);
    }

    [Fact]
    public async Task Recheck_uses_authenticated_actor_and_current_utc_time()
    {
        var store = new RecordingAcknowledgementStore(CreateIssue("Critical"));
        var currentUser = new TestCurrentUser();
        var handler = new RecheckValidationIssueHandler(store, currentUser, new FixedTimeProvider());

        await handler.Handle(
            new RecheckValidationIssueCommand(Guid.NewGuid(), store.Issue.Id), CancellationToken.None);

        Assert.Equal(currentUser.UserId, store.RecheckActorId);
        Assert.Equal(new DateTimeOffset(2026, 12, 7, 12, 0, 0, TimeSpan.Zero), store.RecheckedAt);
    }

    private static ClaimValidationIssueDto CreateIssue(string severity) =>
        new(Guid.NewGuid(), "POLICY_PERIOD_MISMATCH", severity, "Outside policy period.", null, null);

    private sealed class RecordingAcknowledgementStore(ClaimValidationIssueDto issue) : IValidationAcknowledgementStore
    {
        public ClaimValidationIssueDto Issue { get; } = issue;
        public Guid? ActorId { get; private set; }
        public DateTimeOffset? AcknowledgedAt { get; private set; }
        public Guid? RecheckActorId { get; private set; }
        public DateTimeOffset? RecheckedAt { get; private set; }

        public Task<ClaimValidationIssueDto?> GetValidationIssueAsync(
            Guid claimId, Guid issueId, CancellationToken cancellationToken) => Task.FromResult<ClaimValidationIssueDto?>(Issue);

        public Task<ClaimValidationIssueDto> AcknowledgeWarningAsync(
            Guid claimId, Guid issueId, Guid userId, DateTimeOffset acknowledgedAt, CancellationToken cancellationToken)
        {
            ActorId = userId;
            AcknowledgedAt = acknowledgedAt;
            return Task.FromResult(Issue with { AcknowledgedBy = userId, AcknowledgedAt = acknowledgedAt });
        }

        public Task<RecheckValidationIssueResult> RecheckIssueAsync(
            Guid claimId, Guid issueId, Guid userId, DateTimeOffset checkedAt, CancellationToken cancellationToken)
        {
            RecheckActorId = userId;
            RecheckedAt = checkedAt;
            return Task.FromResult(new RecheckValidationIssueResult(issueId, Deleted: false));
        }
    }

    private sealed class TestCurrentUser : ICurrentUser
    {
        public Guid UserId { get; } = Guid.NewGuid();
        public string Role => "handler";
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        private readonly DateTimeOffset _now = new(2026, 12, 7, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => _now;
    }
}
