using RepFinance.Domain.Enums;

namespace RepFinance.Application.Imports;

/// <summary>What the spreadsheet holds, before anything is saved, so names and categories can be checked.</summary>
public sealed record HistoryImportPreviewDto(
    string? PaymentsFrom,
    string? PaymentsTo,
    string? ExpensesFrom,
    string? ExpensesTo,
    IReadOnlyList<ImportMonthDto> Months,
    IReadOnlyList<ImportNameDto> Names,
    IReadOnlyList<ImportDescriptionDto> Descriptions,
    IReadOnlyList<string> Warnings)
{
    /// <summary>Rooms of tab 3, with who lives in each one now (they go into the open month).</summary>
    public IReadOnlyList<ImportRoomDto> Rooms { get; init; } = [];
    public decimal? SharedAreaPercent { get; init; }
    public decimal? KittyPerResident { get; init; }

    /// <summary>Suggested first month of the kitty: the first month with expenses in tab 1 (before it, only payments are known).</summary>
    public string? KittyFrom { get; init; }

    /// <summary>"Multa" lines found in tab 1.</summary>
    public int FineCount { get; init; }
}

/// <param name="Exists">A room with this name is already registered: its score and capacity are updated.</param>
public sealed record ImportRoomDto(string Name, decimal Score, int Capacity, IReadOnlyList<string> Residents, bool Exists);

/// <param name="Outcome">"Closed" (with what each one paid), "Open" (only expenses: finish it here) or "Exists" (skipped).</param>
public sealed record ImportMonthDto(string ReferenceMonth, int ResidentCount, decimal TotalPaid, int ExpenseCount, decimal TotalExpenses, string Outcome);

/// <param name="Name">As written in the spreadsheet.</param>
/// <param name="SuggestedAction">"Resident" (an existing one), "New" or "House" (the "Rep" itself).</param>
/// <param name="RentMonths">Months this name paid rent (tab 4). Two nicknames of the same person never pay in the same month.</param>
public sealed record ImportNameDto(
    string Name,
    int MonthCount,
    string? FirstMonth,
    string? LastMonth,
    string SuggestedAction,
    Guid? SuggestedResidentId,
    IReadOnlyList<string> RentMonths);

public sealed record ImportDescriptionDto(string Description, int Count, decimal Total, string SuggestedCategory);

/// <param name="Action">"Resident" (use <paramref name="ResidentId"/>), "New" (create <paramref name="NewName"/>, or the name itself)
/// or "House" (paid from the house account, e.g. the treasurer's own nickname).
/// Several spreadsheet names with the same NewName become one resident (nicknames written differently).</param>
public sealed record ImportNameMapping(string Name, string Action, Guid? ResidentId = null, string? NewName = null);

public sealed record ImportCategoryMapping(string Description, ExpenseCategory Category);

/// <param name="KittyPerResident">"Caixinha" charged in each imported month (tab 4 does not include it). Null = tab 3's value.</param>
/// <param name="KittyFrom">First month (yyyy-MM) the kitty was charged. Null = first month with expenses in tab 1.</param>
public sealed record HistoryImportRequest(
    IReadOnlyList<ImportNameMapping>? Names = null,
    IReadOnlyList<ImportCategoryMapping>? Categories = null,
    decimal? KittyPerResident = null,
    string? KittyFrom = null);

public sealed record HistoryImportResultDto(
    int ClosedMonths,
    int OpenMonths,
    IReadOnlyList<string> SkippedMonths,
    IReadOnlyList<string> CreatedResidents,
    IReadOnlyList<string> Warnings);
