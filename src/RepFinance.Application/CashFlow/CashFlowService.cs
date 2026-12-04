using RepFinance.Application.Common;
using RepFinance.Domain.Entities;
using RepFinance.Domain.Repositories;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Application.CashFlow;

public sealed class CashFlowService(IBillingPeriodRepository billingPeriods)
{
    public async Task<CashFlowDto> GetAsync(CancellationToken cancellationToken = default)
    {
        var months = Summaries(await billingPeriods.ListAsync(cancellationToken));
        return new CashFlowDto(months, months.Count == 0 ? 0m : months[^1].Balance);
    }

    public async Task<CashFlowMonthDetailDto> GetMonthAsync(string month, CancellationToken cancellationToken = default)
    {
        var referenceMonth = ReferenceMonth.Parse(month);
        var periods = await billingPeriods.ListAsync(cancellationToken);
        var period = periods.FirstOrDefault(p => p.ReferenceMonth == referenceMonth)
            ?? throw new NotFoundException($"Billing period {referenceMonth} was not found.");

        var summary = Summaries(periods).Single(s => s.ReferenceMonth == month);
        var names = period.Occupancies.ToDictionary(o => o.ResidentId, o => o.ResidentName);
        string NameOf(Guid id) => names.GetValueOrDefault(id) ?? "?";

        var lines = new List<CashFlowLineDto>();

        lines.AddRange(period.Payments.Select(p => new CashFlowLineDto(
            p.PaidOn, NameOf(p.ResidentId), p.Note ?? (p.Amount.IsNegative ? "Reembolso" : "Aluguel"), p.Amount.Amount,
            p.Amount.IsNegative ? "Refund" : "Payment")));

        foreach (var expense in period.Expenses)
        {
            var (who, kind) = expense switch
            {
                { WasPaidByResident: true } => (NameOf(expense.PaidByResidentId!.Value), "Advance"),
                { IsPaid: false } => ("Rep", "ToPay"),
                { PaidFromPersonalAccount: true } => ("Conta pessoal", "PersonalAccount"),
                _ => ("Rep", "Bill")
            };
            // An advance is in and out at once: shown once, with its positive value
            var amount = kind == "Advance" ? expense.Amount.Amount : -expense.Amount.Amount;
            lines.Add(new CashFlowLineDto(expense.PaidOn, who, expense.Description, amount, kind));
        }

        return new CashFlowMonthDetailDto(
            summary,
            lines.OrderBy(l => l.Kind is "Payment" or "Refund" ? 1 : 0).ThenBy(l => l.Date).ThenBy(l => l.Who).ToList());
    }

    private static List<CashFlowMonthDto> Summaries(IEnumerable<BillingPeriod> periods)
    {
        var balance = 0m;
        var result = new List<CashFlowMonthDto>();

        foreach (var period in periods.OrderBy(p => p.ReferenceMonth))
        {
            var payments = period.Payments.Sum(p => p.Amount.Amount > 0 ? p.Amount.Amount : 0m);
            var refunds = period.Payments.Sum(p => p.Amount.Amount < 0 ? -p.Amount.Amount : 0m);
            var houseBills = period.Expenses.Where(e => !e.WasPaidByResident).ToList();
            var bills = houseBills.Where(e => e.IsPaid && !e.PaidFromPersonalAccount).Sum(e => e.Amount.Amount);
            var toPay = houseBills.Where(e => !e.IsPaid).Sum(e => e.Amount.Amount);
            var advances = period.Expenses.Where(e => e.WasPaidByResident).Sum(e => e.Amount.Amount);

            var @in = payments + advances;
            var @out = bills + refunds + advances;
            var detailed = !(period.IsImported && period.Expenses.Count == 0);
            var net = detailed ? @in - @out : 0m;
            balance += net;

            result.Add(new CashFlowMonthDto(period.ReferenceMonth.ToString(), period.Status.ToString(), @in, @out, net, toPay, balance, detailed, advances));
        }

        return result;
    }
}
