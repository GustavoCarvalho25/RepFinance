using RepFinance.Application.BankStatements;
using RepFinance.Application.Common;
using RepFinance.Domain.Entities;
using RepFinance.Domain.Enums;
using RepFinance.Domain.Exceptions;
using RepFinance.Domain.Repositories;
using RepFinance.Domain.SeedWork;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Application.Settlements;

/// <summary>
/// Confirms a published month with the next bank statement:
///   • credits → residents' payments (amount = what is still missing, ideally with their name in the line);
///   • debits  → refunds to residents with a negative amount, then the month's bills (same amount);
///   • transfers to/from the personal account are hidden by "ignore" import rules and change nothing.
/// The person reviews the suggestions and confirms them (<see cref="ApplyAsync"/>).
/// </summary>
public sealed class SettlementService(
    IBillingPeriodRepository billingPeriods,
    IResidentRepository residents,
    IImportRuleRepository importRules,
    BankStatementService bankStatements,
    IUnitOfWork unitOfWork)
{
    public async Task<SettlementDto> GetAsync(string month, CancellationToken cancellationToken = default) =>
        Build(await FindPublishedAsync(month, cancellationToken), Matches.None, Array.Empty<BankStatementLineDto>(), 0);

    public async Task<SettlementDto> ReconcileAsync(string month, string fileName, Stream content, CancellationToken cancellationToken = default)
    {
        var period = await FindPublishedAsync(month, cancellationToken);
        var (_, lines) = await bankStatements.ReadLinesAsync(fileName, content, cancellationToken);

        var ignored = lines.Count(l => l.Line.Ignored);
        var available = lines
            .Where(l => !l.Line.Ignored && !l.Line.AlreadyImported && l.Line.Direction != "Yield")
            .ToList();

        var names = (await residents.ListAsync(onlyActive: false, cancellationToken))
            .ToDictionary(r => r.Id, r => ImportRule.Normalize(r.StatementName ?? r.Name));
        var rules = (await importRules.ListAsync(cancellationToken)).Where(r => !r.Ignore).ToList();

        var matches = Match(period, available, names, rules);
        var unmatched = available
            .Where(l => !matches.UsedReferences.Contains(l.Line.Reference))
            .Select(l => l.Line)
            .ToList();

        return Build(period, matches, unmatched, ignored);
    }

    public Task<SettlementDto> RecordPaymentAsync(string month, RecordPaymentRequest request, CancellationToken cancellationToken = default) =>
        ChangeAsync(month, period => RecordPayment(period, request), cancellationToken);

    public Task<SettlementDto> RemovePaymentAsync(string month, Guid paymentId, CancellationToken cancellationToken = default) =>
        ChangeAsync(month, period => period.RemovePayment(paymentId), cancellationToken);

    public Task<SettlementDto> MarkBillPaidAsync(string month, Guid expenseId, MarkBillPaidRequest request, CancellationToken cancellationToken = default) =>
        ChangeAsync(
            month,
            period => period.MarkExpenseAsPaid(expenseId, request.PaidOn, request.PaymentReference, request.PaidFromPersonalAccount),
            cancellationToken);

    public Task<SettlementDto> MarkBillUnpaidAsync(string month, Guid expenseId, CancellationToken cancellationToken = default) =>
        ChangeAsync(month, period => period.MarkExpenseAsUnpaid(expenseId), cancellationToken);

    /// <summary>All or nothing: if one item is invalid, nothing is saved.</summary>
    public Task<SettlementDto> ApplyAsync(string month, ApplySettlementRequest request, CancellationToken cancellationToken = default) =>
        ChangeAsync(
            month,
            period =>
            {
                foreach (var payment in request.Payments ?? Array.Empty<RecordPaymentRequest>())
                    RecordPayment(period, payment);

                foreach (var bill in request.PaidBills ?? Array.Empty<BillPaidRequest>())
                    period.MarkExpenseAsPaid(bill.ExpenseId, bill.PaidOn, bill.PaymentReference, bill.PaidFromPersonalAccount);
            },
            cancellationToken);

    public Task<SettlementDto> CloseAsync(string month, CancellationToken cancellationToken = default) =>
        ChangeAsync(month, period => period.Close(), cancellationToken);

    private static void RecordPayment(BillingPeriod period, RecordPaymentRequest request) =>
        period.RecordPayment(request.ResidentId, new Money(request.Amount), request.PaidOn, request.ExternalReference, request.Note);

    // ---------- matching ----------

    private sealed record Matches(
        IReadOnlyDictionary<Guid, StatementMatchDto> ByResident,
        IReadOnlyDictionary<Guid, StatementMatchDto> ByExpense,
        IReadOnlySet<string> UsedReferences)
    {
        public static readonly Matches None = new(
            new Dictionary<Guid, StatementMatchDto>(), new Dictionary<Guid, StatementMatchDto>(), new HashSet<string>());
    }

    private static Matches Match(
        BillingPeriod period,
        List<BankStatementService.ReadLine> lines,
        IReadOnlyDictionary<Guid, string> names,
        IReadOnlyList<ImportRule> rules)
    {
        var used = new HashSet<string>();
        var byResident = new Dictionary<Guid, StatementMatchDto>();
        var byExpense = new Dictionary<Guid, StatementMatchDto>();

        // 1. Residents (positive balance ← credit; negative balance → debit, a refund)
        foreach (var statement in period.Statements.OrderBy(s => s.ResidentName, StringComparer.Ordinal))
        {
            var balance = period.BalanceOf(statement.ResidentId).Amount;
            if (balance == 0m)
                continue;

            var direction = balance > 0m ? "Credit" : "Debit";
            var name = names.GetValueOrDefault(statement.ResidentId) ?? ImportRule.Normalize(statement.ResidentName);

            var match = Pick(
                lines, used, direction, Math.Abs(balance),
                line => ImportRule.Normalize(line.FullText).Contains(name, StringComparison.Ordinal));

            if (match is not null)
                byResident[statement.ResidentId] = match;
        }

        // 2. Bills of the month paid from the house account (same amount; the import rule's category confirms it)
        foreach (var expense in period.Expenses.Where(e => !e.IsPaid && !e.WasPaidByResident).OrderBy(e => e.Description))
        {
            var match = Pick(
                lines, used, "Debit", expense.Amount.Amount,
                line => rules.FirstOrDefault(r => r.Matches(line.FullText))?.Category == expense.Category);

            if (match is not null)
                byExpense[expense.Id] = match;
        }

        return new Matches(byResident, byExpense, used);
    }

    /// <summary>
    /// Same direction and amount. Prefers a line that also passes <paramref name="confirms"/>;
    /// otherwise accepts the amount alone only when exactly one line has it (no guessing between two).
    /// </summary>
    private static StatementMatchDto? Pick(
        List<BankStatementService.ReadLine> lines,
        HashSet<string> used,
        string direction,
        decimal amount,
        Func<BankStatementService.ReadLine, bool> confirms)
    {
        var candidates = lines
            .Where(l => l.Line.Direction == direction && l.Line.Amount == amount && !used.Contains(l.Line.Reference))
            .OrderBy(l => l.Line.Date)
            .ToList();

        BankStatementService.ReadLine chosen;
        string matchedBy;

        var confirmed = candidates.FirstOrDefault(confirms);
        if (confirmed is not null)
            (chosen, matchedBy) = (confirmed, "Name");
        else if (candidates.Count == 1)
            (chosen, matchedBy) = (candidates[0], "Amount");
        else
            return null;

        used.Add(chosen.Line.Reference);
        return new StatementMatchDto(chosen.Line.Reference, chosen.Line.Date, chosen.Line.Description, chosen.Line.Amount, matchedBy);
    }

    // ---------- plumbing ----------

    private static SettlementDto Build(
        BillingPeriod period, Matches matches, IReadOnlyList<BankStatementLineDto> unmatched, int ignored)
    {
        var residentsDto = period.Statements
            .OrderBy(s => s.ResidentName, StringComparer.Ordinal)
            .Select(s =>
            {
                var payments = period.Payments.Where(p => p.ResidentId == s.ResidentId).OrderBy(p => p.PaidOn).ToList();
                return new ResidentSettlementDto(
                    s.ResidentId,
                    s.ResidentName,
                    s.AmountDue.Amount,
                    payments.Sum(p => p.Amount.Amount),
                    period.BalanceOf(s.ResidentId).Amount,
                    payments.Select(p => new PaymentDto(p.Id, p.Amount.Amount, p.PaidOn, p.ExternalReference, p.Note)).ToList(),
                    matches.ByResident.GetValueOrDefault(s.ResidentId));
            })
            .ToList();

        var bills = period.Expenses
            .OrderBy(e => e.IsPaid).ThenBy(e => e.Category).ThenBy(e => e.Description)
            .Select(e => new BillSettlementDto(
                e.Id,
                e.Description,
                e.Category.ToString(),
                e.Amount.Amount,
                e.PaidOn,
                e.PaidFromPersonalAccount,
                matches.ByExpense.GetValueOrDefault(e.Id)))
            .ToList();

        return new SettlementDto(
            period.ReferenceMonth.ToString(), period.Status.ToString(), period.IsSettled, residentsDto, bills, unmatched, ignored);
    }

    private async Task<SettlementDto> ChangeAsync(string month, Action<BillingPeriod> change, CancellationToken cancellationToken)
    {
        var period = await FindPublishedAsync(month, cancellationToken);
        change(period);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return Build(period, Matches.None, Array.Empty<BankStatementLineDto>(), 0);
    }

    private async Task<BillingPeriod> FindPublishedAsync(string month, CancellationToken cancellationToken)
    {
        var referenceMonth = ReferenceMonth.Parse(month);
        var period = await billingPeriods.GetByReferenceMonthAsync(referenceMonth, cancellationToken)
            ?? throw new NotFoundException($"Billing period {referenceMonth} was not found.");

        if (period.Status == BillingPeriodStatus.Open)
            throw new DomainException($"Publish {referenceMonth} before confirming payments.");

        return period;
    }
}
