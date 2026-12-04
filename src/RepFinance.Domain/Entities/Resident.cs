using Ardalis.GuardClauses;
using RepFinance.Domain.SeedWork;

namespace RepFinance.Domain.Entities;

public sealed class Resident : Entity, IAggregateRoot
{
    public string Name { get; private set; }
    public bool IsActive { get; private set; }

    public Resident(string name)
    {
        Name = Guard.Against.NullOrWhiteSpace(name, nameof(name)).Trim();
        IsActive = true;
    }

    // Required by EF Core to materialize the entity from the database.
    private Resident() => Name = null!;

    public void Rename(string name) =>
        Name = Guard.Against.NullOrWhiteSpace(name, nameof(name)).Trim();

    /// <summary>The resident moved out. History is kept; they just can't join new billing periods.</summary>
    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;
}
