using Ardalis.GuardClauses;
using RepFinance.Domain.SeedWork;

namespace RepFinance.Domain.Entities;

public sealed class Resident : Entity, IAggregateRoot
{
    public string Name { get; private set; }
    public bool IsActive { get; private set; }

    /// <summary>
    /// How the name shows up in the bank statement Pix (e.g. "MARIA S OLIVEIRA"), used to recognise payments.
    /// Null = use <see cref="Name"/>.
    /// </summary>
    public string? StatementName { get; private set; }

    /// <summary>The account this resident signs in with (portal), after accepting an invite. Null = no access.</summary>
    public Guid? UserId { get; private set; }

    public Resident(string name)
    {
        Name = Guard.Against.NullOrWhiteSpace(name, nameof(name)).Trim();
        IsActive = true;
    }

    // Required by EF Core to materialize the entity from the database.
    private Resident() => Name = null!;

    public void Rename(string name) =>
        Name = Guard.Against.NullOrWhiteSpace(name, nameof(name)).Trim();

    public void SetStatementName(string? statementName) =>
        StatementName = string.IsNullOrWhiteSpace(statementName) ? null : statementName.Trim();

    /// <summary>The resident moved out. History is kept; they just can't join new billing periods.</summary>
    public void Deactivate() => IsActive = false;

    public void Reactivate() => IsActive = true;

    public void LinkAccount(Guid userId)
    {
        Guard.Against.Default(userId, nameof(userId));
        UserId = userId;
    }

    /// <summary>The account no longer signs in as this resident (the account itself stays).</summary>
    public void UnlinkAccount() => UserId = null;
}
