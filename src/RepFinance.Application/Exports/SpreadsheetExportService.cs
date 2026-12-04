using RepFinance.Application.BillingPeriods;
using RepFinance.Domain.Entities;
using RepFinance.Domain.Enums;
using RepFinance.Domain.Repositories;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Application.Exports;

public sealed record SpreadsheetExportFile(string FileName, byte[] Content);

/// <summary>
/// The months of the system laid out like tabs 1, 2 and 4 of the old spreadsheet, so they can be copied and pasted there:
/// <list type="bullet">
/// <item>"1. Fluxo de Caixa": one "GASTOS month" block per month (Data, Quem, O que, Valor, Reembolso), starting at column B.
/// The "Caixa" column is left out: it is a formula in the spreadsheet. Rent lines are rent + kitty without the advances
/// (each purchase a resident paid is its own negative line), as the spreadsheet asks.</item>
/// <item>"2. Contas do Mês": one row per month, with the category columns in the spreadsheet's order.</item>
/// <item>"4. Controle de Pagamentos": residents down, months across; the value is each one's share, without kitty.</item>
/// </list>
/// </summary>
public sealed class SpreadsheetExportService(IBillingPeriodRepository billingPeriods, ISpreadsheetWriter writer)
{
    private static readonly string[] MonthNames =
        ["Janeiro", "Fevereiro", "Março", "Abril", "Maio", "Junho", "Julho", "Agosto", "Setembro", "Outubro", "Novembro", "Dezembro"];

    /// <summary>Columns C to L of tab 2, in the spreadsheet's order. Gas and maintenance went into "Outros".</summary>
    private static readonly (string Header, ExpenseCategory[] Categories)[] BillColumns =
    [
        ("Compras", [ExpenseCategory.Groceries]),
        ("Internet", [ExpenseCategory.Internet]),
        ("Luz", [ExpenseCategory.Electricity]),
        ("Água", [ExpenseCategory.Water]),
        ("Faxina", [ExpenseCategory.Housekeeping]),
        ("Pet", [ExpenseCategory.Pet]),
        ("Aluguel", [ExpenseCategory.Rent]),
        ("Guardinha", [ExpenseCategory.Security]),
        ("Assinaturas", [ExpenseCategory.Subscription]),
        ("Outros", [ExpenseCategory.Other, ExpenseCategory.Gas, ExpenseCategory.Maintenance]),
    ];

    public async Task<SpreadsheetExportFile> ExportAsync(string from, string to, CancellationToken cancellationToken = default)
    {
        var first = ReferenceMonth.Parse(from);
        var last = ReferenceMonth.Parse(to);
        if (last.CompareTo(first) < 0) (first, last) = (last, first);

        var periods = (await billingPeriods.ListAsync(cancellationToken))
            .Where(p => p.ReferenceMonth.CompareTo(first) >= 0 && p.ReferenceMonth.CompareTo(last) <= 0)
            .OrderBy(p => p.ReferenceMonth)
            .ToList();

        var sheets = new[] { CashFlow(periods), Bills(periods), Payments(periods) };
        var name = first == last ? $"repfinance-{first}.xlsx" : $"repfinance-{first}-a-{last}.xlsx";
        return new SpreadsheetExportFile(name, writer.Write(sheets));
    }

    // ---------- tab 1 ----------

    private static ExportSheet CashFlow(IReadOnlyList<BillingPeriod> periods)
    {
        var e = ExportCell.Empty;
        var rows = new List<IReadOnlyList<ExportCell>>
        {
            Row(e, H("Data"), H("Quem"), H("O que"), H("Valor"), H("Reembolso")),
        };

        foreach (var period in periods)
        {
            var (statements, _) = BillingPeriodMapper.GetStatements(period);
            var names = period.Occupancies.ToDictionary(o => o.ResidentId, o => o.ResidentName);

            rows.Add([]);
            rows.Add(Row(e, H($"GASTOS {MonthNames[period.ReferenceMonth.Month - 1]}")));

            // Bills paid from the house account first, then purchases residents paid (discounted from their rent)
            foreach (var expense in period.Expenses.OrderBy(x => x.WasPaidByResident).ThenBy(x => x.PaidOn ?? DateOnly.MaxValue))
            {
                var who = expense.PaidByResidentId is { } payer ? names.GetValueOrDefault(payer, "?") : "Rep";
                rows.Add(Row(e, Date(expense.PaidOn), T(who), T(expense.Description), ExportCell.Money(-expense.Amount.Amount),
                    ExportCell.Bool(expense.IsPaid || expense.WasPaidByResident)));
            }

            // Rent: what each one owes before the advances are discounted
            foreach (var statement in statements)
            {
                var payments = period.Payments.Where(p => p.ResidentId == statement.ResidentId).ToList();
                var rent = (statement.AmountDue + statement.Reimbursements).Amount;
                var paid = payments.Sum(p => p.Amount.Amount) == statement.AmountDue.Amount && payments.Count > 0;
                rows.Add(Row(e, Date(payments.Max(p => (DateOnly?)p.PaidOn)), T(statement.ResidentName), T("Aluguel"),
                    ExportCell.Money(rent), ExportCell.Bool(paid)));
            }
        }

        return new ExportSheet("1. Fluxo de Caixa", rows, [4, 12, 16, 28, 14, 11]);
    }

