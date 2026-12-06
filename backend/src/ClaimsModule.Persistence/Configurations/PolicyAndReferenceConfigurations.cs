using ClaimsModule.Domain.Claims;
using ClaimsModule.Domain.Policy;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClaimsModule.Persistence.Configurations;

public sealed class PolicyConfiguration : SoftDeletableEntityConfiguration<Policy>
{
    public override void Configure(EntityTypeBuilder<Policy> builder)
    {
        base.Configure(builder);
        builder.ToTable("Policies");
        builder.Property(entity => entity.PolicyNumber).HasMaxLength(50).IsRequired();
        builder.Property(entity => entity.ClientName).HasMaxLength(255).IsRequired();
        builder.Property(entity => entity.EffectiveDate).HasColumnType("date").IsRequired();
        builder.Property(entity => entity.ExpirationDate).HasColumnType("date").IsRequired();
        builder.Property(entity => entity.Status).HasMaxLength(50).IsRequired();
        builder.HasIndex(entity => new { entity.OrganisationId, entity.PolicyNumber }).IsUnique();
        builder.HasIndex(entity => new { entity.OrganisationId, entity.ClientName });
        builder.HasMany(entity => entity.Coverages)
            .WithOne(coverage => coverage.Policy)
            .HasForeignKey(coverage => coverage.PolicyId)
            .OnDelete(DeleteBehavior.Restrict);
        builder.HasData(ReferenceSeedData.Policies);
    }
}

public sealed class PolicyCoverageConfiguration : SoftDeletableEntityConfiguration<PolicyCoverage>
{
    public override void Configure(EntityTypeBuilder<PolicyCoverage> builder)
    {
        base.Configure(builder);
        builder.ToTable("PolicyCoverages");
        builder.Property(entity => entity.CoverageType).HasMaxLength(50).IsRequired();
        builder.HasIndex(entity => new { entity.OrganisationId, entity.PolicyId, entity.CoverageType }).IsUnique();
        builder.HasData(ReferenceSeedData.PolicyCoverages);
    }
}

public sealed class CauseOfLossCodeConfiguration : SoftDeletableEntityConfiguration<CauseOfLossCode>
{
    public override void Configure(EntityTypeBuilder<CauseOfLossCode> builder)
    {
        base.Configure(builder);
        builder.ToTable("CauseOfLossCodes");
        builder.Property(entity => entity.Code).HasMaxLength(50).IsRequired();
        builder.Property(entity => entity.Name).HasMaxLength(255).IsRequired();
        builder.Property(entity => entity.PerilCategory).HasMaxLength(50).IsRequired();
        builder.Property(entity => entity.IsActive).HasDefaultValue(true).IsRequired();
        builder.HasAlternateKey(entity => new { entity.OrganisationId, entity.Code });
        builder.HasData(ReferenceSeedData.CauseOfLossCodes);
    }
}
