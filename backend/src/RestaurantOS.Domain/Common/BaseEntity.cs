namespace RestaurantOS.Domain.Common;

public abstract class BaseEntity
{
    private bool _updated;

    public Guid Id { get; protected set; } = Guid.NewGuid();
    public DateTime CreatedAt { get; protected set; }
    public DateTime? UpdatedAt { get; protected set; }

    public bool IsDeleted { get; protected set; }
    public DateTime? DeletedAt { get; protected set; }

    protected void MarkAsUpdated() => _updated = true;

    // Called on every save. Until then a new entity has no CreatedAt.
    public void StampTimes(DateTime utcNow)
    {
        if (CreatedAt == default)
            CreatedAt = utcNow;
        if (_updated)
            UpdatedAt = utcNow;
        if (IsDeleted)
            DeletedAt ??= utcNow;

        _updated = false;
    }

    public virtual void SoftDelete()
    {
        if (IsDeleted)
            throw new DomainException("object is already deleted");

        IsDeleted = true;
        MarkAsUpdated();
    }

    public virtual void Restore()
    {
        IsDeleted = false;
        DeletedAt = null;
        MarkAsUpdated();
    }
}