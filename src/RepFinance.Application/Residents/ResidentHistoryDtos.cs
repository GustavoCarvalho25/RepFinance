namespace RepFinance.Application.Residents;

/// <summary>
/// How long each person lived in the house, from the first to the last month they paid rent,
/// and what they paid in each month (the old "4. Controle de Pagamentos Moradores" tab).
/// </summary>
public sealed record ResidentStayDto(
    Guid ResidentId,
    string Name,
    bool IsActive,
    string FirstMonth,
    string LastMonth,
    int MonthCount,
    decimal TotalDue,
    decimal TotalPaid,
    IReadOnlyList<ResidentStayMonthDto> Months);

/// <param name="Paid">Null while the month is open (nothing to pay yet).</param>
public sealed record ResidentStayMonthDto(string ReferenceMonth, decimal AmountDue, decimal? Paid);
