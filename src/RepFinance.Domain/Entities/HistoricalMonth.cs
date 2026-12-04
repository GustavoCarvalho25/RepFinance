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
    IReadOnlyList<HistoricalPayment> Payments);

public sealed record HistoricalResident(Guid ResidentId, string Name, Money AmountDue);

/// <param name="PaidByResidentId">Null when paid from the house account.</param>
public sealed record HistoricalExpense(ExpenseCategory Category, string Description, Money Amount, Guid? PaidByResidentId);

public sealed record HistoricalPayment(Guid ResidentId, Money Amount, DateOnly PaidOn, string? Note);
