using ClaimsModule.Domain.Claims;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClaimsModule.Persistence.Configurations;

public sealed class ClaimConfiguration : SoftDeletableEntityConfiguration<Claim>
{
    public override void Configure(EntityTypeBuilder<Claim> builder)
    {
        base.Configure(builder);

        builder.ToTable("Claims");
        builder.Property(entity => entity.ClaimNumber).HasMaxLength(50).IsRequired();
        builder.Property(entity => entity.Status).HasMaxLength(50).IsRequired();
        builder.Property(entity => entity.ReserveOverrideReason).HasColumnType("nvarchar(max)");
        builder.Property(entity => entity.RowVersion).IsRowVersion();
        builder.HasIndex(entity => new { entity.OrganisationId, entity.ClaimNumber }).IsUnique();
        builder.HasIndex(entity => new { entity.OrganisationId, entity.Status, entity.CreatedAt });
        builder.HasIndex(entity => new { entity.OrganisationId, entity.PolicyId });
        builder.HasIndex(entity => new { entity.OrganisationId, entity.AssignedHandlerId });
        builder.HasOne(entity => entity.Policy)
            .WithMany()
            .HasForeignKey(entity => entity.PolicyId)
            .OnDelete(DeleteBehavior.SetNull);
        builder.HasOne(entity => entity.LossEvent)
            .WithOne(lossEvent => lossEvent.Claim)
            .HasForeignKey<LossEvent>(lossEvent => lossEvent.ClaimId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(entity => entity.Parties)
            .WithOne(party => party.Claim)
            .HasForeignKey(party => party.ClaimId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(entity => entity.RiskObjects)
            .WithOne(riskObject => riskObject.Claim)
            .HasForeignKey(riskObject => riskObject.ClaimId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(entity => entity.ValidationIssues)
            .WithOne(issue => issue.Claim)
            .HasForeignKey(issue => issue.ClaimId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(entity => entity.ReserveComponents)
            .WithOne(component => component.Claim)
            .HasForeignKey(component => component.ClaimId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasMany(entity => entity.Documents)
            .WithOne(document => document.Claim)
            .HasForeignKey(document => document.ClaimId)
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class LossEventConfiguration : SoftDeletableEntityConfiguration<LossEvent>
{
    public override void Configure(EntityTypeBuilder<LossEvent> builder)
    {
        base.Configure(builder);
        builder.ToTable("LossEvents");
        builder.HasIndex(entity => entity.ClaimId).IsUnique();
        builder.Property(entity => entity.Description).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(entity => entity.CauseOfLossCode).HasMaxLength(50).IsRequired();
        builder.Property(entity => entity.LossLocation).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(entity => entity.EstimatedLossAmount).HasPrecision(19, 4);
        builder.HasIndex(entity => new { entity.OrganisationId, entity.LossDate });
        builder.HasIndex(entity => new { entity.OrganisationId, entity.CauseOfLossCode });
        builder.HasOne<CauseOfLossCode>()
            .WithMany()
            .HasForeignKey(entity => new { entity.OrganisationId, entity.CauseOfLossCode })
            .HasPrincipalKey(causeOfLossCode => new { causeOfLossCode.OrganisationId, causeOfLossCode.Code })
            .OnDelete(DeleteBehavior.Restrict);
    }
}

public sealed class ClaimPartyConfiguration : SoftDeletableEntityConfiguration<ClaimParty>
{
    public override void Configure(EntityTypeBuilder<ClaimParty> builder)
    {
        base.Configure(builder);
        builder.ToTable("ClaimParties");
        builder.Property(entity => entity.Role).HasMaxLength(50).IsRequired();
        builder.Property(entity => entity.PartyType).HasMaxLength(50).IsRequired();
        builder.Property(entity => entity.FirstName).HasMaxLength(255).IsRequired();
        builder.Property(entity => entity.LastName).HasMaxLength(255).IsRequired();
        builder.Property(entity => entity.CompanyName).HasMaxLength(255);
        builder.Property(entity => entity.Email).HasMaxLength(255);
        builder.Property(entity => entity.Phone).HasMaxLength(50);
        builder.HasIndex(entity => new { entity.OrganisationId, entity.ClaimId });
    }
}

public sealed class ClaimRiskObjectConfiguration : SoftDeletableEntityConfiguration<ClaimRiskObject>
{
    public override void Configure(EntityTypeBuilder<ClaimRiskObject> builder)
    {
        base.Configure(builder);
        builder.ToTable("ClaimRiskObjects");
        builder.Property(entity => entity.AssetType).HasMaxLength(50).IsRequired();
        builder.Property(entity => entity.Description).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(entity => entity.AssetReference).HasMaxLength(255);
        builder.HasIndex(entity => new { entity.OrganisationId, entity.ClaimId });
    }
}

public sealed class ClaimValidationIssueConfiguration : SoftDeletableEntityConfiguration<ClaimValidationIssue>
{
    public override void Configure(EntityTypeBuilder<ClaimValidationIssue> builder)
    {
        base.Configure(builder);
        builder.ToTable("ClaimValidationIssues");
        builder.Property(entity => entity.Code).HasMaxLength(50).IsRequired();
        builder.Property(entity => entity.Severity).HasMaxLength(50).IsRequired();
        builder.Property(entity => entity.Message).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(entity => entity.ResolvedAt).HasColumnType("datetimeoffset(7)");
        builder.Property(entity => entity.AcknowledgedAt).HasColumnType("datetimeoffset(7)");
        builder.HasIndex(entity => new { entity.OrganisationId, entity.ClaimId, entity.IsResolved });
    }
}

public sealed class ClaimStatusTransitionConfiguration : SoftDeletableEntityConfiguration<ClaimStatusTransition>
{
    public override void Configure(EntityTypeBuilder<ClaimStatusTransition> builder)
    {
        base.Configure(builder);
        builder.ToTable("ClaimStatusTransitions");
        builder.Property(entity => entity.FromStatus).HasMaxLength(50).IsRequired();
        builder.Property(entity => entity.ToStatus).HasMaxLength(50).IsRequired();
        builder.Property(entity => entity.RequiredPermission).HasMaxLength(100).IsRequired();
        builder.HasIndex(entity => new { entity.OrganisationId, entity.FromStatus, entity.ToStatus }).IsUnique();
        builder.HasData(ReferenceSeedData.StatusTransitions);
    }
}

public sealed class ClaimDocumentConfiguration : SoftDeletableEntityConfiguration<ClaimDocument>
{
    public override void Configure(EntityTypeBuilder<ClaimDocument> builder)
    {
        base.Configure(builder);
        builder.ToTable("ClaimDocuments");
        builder.Property(entity => entity.FileName).HasMaxLength(255).IsRequired();
        builder.Property(entity => entity.StorageProvider).HasMaxLength(50).IsRequired();
        builder.Property(entity => entity.StorageKey).HasMaxLength(1024).IsRequired();
        builder.Property(entity => entity.ContentType).HasMaxLength(255).IsRequired();
        builder.Property(entity => entity.DocumentType).HasMaxLength(50);
        builder.HasIndex(entity => new { entity.OrganisationId, entity.ClaimId });
    }
}
