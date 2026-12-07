using ClaimsModule.Application.Abstractions;
using ClaimsModule.Infrastructure;
using ClaimsModule.Persistence.Configurations;
using Hangfire;
using Hangfire.Common;
using Hangfire.States;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace ClaimsModule.Tests.Infrastructure;

public sealed class ReservePostingOutboxDispatcherTests
{
    [Fact]
    public async Task Dispatcher_enqueues_stable_ids_and_retries_failed_outbox_items()
    {
        var first = new ReservePostingOutboxMessage(
            Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 2,
            "Reserve:transaction-1:Change:2", 0);
        var second = first with { OutboxId = Guid.NewGuid(), IdempotencyKey = "Reserve:transaction-2:Change:1" };
        var store = new RecordingOutboxStore([first, second]);
        var queue = new RecordingQueue();
        var now = DateTimeOffset.Parse("2026-12-07T10:00:00Z");
        var dispatcher = new ReservePostingOutboxDispatcher(
            store, queue, new FixedTimeProvider(now), NullLogger<ReservePostingOutboxDispatcher>.Instance);

        await dispatcher.DispatchPendingAsync(TestContext.Current.CancellationToken);

        Assert.Equal([first.ReserveId, second.ReserveId], queue.ReserveIds);
        Assert.Equal([first.ReserveHistoryId, second.ReserveHistoryId], queue.ReserveHistoryIds);
        Assert.Equal([first.ClaimId, second.ClaimId], queue.ClaimIds);
        Assert.Equal([first.IdempotencyKey, second.IdempotencyKey], queue.IdempotencyKeys);
        Assert.Equal("job-1", store.Enqueued.Single().JobId);
        Assert.Equal("InvalidOperationException", store.Failed.Single().ErrorCode);
        Assert.True(store.Failed.Single().NextAttemptAt > now);
    }

    [Fact]
    public async Task Hangfire_queue_persists_the_reserve_job_arguments_in_the_dedicated_queue()
    {
        var client = new RecordingBackgroundJobClient();
        var queue = new HangfireReservePostingJobQueue(client);
        var historyId = Guid.NewGuid();
        var organisationId = Guid.NewGuid();
        var reserveId = Guid.NewGuid();
        var claimId = Guid.NewGuid();
        const string idempotencyKey = "Reserve:transaction-1:Change:3";

        var jobId = await queue.EnqueueAsync(organisationId, reserveId, historyId, claimId, idempotencyKey,
            TestContext.Current.CancellationToken);

        Assert.Equal("hangfire-job-1", jobId);
        Assert.Equal(ReservePostingJob.QueueName, Assert.IsType<EnqueuedState>(client.State).Queue);
        Assert.Equal(typeof(ReservePostingJob), client.Job!.Type);
        Assert.Equal(organisationId, client.Job.Args[0]);
        Assert.Equal(reserveId, client.Job.Args[1]);
        Assert.Equal(historyId, client.Job.Args[2]);
        Assert.Equal(claimId, client.Job.Args[3]);
        Assert.Equal(idempotencyKey, client.Job.Args[4]);
        Assert.Null(client.Job.Args[5]);
    }

    private sealed class RecordingOutboxStore(IReadOnlyList<ReservePostingOutboxMessage> ready)
        : IReservePostingOutboxStore
    {
        public List<(Guid OutboxId, string JobId)> Enqueued { get; } = [];
        public List<(Guid OutboxId, string ErrorCode, DateTimeOffset NextAttemptAt)> Failed { get; } = [];

        public Task<IReadOnlyList<ReservePostingOutboxMessage>> GetReadyAsync(
            DateTimeOffset now, int limit, CancellationToken cancellationToken) => Task.FromResult(ready);

        public Task MarkEnqueuedAsync(
            Guid outboxId, string hangfireJobId, DateTimeOffset now, CancellationToken cancellationToken)
        {
            Enqueued.Add((outboxId, hangfireJobId));
            return Task.CompletedTask;
        }

        public Task MarkFailedAsync(
            Guid outboxId, string errorCode, DateTimeOffset nextAttemptAt, DateTimeOffset now,
            CancellationToken cancellationToken)
        {
            Failed.Add((outboxId, errorCode, nextAttemptAt));
            return Task.CompletedTask;
        }

        public Task RetryFailedPostingAsync(
            Guid claimId, Guid reserveId, Guid actorId, DateTimeOffset now, CancellationToken cancellationToken) =>
            Task.CompletedTask;
    }

    private sealed class RecordingQueue : IReservePostingJobQueue
    {
        public List<Guid> ReserveHistoryIds { get; } = [];
        public List<Guid> ReserveIds { get; } = [];
        public List<Guid> ClaimIds { get; } = [];
        public List<string> IdempotencyKeys { get; } = [];

        public Task<string> EnqueueAsync(
            Guid organisationId, Guid reserveId, Guid reserveHistoryId, Guid claimId, string idempotencyKey,
            CancellationToken cancellationToken)
        {
            ReserveIds.Add(reserveId);
            ReserveHistoryIds.Add(reserveHistoryId);
            ClaimIds.Add(claimId);
            IdempotencyKeys.Add(idempotencyKey);
            if (idempotencyKey == "Reserve:transaction-2:Change:1")
            {
                throw new InvalidOperationException("synthetic queue error");
            }

            return Task.FromResult("job-1");
        }
    }

    private sealed class RecordingBackgroundJobClient : IBackgroundJobClient
    {
        public Job? Job { get; private set; }
        public IState? State { get; private set; }

        public string Create(Job job, IState state)
        {
            Job = job;
            State = state;
            return "hangfire-job-1";
        }

        public bool ChangeState(string jobId, IState state, string? expectedState) => true;
    }

    private sealed class FixedTimeProvider(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }
}
