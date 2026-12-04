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
    decimal Rent,
    decimal SharedExpenses,
    decimal TotalExpenses,
    IReadOnlyList<OccupancyDto> Occupancies,
    IReadOnlyList<ExpenseDto> Expenses,
    IReadOnlyList<AdjustmentDto> Adjustments,
    bool StatementsArePreview,
    IReadOnlyList<StatementDto> Statements,
    decimal TotalDue);

public sealed record OccupancyDto(Guid ResidentId, string ResidentName, Guid RoomId, string RoomName, decimal RoomScore);

public sealed record ExpenseDto(
    Guid Id,
    string Category,
    string Description,
    decimal Amount,
    Guid? PaidByResidentId,
    string? PaidByResidentName);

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
public sealed record OpenBillingPeriodRequest(string ReferenceMonth, bool CopyOccupanciesFromPrevious = true);

public sealed record AssignResidentRequest(Guid ResidentId, Guid RoomId);

/// <param name="PaidByResidentId">Who paid it out of their own pocket. Null when paid from the house account.</param>
public sealed record AddExpenseRequest(ExpenseCategory Category, string Description, decimal Amount, Guid? PaidByResidentId = null);

public sealed record AddAdjustmentRequest(Guid ResidentId, AdjustmentType Type, decimal Amount, string Reason);
