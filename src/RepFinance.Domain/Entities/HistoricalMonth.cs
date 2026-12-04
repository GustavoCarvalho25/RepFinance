using RepFinance.Domain.Enums;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Domain.Entities;

/// <summary>
/// A past month as the spreadsheet recorded it. There are no rooms or rent rules, only results:
/// how much each person paid, what was spent and who paid what.
/// </summary>
/// <param name="Residents">Empty for a month whose rent was not calculated yet (it is imported as Open).</param>
public sealed record HistoricalMonth(
    ReferenceMonth ReferenceMonth,
    IReadOnlyList<HistoricalResident> Residents,
    IReadOnlyList<HistoricalExpense> Expenses,
    IReadOnlyList<HistoricalPayment> Payments)
{
    /// <summary>Rules shown for the month (e.g. the kitty that was charged). Default when null.</summary>
    public BillingSettings? Settings { get; init; }
}

/// <param name="Share">Their share of the month (tab 4).</param>
/// <param name="Kitty">What they paid on top of the share (mostly the "caixinha"), so the month adds up to what was collected.</param>
/// <param name="Discounts">What they paid below the share, when the month collected less than the shares.</param>
public sealed record HistoricalResident(Guid ResidentId, string Name, Money Share, Money Kitty, Money Discounts)
{
    /// <summary>What they actually paid.</summary>
    public Money AmountDue => Share + Kitty - Discounts;
}

/// <param name="PaidByResidentId">Null when paid from the house account.</param>
public sealed record HistoricalExpense(ExpenseCategory Category, string Description, Money Amount, Guid? PaidByResidentId);

public sealed record HistoricalPayment(Guid ResidentId, Money Amount, DateOnly PaidOn, string? Note);
