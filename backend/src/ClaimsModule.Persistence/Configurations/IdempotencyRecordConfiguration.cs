using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClaimsModule.Persistence.Configurations;

public sealed class IdempotencyRecordConfiguration : IEntityTypeConfiguration<IdempotencyRecord>
{
    public void Configure(EntityTypeBuilder<IdempotencyRecord> builder)
    {
        builder.ToTable("IdempotencyRecords");
        builder.HasKey(record => record.Id);
        builder.Property(record => record.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
        builder.Property(record => record.OrganisationId).IsRequired();
        builder.Property(record => record.CreatedAt).HasColumnType("datetimeoffset(7)").IsRequired();
        builder.Property(record => record.UserCreated);
        builder.Property(record => record.UpdatedAt).HasColumnType("datetimeoffset(7)");
        builder.Property(record => record.UserModified);
        builder.Property(record => record.ScopeHash).HasMaxLength(64).IsRequired();
        builder.Property(record => record.IdempotencyKey).HasMaxLength(255).IsRequired();
        builder.Property(record => record.RequestHash).HasMaxLength(64).IsRequired();
        builder.Property(record => record.ResponseType).HasColumnType("nvarchar(max)").IsRequired();
        builder.Property(record => record.ResponseBody).HasColumnType("nvarchar(max)").IsRequired();
        builder.HasIndex(record => new { record.OrganisationId, record.ScopeHash, record.IdempotencyKey })
            .IsUnique();
    }
}
