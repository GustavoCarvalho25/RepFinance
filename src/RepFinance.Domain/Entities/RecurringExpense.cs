using Ardalis.GuardClauses;
using RepFinance.Domain.Enums;
using RepFinance.Domain.SeedWork;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Domain.Entities;

/// <summary>
/// A bill that shows up every month ("conta fixa"): housekeeper, security, internet, rent, electricity...
/// When a month is opened, each active one:
///   • with a <see cref="DefaultAmount"/> becomes an expense with that amount (editable for the month);
///   • without one (bills that change every month, like electricity) becomes a PENDING item that must be
///     filled in (or dismissed) before the month can be published.
/// </summary>
public sealed class RecurringExpense : Entity, IAggregateRoot
{
    public string Description { get; private set; }
    public ExpenseCategory Category { get; private set; }
    public Money? DefaultAmount { get; private set; }
    public bool IsActive { get; private set; }

    public RecurringExpense(string description, ExpenseCategory category, Money? defaultAmount = null)
    {
        Description = null!;
        Update(description, category, defaultAmount);
        IsActive = true;
    }

    private RecurringExpense() => Description = null!;

    public void Update(string description, ExpenseCategory category, Money? defaultAmount)
    {
        Guard.Against.EnumOutOfRange(category, nameof(category));

        // Zero means "no default" (the amount is informed every month), so it becomes null
        if (defaultAmount is { IsZero: true })
            defaultAmount = null;

        if (defaultAmount is { } amount && (!amount.IsPositive || !amount.HasAtMostTwoDecimalPlaces))
            throw new ArgumentOutOfRangeException(nameof(defaultAmount), "Default amount must be greater than zero, in cents.");

        Description = Guard.Against.NullOrWhiteSpace(description, nameof(description)).Trim();
        Category = category;
        DefaultAmount = defaultAmount;
    }

    public void Deactivate() => IsActive = false;

    public void Activate() => IsActive = true;
}
