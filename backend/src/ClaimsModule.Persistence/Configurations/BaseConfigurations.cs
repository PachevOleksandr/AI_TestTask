using ClaimsModule.Domain.Common;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;

namespace ClaimsModule.Persistence.Configurations;

public abstract class AuditableEntityConfiguration<TEntity> : IEntityTypeConfiguration<TEntity>
    where TEntity : AuditableEntity
{
    public virtual void Configure(EntityTypeBuilder<TEntity> builder)
    {
        builder.HasKey(entity => entity.Id);
        builder.Property(entity => entity.Id)
            .HasDefaultValueSql("NEWSEQUENTIALID()");
        builder.Property(entity => entity.OrganisationId).IsRequired();
        builder.Property(entity => entity.CreatedAt)
            .HasColumnType("datetimeoffset(7)")
            .IsRequired();
        builder.Property(entity => entity.UpdatedAt).HasColumnType("datetimeoffset(7)");
        builder.Property(entity => entity.UserCreated);
        builder.Property(entity => entity.UserModified);
    }
}

public abstract class SoftDeletableEntityConfiguration<TEntity> : AuditableEntityConfiguration<TEntity>
    where TEntity : SoftDeletableEntity
{
    public override void Configure(EntityTypeBuilder<TEntity> builder)
    {
        base.Configure(builder);
        builder.Property(entity => entity.IsDeleted).HasDefaultValue(false).IsRequired();
        builder.Property(entity => entity.DeletedAt).HasColumnType("datetimeoffset(7)");
    }
}

public abstract class AppendOnlyEntityConfiguration<TEntity> : AuditableEntityConfiguration<TEntity>
    where TEntity : AppendOnlyEntity
{
}
