namespace ClaimsModule.Domain.Common;

public abstract class Entity
{
    public Guid Id { get; set; }
    public Guid OrganisationId { get; set; }
}

public abstract class AuditableEntity : Entity
{
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset? UpdatedAt { get; set; }
    public Guid? UserCreated { get; set; }
    public Guid? UserModified { get; set; }
}

public abstract class SoftDeletableEntity : AuditableEntity
{
    public bool IsDeleted { get; set; }
    public DateTimeOffset? DeletedAt { get; set; }
}

// Ledger records intentionally do not inherit SoftDeletableEntity. They are retained
// permanently and application code must not update or delete them.
public abstract class AppendOnlyEntity : AuditableEntity
{
}
