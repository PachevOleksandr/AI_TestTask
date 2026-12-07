namespace ClaimsModule.Application.Abstractions;

public sealed record ReservePostingOutboxMessage(
    Guid OutboxId,
    Guid OrganisationId,
    Guid ReserveHistoryId,
    Guid ReserveId,
    Guid ClaimId,
    int ChangeSequence,
    string IdempotencyKey,
    int DispatchAttempts);

public interface IReservePostingOutboxStore
{
    Task<IReadOnlyList<ReservePostingOutboxMessage>> GetReadyAsync(
        DateTimeOffset now, int limit, CancellationToken cancellationToken);
    Task MarkEnqueuedAsync(
        Guid outboxId, string hangfireJobId, DateTimeOffset now, CancellationToken cancellationToken);
    Task MarkFailedAsync(
        Guid outboxId, string errorCode, DateTimeOffset nextAttemptAt, DateTimeOffset now,
        CancellationToken cancellationToken);
    Task RetryFailedPostingAsync(
        Guid claimId, Guid reserveId, Guid actorId, DateTimeOffset now, CancellationToken cancellationToken);
}

public interface IReservePostingJobQueue
{
    Task<string> EnqueueAsync(
        Guid organisationId, Guid reserveId, Guid reserveHistoryId, Guid claimId, string idempotencyKey,
        CancellationToken cancellationToken);
}

public interface IReservePostingJobHandler
{
    Task HandleAsync(
        Guid organisationId, Guid reserveId, Guid reserveHistoryId, Guid claimId, string idempotencyKey,
        string hangfireJobId,
        CancellationToken cancellationToken);
}

public interface IReservePostingFailureHandler
{
    Task MarkFinalFailureAsync(
        Guid organisationId, Guid reserveId, Guid reserveHistoryId, Guid claimId, string idempotencyKey,
        string hangfireJobId, string failureDetails, CancellationToken cancellationToken);
}

public interface ISlaMonitoringJobHandler
{
    Task ScanAsync(CancellationToken cancellationToken);
}
