namespace RepFinance.Domain.SeedWork;

public abstract class Entity
{
    // Version 7 GUIDs are time-ordered, which keeps Postgres B-tree indexes compact (unlike random v4 GUIDs).
    public Guid Id { get; protected set; } = Guid.CreateVersion7();

    protected Entity() { }

    protected Entity(Guid id) => Id = id;

    // Entities are equal when they are the same thing (same type + same Id), not when their data matches.
    public override bool Equals(object? obj) =>
        obj is Entity other && other.GetType() == GetType() && other.Id == Id;

    public override int GetHashCode() => HashCode.Combine(GetType(), Id);
}
