using ClaimsModule.Application.Abstractions;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ClaimsModule.Tests.Persistence;

public sealed class IdempotencyStoreTests
{
    [Fact]
    public async Task Audit_event_created_in_request_inherits_correlation_id()
    {
        await using var connection = await OpenDatabaseAsync();
        var options = CreateOptions(connection);
        var correlationId = Guid.NewGuid();
        await using var db = new ClaimsDbContext(
            options,
            new TestOrganisationContext(Guid.NewGuid()),
            new TestCorrelationContext(correlationId));
        await db.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
        var claimId = Guid.NewGuid();
        db.Claims.Add(new Claim { Id = claimId, ClaimNumber = "CLM-2026-0000010" });
        var auditLog = new ClaimAuditLog
        {
            Id = Guid.NewGuid(),
            ClaimId = claimId,
            EventType = "CLAIM_CREATED",
            Description = "Claim created"
        };
        db.ClaimAuditLogs.Add(auditLog);

        await db.SaveChangesAsync(TestContext.Current.CancellationToken);

        Assert.Equal(correlationId, auditLog.CorrelationId);
    }

    [Fact]
    public async Task Repeated_request_replays_result_without_repeating_business_or_audit_writes()
    {
        await using var connection = await OpenDatabaseAsync();
        var options = CreateOptions(connection);
        var organisation = new TestOrganisationContext(Guid.NewGuid());
        await using var db = new ClaimsDbContext(options, organisation);
        await db.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
        var store = new EfIdempotencyStore(db);
        var request = new IdempotencyRequest("same-key", "scope-hash", "request-hash");
        var executionCount = 0;

        var first = await store.ExecuteAsync(request, async cancellationToken =>
        {
            executionCount++;
            var claimId = Guid.NewGuid();
            db.Claims.Add(new Claim { Id = claimId, ClaimNumber = "CLM-2026-0000001" });
            db.ClaimAuditLogs.Add(new ClaimAuditLog
            {
                Id = Guid.NewGuid(),
                ClaimId = claimId,
                EventType = "CLAIM_CREATED",
                Description = "Claim created"
            });
            await db.SaveChangesAsync(cancellationToken);
            return new CreateClaimResponse(claimId, "CLM-2026-0000001");
        }, TestContext.Current.CancellationToken);

        var replay = await store.ExecuteAsync(request, _ =>
        {
            executionCount++;
            return Task.FromResult(new CreateClaimResponse(Guid.NewGuid(), "wrong"));
        }, TestContext.Current.CancellationToken);

        Assert.Equal(first, replay);
        Assert.Equal(1, executionCount);
        Assert.Equal(1, await db.Claims.IgnoreQueryFilters().CountAsync(TestContext.Current.CancellationToken));
        Assert.Equal(1, await db.ClaimAuditLogs.IgnoreQueryFilters().CountAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Reusing_key_with_different_payload_returns_conflict_without_running_handler()
    {
        await using var connection = await OpenDatabaseAsync();
        var options = CreateOptions(connection);
        await using var db = new ClaimsDbContext(options, new TestOrganisationContext(Guid.NewGuid()));
        await db.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
        var store = new EfIdempotencyStore(db);
        var request = new IdempotencyRequest("same-key", "scope-hash", "first-payload");
        await store.ExecuteAsync(request, _ => Task.FromResult("first response"), TestContext.Current.CancellationToken);
        var handlerWasCalled = false;

        await Assert.ThrowsAsync<IdempotencyConflictException>(() => store.ExecuteAsync(
            request with { RequestHash = "different-payload" },
            _ =>
            {
                handlerWasCalled = true;
                return Task.FromResult("unexpected");
            },
            TestContext.Current.CancellationToken));

        Assert.False(handlerWasCalled);
    }

    [Fact]
    public async Task Same_key_is_isolated_between_organisations()
    {
        await using var connection = await OpenDatabaseAsync();
        var options = CreateOptions(connection);
        var firstOrganisation = Guid.NewGuid();
        var secondOrganisation = Guid.NewGuid();
        var request = new IdempotencyRequest("same-key", "scope-hash", "request-hash");
        await using (var firstDb = new ClaimsDbContext(options, new TestOrganisationContext(firstOrganisation)))
        {
            await firstDb.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
            var firstStore = new EfIdempotencyStore(firstDb);
            await firstStore.ExecuteAsync(request, _ => Task.FromResult("first organisation"), TestContext.Current.CancellationToken);
        }

        await using var secondDb = new ClaimsDbContext(options, new TestOrganisationContext(secondOrganisation));
        var secondStore = new EfIdempotencyStore(secondDb);
        var secondHandlerCalls = 0;
        var result = await secondStore.ExecuteAsync(request, _ =>
        {
            secondHandlerCalls++;
            return Task.FromResult("second organisation");
        }, TestContext.Current.CancellationToken);

        Assert.Equal("second organisation", result);
        Assert.Equal(1, secondHandlerCalls);
        Assert.Equal(2, await secondDb.IdempotencyRecords.IgnoreQueryFilters()
            .CountAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Failed_handler_rolls_back_business_state_and_idempotency_record()
    {
        await using var connection = await OpenDatabaseAsync();
        var options = CreateOptions(connection);
        await using var db = new ClaimsDbContext(options, new TestOrganisationContext(Guid.NewGuid()));
        await db.Database.EnsureCreatedAsync(TestContext.Current.CancellationToken);
        var store = new EfIdempotencyStore(db);

        await Assert.ThrowsAsync<InvalidOperationException>(() => store.ExecuteAsync<string>(
            new IdempotencyRequest("same-key", "scope-hash", "request-hash"),
            async cancellationToken =>
            {
                db.Claims.Add(new Claim { Id = Guid.NewGuid(), ClaimNumber = "CLM-2026-0000002" });
                await db.SaveChangesAsync(cancellationToken);
                throw new InvalidOperationException("Handler failed.");
            },
            TestContext.Current.CancellationToken));

        Assert.Equal(0, await db.Claims.IgnoreQueryFilters().CountAsync(TestContext.Current.CancellationToken));
        Assert.Equal(0, await db.IdempotencyRecords.IgnoreQueryFilters().CountAsync(TestContext.Current.CancellationToken));
    }

    private static DbContextOptions<ClaimsDbContext> CreateOptions(SqliteConnection connection) =>
        new DbContextOptionsBuilder<ClaimsDbContext>().UseSqlite(connection).Options;

    private static async Task<SqliteConnection> OpenDatabaseAsync()
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync(TestContext.Current.CancellationToken);
        return connection;
    }

    private sealed class TestOrganisationContext(Guid organisationId) : IOrganisationContext
    {
        public Guid OrganisationId { get; } = organisationId;
    }

    private sealed class TestCorrelationContext(Guid correlationId) : ICorrelationContext
    {
        public Guid? CorrelationId { get; } = correlationId;
    }

    private sealed record CreateClaimResponse(Guid Id, string ClaimNumber);
}
