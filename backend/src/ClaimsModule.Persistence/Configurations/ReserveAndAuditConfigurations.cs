using ClaimsModule.Domain.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClaimsModule.Persistence.Configurations;

public sealed class ClaimReserveComponentConfiguration : SoftDeletableEntityConfiguration<ClaimReserveComponent>
{
    public override void Configure(EntityTypeBuilder<ClaimReserveComponent> builder)
    {
        base.Configure(builder);
        builder.ToTable("ClaimReserveComponents");
        builder.Property(entity => entity.ComponentType).HasMaxLength(50).IsRequired();
        builder.Property(entity => entity.CurrentAmount).HasPrecision(19, 4).IsRequired();
        builder.Property(entity => entity.RowVersion).IsRowVersion();
        builder.HasIndex(entity => new { entity.OrganisationId, entity.ClaimId, entity.ComponentType }).IsUnique();
        builder.HasMany(entity => entity.History)
            .WithOne(history => history.ReserveComponent)
            .HasForeignKey(history => history.ReserveComponentId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ReserveHistoryConfiguration : AppendOnlyEntityConfiguration<ReserveHistory>
{
    public override void Configure(EntityTypeBuilder<ReserveHistory> builder)
    {
        base.Configure(builder);
        builder.ToTable("ReserveHistory");
        builder.Property(entity => entity.Amount).HasPrecision(19, 4).IsRequired();
        builder.Property(entity => entity.ReserveTransactionId).IsRequired();
        builder.Property(entity => entity.PreviousAmount).HasPrecision(19, 4).IsRequired();
        builder.Property(entity => entity.NewAmount).HasPrecision(19, 4).IsRequired();
        builder.Property(entity => entity.ChangeReason).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(entity => entity.Status).HasMaxLength(50).IsRequired();
        builder.Property(entity => entity.RejectionReason).HasColumnType("nvarchar(max)");
        builder.Property(entity => entity.PostingStatus).HasMaxLength(50).IsRequired();
        builder.Property(entity => entity.PostingJobId).HasMaxLength(100);
        builder.Property(entity => entity.IdempotencyKey).HasMaxLength(255).IsRequired();
        builder.HasIndex(entity => entity.IdempotencyKey).IsUnique();
        builder.HasIndex(entity => new { entity.OrganisationId, entity.ReserveComponentId, entity.ChangeSequence }).IsUnique();
        builder.HasIndex(entity => new { entity.OrganisationId, entity.ReserveTransactionId, entity.ChangeSequence }).IsUnique();
        builder.HasIndex(entity => new { entity.OrganisationId, entity.ClaimId, entity.CreatedAt });
        builder.HasOne(entity => entity.Claim)
            .WithMany()
            .HasForeignKey(entity => entity.ClaimId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ClaimAuditLogConfiguration : AppendOnlyEntityConfiguration<ClaimAuditLog>
{
    public override void Configure(EntityTypeBuilder<ClaimAuditLog> builder)
    {
        base.Configure(builder);
        builder.ToTable("ClaimAuditLog");
        builder.Property(entity => entity.EventType).HasMaxLength(50).IsRequired();
        builder.Property(entity => entity.OldValues).HasColumnType("nvarchar(max)");
        builder.Property(entity => entity.NewValues).HasColumnType("nvarchar(max)");
        builder.Property(entity => entity.Description).HasColumnType("nvarchar(max)").IsRequired();
        builder.HasIndex(entity => new { entity.OrganisationId, entity.ClaimId, entity.CreatedAt });
        builder.HasOne(entity => entity.Claim)
            .WithMany()
            .HasForeignKey(entity => entity.ClaimId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ClaimNumberCounterConfiguration : AuditableEntityConfiguration<ClaimNumberCounter>
{
    public override void Configure(EntityTypeBuilder<ClaimNumberCounter> builder)
    {
        base.Configure(builder);
        builder.ToTable("ClaimNumberCounters");
        builder.Property(entity => entity.ClaimYear).IsRequired();
        builder.Property(entity => entity.LastSequence).IsRequired();
        builder.HasIndex(entity => new { entity.OrganisationId, entity.ClaimYear }).IsUnique();
        builder.HasData(ReferenceSeedData.Counter2026);
    }
}

public sealed class ReservePostingProjectionConfiguration : AuditableEntityConfiguration<ReservePostingProjection>
{
    public override void Configure(EntityTypeBuilder<ReservePostingProjection> builder)
    {
        base.Configure(builder);
        builder.ToTable("ReservePostingProjections");
        builder.Property(entity => entity.PostingStatus).HasMaxLength(50).IsRequired();
        builder.Property(entity => entity.PostingJobId).HasMaxLength(100);
        builder.Property(entity => entity.DebitAccount).HasMaxLength(255);
        builder.Property(entity => entity.CreditAccount).HasMaxLength(255);
        builder.Property(entity => entity.PostedAmount).HasPrecision(19, 4);
        builder.Property(entity => entity.FailureDetails).HasColumnType("nvarchar(max)");
        builder.Property(entity => entity.CompletedAt).HasColumnType("datetimeoffset(7)");
        builder.Property(entity => entity.RowVersion).IsRowVersion();
        builder.HasIndex(entity => new { entity.OrganisationId, entity.PostingStatus });
        builder.HasOne<ReserveHistory>()
            .WithOne()
            .HasForeignKey<ReservePostingProjection>(entity => entity.ReserveHistoryId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ClaimSlaBreachStateConfiguration : AuditableEntityConfiguration<ClaimSlaBreachState>
{
    public override void Configure(EntityTypeBuilder<ClaimSlaBreachState> builder)
    {
        base.Configure(builder);
        builder.ToTable("ClaimSlaBreachStates");
        builder.Property(entity => entity.LastBreachAt).HasColumnType("datetimeoffset(7)").IsRequired();
        builder.Property(entity => entity.RowVersion).IsRowVersion();
        builder.HasIndex(entity => new { entity.OrganisationId, entity.ClaimId }).IsUnique();
        builder.HasOne<Claim>()
            .WithMany()
            .HasForeignKey(entity => entity.ClaimId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ReservePostingOutboxItemConfiguration : AuditableEntityConfiguration<ReservePostingOutboxItem>
{
    public override void Configure(EntityTypeBuilder<ReservePostingOutboxItem> builder)
    {
        base.Configure(builder);
        builder.ToTable("ReservePostingOutbox");
        builder.Property(entity => entity.IdempotencyKey).HasMaxLength(255).IsRequired();
        builder.Property(entity => entity.HangfireJobId).HasMaxLength(100);
        builder.Property(entity => entity.LastError).HasMaxLength(255);
        builder.Property(entity => entity.LastAttemptAt).HasColumnType("datetimeoffset(7)");
        builder.Property(entity => entity.NextAttemptAt).HasColumnType("datetimeoffset(7)");
        builder.Property(entity => entity.DispatchedAt).HasColumnType("datetimeoffset(7)");
        builder.HasIndex(entity => new { entity.OrganisationId, entity.IdempotencyKey }).IsUnique();
        builder.HasIndex(entity => new { entity.DispatchedAt, entity.NextAttemptAt, entity.CreatedAt });
        builder.HasOne<ReserveHistory>()
            .WithMany()
            .HasForeignKey(entity => entity.ReserveHistoryId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}
