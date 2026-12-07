using ClaimsModule.Application.Abstractions;
using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Policy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace ClaimsModule.Persistence;

public sealed class ClaimsDbContext(
    DbContextOptions<ClaimsDbContext> options,
    IOrganisationContext organisationContext,
    ICorrelationContext? correlationContext = null,
    TimeProvider? timeProvider = null) : DbContext(options)
{
    public Guid CurrentOrganisationId => organisationContext.OrganisationId;

    public DbSet<Claim> Claims => Set<Claim>();
    public DbSet<LossEvent> LossEvents => Set<LossEvent>();
    public DbSet<ClaimParty> ClaimParties => Set<ClaimParty>();
    public DbSet<ClaimRiskObject> ClaimRiskObjects => Set<ClaimRiskObject>();
    public DbSet<ClaimValidationIssue> ClaimValidationIssues => Set<ClaimValidationIssue>();
    public DbSet<ClaimStatusTransition> ClaimStatusTransitions => Set<ClaimStatusTransition>();
    public DbSet<ClaimReserveComponent> ClaimReserveComponents => Set<ClaimReserveComponent>();
    public DbSet<ReserveHistory> ReserveHistoryEntries => Set<ReserveHistory>();
    public DbSet<ReservePostingProjection> ReservePostingProjections => Set<ReservePostingProjection>();
    public DbSet<ReservePostingOutboxItem> ReservePostingOutboxItems => Set<ReservePostingOutboxItem>();
    public DbSet<ClaimSlaBreachState> ClaimSlaBreachStates => Set<ClaimSlaBreachState>();
    public DbSet<ClaimDocument> ClaimDocuments => Set<ClaimDocument>();
    public DbSet<ClaimAuditLog> ClaimAuditLogs => Set<ClaimAuditLog>();
    public DbSet<CauseOfLossCode> CauseOfLossCodes => Set<CauseOfLossCode>();
    public DbSet<Policy> Policies => Set<Policy>();
    public DbSet<PolicyCoverage> PolicyCoverages => Set<PolicyCoverage>();
    public DbSet<ClaimNumberCounter> ClaimNumberCounters => Set<ClaimNumberCounter>();
    public DbSet<IdempotencyRecord> IdempotencyRecords => Set<IdempotencyRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(ClaimsDbContext).Assembly);

        modelBuilder.Entity<Claim>().HasQueryFilter(entity =>
            entity.OrganisationId == CurrentOrganisationId && !entity.IsDeleted);
        modelBuilder.Entity<LossEvent>().HasQueryFilter(entity =>
            entity.OrganisationId == CurrentOrganisationId && !entity.IsDeleted);
        modelBuilder.Entity<ClaimParty>().HasQueryFilter(entity =>
            entity.OrganisationId == CurrentOrganisationId && !entity.IsDeleted);
        modelBuilder.Entity<ClaimRiskObject>().HasQueryFilter(entity =>
            entity.OrganisationId == CurrentOrganisationId && !entity.IsDeleted);
        modelBuilder.Entity<ClaimValidationIssue>().HasQueryFilter(entity =>
            entity.OrganisationId == CurrentOrganisationId && !entity.IsDeleted);
        modelBuilder.Entity<ClaimStatusTransition>().HasQueryFilter(entity =>
            entity.OrganisationId == CurrentOrganisationId && !entity.IsDeleted);
        modelBuilder.Entity<ClaimReserveComponent>().HasQueryFilter(entity =>
            entity.OrganisationId == CurrentOrganisationId && !entity.IsDeleted);
        modelBuilder.Entity<ClaimNumberCounter>().HasQueryFilter(entity =>
            entity.OrganisationId == CurrentOrganisationId);
        modelBuilder.Entity<ClaimDocument>().HasQueryFilter(entity =>
            entity.OrganisationId == CurrentOrganisationId && !entity.IsDeleted);
        modelBuilder.Entity<CauseOfLossCode>().HasQueryFilter(entity =>
            entity.OrganisationId == CurrentOrganisationId && !entity.IsDeleted);
        modelBuilder.Entity<Policy>().HasQueryFilter(entity =>
            entity.OrganisationId == CurrentOrganisationId && !entity.IsDeleted);
        modelBuilder.Entity<PolicyCoverage>().HasQueryFilter(entity =>
            entity.OrganisationId == CurrentOrganisationId && !entity.IsDeleted);

        // Append-only ledgers are tenant-scoped but are never soft deleted.
        modelBuilder.Entity<ReserveHistory>().HasQueryFilter(entity =>
            entity.OrganisationId == CurrentOrganisationId);
        modelBuilder.Entity<ClaimAuditLog>().HasQueryFilter(entity =>
            entity.OrganisationId == CurrentOrganisationId);
        modelBuilder.Entity<ReservePostingProjection>().HasQueryFilter(entity =>
            entity.OrganisationId == CurrentOrganisationId);
        modelBuilder.Entity<ReservePostingOutboxItem>().HasQueryFilter(entity =>
            entity.OrganisationId == CurrentOrganisationId);
        modelBuilder.Entity<ClaimSlaBreachState>().HasQueryFilter(entity =>
            entity.OrganisationId == CurrentOrganisationId);
        modelBuilder.Entity<IdempotencyRecord>().HasQueryFilter(entity =>
            entity.OrganisationId == CurrentOrganisationId);

        if (string.Equals(Database.ProviderName, "Microsoft.EntityFrameworkCore.Sqlite", StringComparison.Ordinal))
        {
            ConfigureSqliteTestCompatibility(modelBuilder);
        }

        base.OnModelCreating(modelBuilder);
    }

    private static void ConfigureSqliteTestCompatibility(ModelBuilder modelBuilder)
    {
        // SQLite is used only for database-independent transaction tests; production remains SQL Server.
        foreach (var property in modelBuilder.Model.GetEntityTypes().SelectMany(entity => entity.GetProperties()))
        {
            if (property.GetColumnType() == "nvarchar(max)" || property.GetColumnType() == "datetimeoffset(7)")
            {
                property.SetColumnType("TEXT");
            }

            if (property.GetDefaultValueSql() == "NEWSEQUENTIALID()")
            {
                property.SetDefaultValueSql(null);
            }

            if (property.ClrType == typeof(byte[]) && property.IsConcurrencyToken)
            {
                property.IsConcurrencyToken = false;
                property.ValueGenerated = Microsoft.EntityFrameworkCore.Metadata.ValueGenerated.Never;
                property.SetDefaultValue(Array.Empty<byte>());
            }
        }
    }

    public override int SaveChanges()
    {
        ApplyAuditAndDeletionRules();
        return base.SaveChanges();
    }

    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ApplyAuditAndDeletionRules();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
    {
        ApplyAuditAndDeletionRules();
        return base.SaveChangesAsync(cancellationToken);
    }

    public override Task<int> SaveChangesAsync(
        bool acceptAllChangesOnSuccess,
        CancellationToken cancellationToken = default)
    {
        ApplyAuditAndDeletionRules();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void ApplyAuditAndDeletionRules()
    {
        var now = timeProvider?.GetUtcNow() ?? DateTimeOffset.UtcNow;
        foreach (EntityEntry entry in ChangeTracker.Entries())
        {
            if ((entry.Entity is ReserveHistory or ClaimAuditLog or IdempotencyRecord) &&
                (entry.State is EntityState.Modified or EntityState.Deleted))
            {
                throw new InvalidOperationException("Append-only ledger records cannot be updated or deleted.");
            }

            if (entry.State == EntityState.Deleted)
            {
                if (entry.Entity is not SoftDeletableEntity softDeletable)
                {
                    throw new InvalidOperationException("Physical deletion is not allowed for this entity.");
                }

                entry.State = EntityState.Modified;
                softDeletable.IsDeleted = true;
                softDeletable.DeletedAt = now;
            }

            if (entry.Entity is AuditableEntity auditableEntity)
            {
                if (entry.State == EntityState.Added)
                {
                    auditableEntity.OrganisationId = CurrentOrganisationId;
                    auditableEntity.CreatedAt = now;
                }
                else if (entry.State == EntityState.Modified)
                {
                    auditableEntity.UpdatedAt = now;
                }
            }

            if (entry.Entity is ClaimAuditLog auditLog && entry.State == EntityState.Added)
            {
                auditLog.CorrelationId = correlationContext?.CorrelationId ?? auditLog.CorrelationId;
            }
        }
    }
}
