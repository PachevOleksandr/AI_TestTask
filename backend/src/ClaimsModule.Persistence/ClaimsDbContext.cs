using ClaimsModule.Application.Abstractions;
using ClaimsModule.Domain.Common;
using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Policy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;

namespace ClaimsModule.Persistence;

public sealed class ClaimsDbContext(
    DbContextOptions<ClaimsDbContext> options,
    IOrganisationContext organisationContext) : DbContext(options)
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
    public DbSet<ClaimDocument> ClaimDocuments => Set<ClaimDocument>();
    public DbSet<ClaimAuditLog> ClaimAuditLogs => Set<ClaimAuditLog>();
    public DbSet<CauseOfLossCode> CauseOfLossCodes => Set<CauseOfLossCode>();
    public DbSet<Policy> Policies => Set<Policy>();
    public DbSet<PolicyCoverage> PolicyCoverages => Set<PolicyCoverage>();
    public DbSet<ClaimNumberCounter> ClaimNumberCounters => Set<ClaimNumberCounter>();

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

        base.OnModelCreating(modelBuilder);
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
        var now = DateTimeOffset.UtcNow;
        foreach (EntityEntry entry in ChangeTracker.Entries())
        {
            if ((entry.Entity is ReserveHistory or ClaimAuditLog) &&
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
        }
    }
}
