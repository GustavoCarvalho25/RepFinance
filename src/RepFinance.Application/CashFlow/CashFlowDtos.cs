namespace RepFinance.Application.CashFlow;

/// <summary>
/// Money in and out of the house account, month by month (the old "1. Fluxo de Caixa" tab):
///   in  = what residents paid;
///   out = bills paid from the house account (not those paid from the personal account) and refunds to residents.
/// Purchases a resident paid themselves never passed through the account: they were discounted from their rent.
/// </summary>
public sealed record CashFlowDto(IReadOnlyList<CashFlowMonthDto> Months, decimal Balance);

/// <param name="ToPay">Bills of the month not paid yet (expected to leave the account).</param>
/// <param name="Balance">Running total of In − Out up to this month (months without detail do not count).</param>
/// <param name="Detailed">False for months imported without their expenses (the spreadsheet only kept what each one paid):
/// showing their payments as profit would be wrong, so they stay out of the balance.</param>
public sealed record CashFlowMonthDto(
    string ReferenceMonth, string Status, decimal In, decimal Out, decimal Net, decimal ToPay, decimal Balance, bool Detailed);

/// <param name="Kind">"Payment" (+), "Refund" (−), "Bill" (−), "PersonalAccount" (paid outside the account, not counted),
/// "ResidentPurchase" (discounted from the rent, not counted) or "ToPay" (not paid yet, not counted).</param>
public sealed record CashFlowLineDto(DateOnly? Date, string Who, string What, decimal Amount, string Kind);

public sealed record CashFlowMonthDetailDto(CashFlowMonthDto Summary, IReadOnlyList<CashFlowLineDto> Lines);
