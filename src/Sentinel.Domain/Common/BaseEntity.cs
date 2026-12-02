namespace Sentinel.Domain.Common;

public abstract class BaseEntity
{
    protected BaseEntity()
    {
        Id = Guid.CreateVersion7();
        CreatedAtUtc = DateTimeOffset.UtcNow;
    }

    protected BaseEntity(Guid id, DateTimeOffset createdAtUtc)
    {
        if (id == Guid.Empty)
        {
            throw new ArgumentException("Entity identifier cannot be Guid.Empty.", nameof(id));
        }

        Id = id;
        CreatedAtUtc = createdAtUtc;
    }

    public Guid Id { get; protected init; }

    public DateTimeOffset CreatedAtUtc { get; protected init; }
}
