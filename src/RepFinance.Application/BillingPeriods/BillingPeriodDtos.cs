using RepFinance.Domain.Enums;

namespace RepFinance.Application.BillingPeriods;

// Responses use plain types (decimal, string) so the JSON is easy to consume from the Vue frontend.

public sealed record BillingPeriodSummaryDto(
    Guid Id,
    string ReferenceMonth,
    string Status,
    int ResidentCount,
    decimal TotalExpenses,
    DateTimeOffset? PublishedAt);

public sealed record BillingPeriodDto(
    Guid Id,
    string ReferenceMonth,
    string Status,
    DateTimeOffset? PublishedAt,
    decimal SharedAreaPercent,
    decimal KittyPerResident,
    string RentRule,
    string BillsRule,
    decimal Rent,
    decimal SharedExpenses,
    decimal TotalExpenses,
    IReadOnlyList<OccupancyDto> Occupancies,
    IReadOnlyList<ExpenseDto> Expenses,
    IReadOnlyList<PendingExpenseDto> PendingExpenses,
    IReadOnlyList<AdjustmentDto> Adjustments,
    bool StatementsArePreview,
    IReadOnlyList<StatementDto> Statements,
    decimal TotalDue,
    bool IsSettled);

/// <param name="FixedAmount">Rent this resident pays when the rule is "Fixed"; <paramref name="Weight"/> when splitting by weight.</param>
public sealed record OccupancyDto(Guid ResidentId, string ResidentName, Guid RoomId, string RoomName, decimal RoomScore, decimal? FixedAmount, decimal? Weight);

public sealed record OccupancySplitRequest(decimal? FixedAmount, decimal? Weight);

/// <param name="Source">"Manual", "Recurring" or "BankStatement".</param>
public sealed record ExpenseDto(
    Guid Id,
    string Category,
    string Description,
    decimal Amount,
    Guid? PaidByResidentId,
    string? PaidByResidentName,
    string Source,
    string? ExternalReference,
    Guid? RecurringExpenseId,
    DateOnly? PaidOn,
    bool PaidFromPersonalAccount);

/// <summary>A recurring bill without default amount still waiting for this month's value.</summary>
public sealed record PendingExpenseDto(Guid RecurringExpenseId, string Description, string Category);

public sealed record AdjustmentDto(Guid Id, Guid ResidentId, string ResidentName, string Type, decimal Amount, string Reason);

public sealed record StatementDto(
    Guid ResidentId,
    string ResidentName,
    string RoomName,
    decimal SharedAreaShare,
    decimal RoomShare,
    decimal ExpensesShare,
    decimal RentSubtotal,
    decimal Kitty,
    decimal Fines,
    decimal Reimbursements,
    decimal Discounts,
    decimal AmountDue);

// Requests

/// <param name="ReferenceMonth">Format yyyy-MM, e.g. "2026-10".</param>
/// <param name="CopyOccupanciesFromPrevious">Starts the month with the same people in the same rooms as the previous one.</param>
/// <param name="IncludeRecurringExpenses">Adds every active recurring expense with its default amount (editable afterwards).</param>
public sealed record OpenBillingPeriodRequest(
    string ReferenceMonth,
    bool CopyOccupanciesFromPrevious = true,
    bool IncludeRecurringExpenses = true);

public sealed record AssignResidentRequest(Guid ResidentId, Guid RoomId);

/// <param name="PaidByResidentId">Who paid it out of their own pocket. Null when paid from the house account.</param>
/// <param name="ExternalReference">Reference of the bank statement line (from the statement upload), when imported.</param>
/// <param name="RecurringExpenseId">Set it to fill a PENDING bill with this line (category and description come from the bill).</param>
public sealed record AddExpenseRequest(
    ExpenseCategory Category,
    string Description,
    decimal Amount,
    Guid? PaidByResidentId = null,
    string? ExternalReference = null,
    Guid? RecurringExpenseId = null);

/// <summary>Body of the "fill pending bill" modal.</summary>
/// <param name="SaveAsDefault">Also stores the amount on the recurring expense, so next months bring it filled
/// (Game Pass: yes; electricity, which changes every month: no).</param>
public sealed record FillPendingExpenseRequest(decimal Amount, Guid? PaidByResidentId = null, bool SaveAsDefault = false);

public sealed record UpdateExpenseRequest(ExpenseCategory Category, string Description, decimal Amount, Guid? PaidByResidentId = null);

/// <param name="SharedAreaPercent">Part of the rent split equally among everyone, e.g. 50.</param>
/// <param name="KittyPerResident">"Caixinha" each resident adds every month, e.g. 10.</param>
/// <param name="RentRule">RoomScore, Equal, Fixed or Weight; null keeps the current rule (same for <paramref name="BillsRule"/>: Equal, Weight or Included).</param>
public sealed record UpdateSettingsRequest(
    decimal SharedAreaPercent, decimal KittyPerResident, RentSplitRule? RentRule = null, BillsSplitRule? BillsRule = null);

public sealed record AddAdjustmentRequest(Guid ResidentId, AdjustmentType Type, decimal Amount, string Reason);