    // ---------- tab 2 ----------

    private static ExportSheet Bills(IReadOnlyList<BillingPeriod> periods)
    {
        var header = new List<ExportCell> { ExportCell.Empty, ExportCell.Empty };
        header.AddRange(BillColumns.Select(c => H(c.Header)));
        header.AddRange([H("Gasto Total"), H("Arrecadado"), H("Lucro")]);
        var rows = new List<IReadOnlyList<ExportCell>> { header };

        for (var i = 0; i < periods.Count; i++)
        {
            var period = periods[i];
            var (statements, _) = BillingPeriodMapper.GetStatements(period);
            var month = period.ReferenceMonth;

            // The year goes on January and on the first exported row, as in the spreadsheet
            var row = new List<ExportCell>
            {
                i == 0 || month.Month == 1 ? new ExportCell(Number: month.Year) : ExportCell.Empty,
                T(MonthNames[month.Month - 1]),
            };
            row.AddRange(BillColumns.Select(c =>
                ExportCell.MoneyOrEmpty(period.Expenses.Where(x => c.Categories.Contains(x.Category)).Sum(x => x.Amount.Amount))));

            var spent = period.TotalExpenses.Amount;
            row.Add(ExportCell.Money(spent));

            // "Arrecadado" is filled in once the month is closed (everyone paid): rent view, advances included
            if (period.Status == BillingPeriodStatus.Closed)
            {
                var collected = statements.Sum(s => (s.AmountDue + s.Reimbursements).Amount);
                row.Add(ExportCell.Money(collected));
                row.Add(ExportCell.Money(collected - spent));
            }

            rows.Add(row);
        }

        return new ExportSheet("2. Contas do Mês", rows, [7, 12, 12, 12, 12, 12, 12, 12, 12, 12, 12, 12, 13, 13, 12]);
    }

    // ---------- tab 4 ----------

    private static ExportSheet Payments(IReadOnlyList<BillingPeriod> periods)
    {
        var header = new List<ExportCell> { H("Moradores") };
        header.AddRange(periods.Select(p => H(MonthNames[p.ReferenceMonth.Month - 1])));
        var rows = new List<IReadOnlyList<ExportCell>> { header };

        var shares = periods
            .Select(p => BillingPeriodMapper.GetStatements(p).Statements.ToDictionary(s => s.ResidentId))
            .ToList();

        // Residents in order of arrival, like the spreadsheet (new ones go at the bottom)
        var residents = shares
            .SelectMany((byResident, index) => byResident.Values.Select(s => (s.ResidentId, s.ResidentName, First: index)))
            .GroupBy(x => x.ResidentId)
            .Select(g => (Id: g.Key, Name: g.First().ResidentName, First: g.Min(x => x.First)))
            .OrderBy(r => r.First)
            .ThenBy(r => r.Name, StringComparer.CurrentCulture);

        foreach (var resident in residents)
        {
            var row = new List<ExportCell> { T(resident.Name) };
            row.AddRange(shares.Select(byResident =>
                byResident.TryGetValue(resident.Id, out var statement)
                    ? ExportCell.Money((statement.RentSubtotal + statement.Fines).Amount)
                    : ExportCell.Empty));
            rows.Add(row);
        }

        return new ExportSheet("4. Controle de Pagamentos", rows, [16, .. periods.Select(_ => 12d)]);
    }

    private static ExportCell H(string text) => ExportCell.Of(text, ExportCellStyle.Header);
    private static ExportCell T(string text) => ExportCell.Of(text);
    private static ExportCell Date(DateOnly? date) => date is { } d ? T(d.ToString("dd/MM/yyyy", System.Globalization.CultureInfo.InvariantCulture)) : ExportCell.Empty;
    private static IReadOnlyList<ExportCell> Row(params ExportCell[] cells) => cells;
}
