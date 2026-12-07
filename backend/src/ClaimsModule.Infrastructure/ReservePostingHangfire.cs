using System.Linq.Expressions;
using ClaimsModule.Application.Abstractions;
using Hangfire;
using Hangfire.Common;
using Hangfire.States;
using Hangfire.SqlServer;
using Hangfire.Server;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace ClaimsModule.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddReservePostingHangfire(
        this IServiceCollection services, string connectionString)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(connectionString);

        services.AddHangfire(configuration => configuration
            .SetDataCompatibilityLevel(CompatibilityLevel.Version_180)
            .UseSimpleAssemblyNameTypeSerializer()
            .UseRecommendedSerializerSettings()
            .UseSqlServerStorage(connectionString, new SqlServerStorageOptions
            {
                SchemaName = "Hangfire",
                PrepareSchemaIfNecessary = true
            }));
        services.AddHangfireServer(options => options.Queues = ["default", ReservePostingJob.QueueName]);
        services.AddSingleton<IReservePostingJobQueue, HangfireReservePostingJobQueue>();
        services.AddScoped<ReservePostingOutboxDispatcher>();
        services.AddScoped<SlaMonitoringJob>();
        services.AddHostedService<ReservePostingOutboxBackgroundService>();
        return services;
    }
}

public sealed class HangfireReservePostingJobQueue(IBackgroundJobClient backgroundJobClient)
    : IReservePostingJobQueue
{
    public Task<string> EnqueueAsync(
        Guid organisationId, Guid reserveId, Guid reserveHistoryId, Guid claimId, string idempotencyKey,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Expression<Func<ReservePostingJob, Task>> jobExpression = job =>
            job.ExecuteAsync(organisationId, reserveId, reserveHistoryId, claimId, idempotencyKey,
                null!, CancellationToken.None);
        var jobId = backgroundJobClient.Create(
            Job.FromExpression(jobExpression), new EnqueuedState(ReservePostingJob.QueueName));
        return jobId is null
            ? Task.FromException<string>(new InvalidOperationException("Hangfire did not return a job ID."))
            : Task.FromResult(jobId);
    }
}

public sealed class ReservePostingJob(
    IReservePostingJobHandler handler,
    IReservePostingFailureHandler failureHandler)
{
    public const string QueueName = "reserve-posting";
    public const int MaxRetryAttempts = 10;

    [AutomaticRetry(Attempts = MaxRetryAttempts, OnAttemptsExceeded = AttemptsExceededAction.Fail)]
    public Task ExecuteAsync(
        Guid organisationId, Guid reserveId, Guid reserveHistoryId, Guid claimId, string idempotencyKey,
        PerformContext context, CancellationToken cancellationToken) => ExecuteCoreAsync(
            organisationId, reserveId, reserveHistoryId, claimId, idempotencyKey, context, cancellationToken);

    private async Task ExecuteCoreAsync(
        Guid organisationId, Guid reserveId, Guid reserveHistoryId, Guid claimId, string idempotencyKey,
        PerformContext context, CancellationToken cancellationToken)
    {
        try
        {
            await handler.HandleAsync(organisationId, reserveId, reserveHistoryId, claimId,
                idempotencyKey, context.BackgroundJob.Id, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException &&
                                          context.GetJobParameter<int>("RetryCount") >= MaxRetryAttempts)
        {
            var failureDetails = $"{exception.GetType().Name}: {exception.Message}";
            await failureHandler.MarkFinalFailureAsync(
                organisationId, reserveId, reserveHistoryId, claimId, idempotencyKey,
                context.BackgroundJob.Id, failureDetails[..Math.Min(failureDetails.Length, 4000)], cancellationToken);
            throw;
        }
    }
}

public sealed class SlaMonitoringJob(ISlaMonitoringJobHandler handler)
{
    public const string RecurringJobId = "claims-sla-monitor";

    [AutomaticRetry(Attempts = ReservePostingJob.MaxRetryAttempts, OnAttemptsExceeded = AttemptsExceededAction.Fail)]
    public Task ExecuteAsync(CancellationToken cancellationToken) => handler.ScanAsync(cancellationToken);
}

public sealed class ReservePostingOutboxDispatcher(
    IReservePostingOutboxStore outboxStore,
    IReservePostingJobQueue jobQueue,
    TimeProvider timeProvider,
    ILogger<ReservePostingOutboxDispatcher> logger)
{
    private const int BatchSize = 25;

    public async Task DispatchPendingAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var messages = await outboxStore.GetReadyAsync(now, BatchSize, cancellationToken);
        foreach (var message in messages)
        {
            cancellationToken.ThrowIfCancellationRequested();
            try
            {
                var jobId = await jobQueue.EnqueueAsync(
                    message.OrganisationId, message.ReserveId, message.ReserveHistoryId, message.ClaimId,
                    message.IdempotencyKey, cancellationToken);
                await outboxStore.MarkEnqueuedAsync(message.OutboxId, jobId, timeProvider.GetUtcNow(), cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                var failedAt = timeProvider.GetUtcNow();
                var nextAttemptAt = failedAt.Add(Backoff(message.DispatchAttempts));
                await outboxStore.MarkFailedAsync(
                    message.OutboxId, exception.GetType().Name, nextAttemptAt, failedAt, cancellationToken);
                logger.LogWarning(
                    "Reserve posting outbox dispatch failed for {OutboxId} with {ErrorCode}; retry scheduled at {NextAttemptAt}.",
                    message.OutboxId, exception.GetType().Name, nextAttemptAt);
            }
        }
    }

    private static TimeSpan Backoff(int attempts)
    {
        var seconds = Math.Min(300, 5 * Math.Pow(2, Math.Min(attempts, 6)));
        return TimeSpan.FromSeconds(seconds);
    }
}

internal sealed class ReservePostingOutboxBackgroundService(
    IServiceScopeFactory scopeFactory,
    ILogger<ReservePostingOutboxBackgroundService> logger) : BackgroundService
{
    private static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var dispatcher = scope.ServiceProvider.GetRequiredService<ReservePostingOutboxDispatcher>();
                await dispatcher.DispatchPendingAsync(stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception exception)
            {
                logger.LogError("Reserve posting outbox polling failed with {ErrorCode}.", exception.GetType().Name);
            }

            await Task.Delay(PollInterval, stoppingToken);
        }
    }
}
