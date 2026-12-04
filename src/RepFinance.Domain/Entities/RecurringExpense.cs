using Ardalis.GuardClauses;
using RepFinance.Domain.Enums;
using RepFinance.Domain.SeedWork;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Domain.Entities;

/// <summary>
/// A bill that shows up every month ("conta fixa"): housekeeper, security, internet, rent...
/// When a month is opened, each active one becomes an expense with <see cref="DefaultAmount"/>,
/// which can then be edited for that month (e.g. the rent was adjusted).
/// </summary>
public sealed class RecurringExpense : Entity, IAggregateRoot
{
    public string Description { get; private set; }
    public ExpenseCategory Category { get; private set; }
    public Money DefaultAmount { get; private set; }
    public bool IsActive { get; private set; }

    public RecurringExpense(string description, ExpenseCategory category, Money defaultAmount)
    {
        Description = null!;
        Update(description, category, defaultAmount);
        IsActive = true;
    }

    private RecurringExpense() => Description = null!;

    public void Update(string description, ExpenseCategory category, Money defaultAmount)
    {
        Guard.Against.EnumOutOfRange(category, nameof(category));

        if (!defaultAmount.IsPositive || !defaultAmount.HasAtMostTwoDecimalPlaces)
            throw new ArgumentOutOfRangeException(nameof(defaultAmount), "Default amount must be greater than zero, in cents.");

        Description = Guard.Against.NullOrWhiteSpace(description, nameof(description)).Trim();
        Category = category;
        DefaultAmount = defaultAmount;
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;
}
