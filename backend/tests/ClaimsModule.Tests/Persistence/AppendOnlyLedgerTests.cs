using ClaimsModule.Application.Abstractions;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Persistence;
using Microsoft.EntityFrameworkCore;
using Xunit;

namespace ClaimsModule.Tests.Persistence;

public sealed class AppendOnlyLedgerTests
{
    [Fact]
    public void Audit_log_cannot_be_updated_or_deleted()
    {
        using var context = CreateContext();
        var auditLog = new ClaimAuditLog
        {
            ClaimId = Guid.NewGuid(),
            EventType = "CLAIM_CREATED",
            Description = "Claim created."
        };
        context.ClaimAuditLogs.Add(auditLog);
        context.SaveChanges();

        auditLog.Description = "Modified.";
        Assert.Throws<InvalidOperationException>(() => context.SaveChanges());

        context.ChangeTracker.Clear();
        context.ClaimAuditLogs.Remove(auditLog);
        Assert.Throws<InvalidOperationException>(() => context.SaveChanges());
    }

    [Fact]
    public void Reserve_history_cannot_be_updated_or_deleted()
    {
        using var context = CreateContext();
        var reserveHistory = new ReserveHistory
        {
            ReserveTransactionId = Guid.NewGuid(),
            ClaimId = Guid.NewGuid(),
            ReserveComponentId = Guid.NewGuid(),
            ChangeSequence = 1,
            Amount = 100m,
            NewAmount = 100m,
            ChangeReason = "Initial estimate.",
            ChangedBy = Guid.NewGuid(),
            Status = "Approved",
            IdempotencyKey = "Reserve:test:Change:1"
        };
        context.ReserveHistoryEntries.Add(reserveHistory);
        context.SaveChanges();

        reserveHistory.ChangeReason = "Modified.";
        Assert.Throws<InvalidOperationException>(() => context.SaveChanges());

        context.ChangeTracker.Clear();
        context.ReserveHistoryEntries.Remove(reserveHistory);
        Assert.Throws<InvalidOperationException>(() => context.SaveChanges());
    }

    private static ClaimsDbContext CreateContext()
    {
        var options = new DbContextOptionsBuilder<ClaimsDbContext>()
            .UseInMemoryDatabase(Guid.NewGuid().ToString())
            .Options;
        return new ClaimsDbContext(options, new TestOrganisationContext());
    }

    private sealed class TestOrganisationContext : IOrganisationContext
    {
        public Guid OrganisationId { get; } = Guid.NewGuid();
    }
}
