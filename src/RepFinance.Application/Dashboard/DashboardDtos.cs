namespace RepFinance.Application.Dashboard;

/// <param name="Months">Chronological (oldest first), at most the requested number of months.</param>
/// <param name="Residents">Amount due per resident in each month they lived in the house.</param>
public sealed record DashboardDto(IReadOnlyList<MonthSummaryDto> Months, IReadOnlyList<ResidentHistoryDto> Residents);

public sealed record MonthSummaryDto(
    string ReferenceMonth,
    string Status,
    int ResidentCount,
    decimal Rent,
    decimal SharedExpenses,
    decimal TotalExpenses,
    decimal TotalDue,
    decimal AveragePerResident,
    IReadOnlyList<CategoryAmountDto> ByCategory);

public sealed record CategoryAmountDto(string Category, decimal Amount);

public sealed record ResidentHistoryDto(Guid ResidentId, string ResidentName, IReadOnlyList<ResidentMonthDto> Months);

public sealed record ResidentMonthDto(string ReferenceMonth, decimal AmountDue);
