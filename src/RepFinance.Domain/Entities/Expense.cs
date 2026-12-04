using Ardalis.GuardClauses;
using RepFinance.Domain.Enums;
using RepFinance.Domain.SeedWork;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Domain.Entities;

/// <summary>
/// Something the house spent in the month. When a resident paid it out of their own pocket
/// (<see cref="PaidByResidentId"/>), they are reimbursed automatically in their statement:
/// this replaces the "Descontos" column typed by hand in the spreadsheet.
/// </summary>
public sealed class Expense : Entity
{
    public ExpenseCategory Category { get; private set; }
    public string Description { get; private set; }
    public Money Amount { get; private set; }

    /// <summary>Null when it was paid from the house account (Itaú).</summary>
    public Guid? PaidByResidentId { get; private set; }

    public ExpenseSource Source { get; private set; }

    /// <summary>Identifies the bank statement line it came from, so the same line is never imported twice.</summary>
    public string? ExternalReference { get; private set; }

    /// <summary>The recurring expense this one was created from (or fulfils, when it was pending).</summary>
    public Guid? RecurringExpenseId { get; private set; }

    public bool IsRent => Category == ExpenseCategory.Rent;
    public bool WasPaidByResident => PaidByResidentId.HasValue;

    internal Expense(
        ExpenseCategory category,
        string description,
        Money amount,
        Guid? paidByResidentId,
        ExpenseSource source = ExpenseSource.Manual,
        string? externalReference = null,
        Guid? recurringExpenseId = null)
    {
        Guard.Against.EnumOutOfRange(source, nameof(source));
        Description = null!; // set by Update below
        Source = source;
        ExternalReference = string.IsNullOrWhiteSpace(externalReference) ? null : externalReference.Trim();
        RecurringExpenseId = recurringExpenseId;

        Update(category, description, amount, paidByResidentId);
    }

    /// <summary>Every field can be corrected while the month is open (e.g. this month's electricity bill).</summary>
    internal void Update(ExpenseCategory category, string description, Money amount, Guid? paidByResidentId)
    {
        Guard.Against.EnumOutOfRange(category, nameof(category));

        if (!amount.IsPositive)
            throw new ArgumentOutOfRangeException(nameof(amount), "Expense amount must be greater than zero.");

        if (!amount.HasAtMostTwoDecimalPlaces)
            throw new ArgumentException("Expense amount must have at most two decimal places.", nameof(amount));

        Category = category;
        Description = Guard.Against.NullOrWhiteSpace(description, nameof(description)).Trim();
        Amount = amount;
        PaidByResidentId = paidByResidentId;
    }

    private Expense() => Description = null!;
}
