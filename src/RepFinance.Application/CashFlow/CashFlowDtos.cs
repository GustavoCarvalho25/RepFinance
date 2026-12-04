namespace RepFinance.Application.CashFlow;

/// <summary>
/// Money in and out of the house, month by month, in the rent view of the spreadsheet ("2. Contas do Mês"):
///   in  = what residents paid + advances;
///   out = bills paid from the house account (not those paid from the personal account), refunds to residents + advances.
/// An advance is a house expense a resident paid out of their own pocket: it was discounted from their rent,
/// so it counts as rent received and as a bill paid at the same time (in and out by the same amount, net zero).
/// </summary>
public sealed record CashFlowDto(IReadOnlyList<CashFlowMonthDto> Months, decimal Balance);

/// <param name="ToPay">Bills of the month not paid yet (expected to leave the account).</param>
/// <param name="Balance">Running total of In − Out up to this month (months without detail do not count).</param>
/// <param name="Advances">Part of In and of Out that are advances (purchases residents paid themselves).</param>
/// <param name="Detailed">False for months imported without their expenses (the spreadsheet only kept what each one paid):
/// showing their payments as profit would be wrong, so they stay out of the balance.</param>
public sealed record CashFlowMonthDto(
    string ReferenceMonth, string Status, decimal In, decimal Out, decimal Net, decimal ToPay, decimal Balance, bool Detailed, decimal Advances);

/// <param name="Kind">"Payment" (+), "Refund" (−), "Bill" (−), "PersonalAccount" (paid outside the account, not counted),
/// "Advance" (paid by a resident and discounted from their rent: counted as in and as out, so Amount is positive)
/// or "ToPay" (not paid yet, not counted).</param>
public sealed record CashFlowLineDto(DateOnly? Date, string Who, string What, decimal Amount, string Kind);

public sealed record CashFlowMonthDetailDto(CashFlowMonthDto Summary, IReadOnlyList<CashFlowLineDto> Lines);
