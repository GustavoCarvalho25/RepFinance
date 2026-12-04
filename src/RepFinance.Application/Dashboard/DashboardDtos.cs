namespace RepFinance.Application.Dashboard;

/// <param name="Months">Chronological (oldest first), at most the requested number of months.</param>
/// <param name="Residents">Amount due per resident in each month they lived in the house.</param>
/// <param name="Expenses">Every expense of those months, for the analysis by category (filters run in the browser).</param>
public sealed record DashboardDto(
    IReadOnlyList<MonthSummaryDto> Months, IReadOnlyList<ResidentHistoryDto> Residents, IReadOnlyList<DashboardExpenseDto> Expenses);

public sealed record DashboardExpenseDto(string ReferenceMonth, string Description, string Category, decimal Amount, string? PaidByResidentName);

/// <param name="Collected">Rent view, as in the spreadsheet: what residents pay plus what they advanced paying house bills.</param>
public sealed record MonthSummaryDto(
    string ReferenceMonth,
    string Status,
    int ResidentCount,
    decimal Rent,
    decimal SharedExpenses,
    decimal TotalExpenses,
    decimal TotalDue,
    decimal AveragePerResident,
    IReadOnlyList<CategoryAmountDto> ByCategory,
    decimal Collected);

public sealed record CategoryAmountDto(string Category, decimal Amount);

public sealed record ResidentHistoryDto(Guid ResidentId, string ResidentName, IReadOnlyList<ResidentMonthDto> Months);

public sealed record ResidentMonthDto(string ReferenceMonth, decimal AmountDue);
