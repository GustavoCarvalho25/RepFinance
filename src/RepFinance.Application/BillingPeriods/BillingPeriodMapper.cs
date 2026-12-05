using RepFinance.Domain.Entities;
using RepFinance.Domain.Enums;
using RepFinance.Domain.Exceptions;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Application.BillingPeriods;

internal static class BillingPeriodMapper
{
    public static BillingPeriodSummaryDto ToSummary(BillingPeriod period) => new(
        period.Id,
        period.ReferenceMonth.ToString(),
        period.Status.ToString(),
        period.Occupancies.Count,
        period.TotalExpenses.Amount,
        period.PublishedAt);

    public static BillingPeriodDto ToDto(BillingPeriod period)
    {
        var names = period.Occupancies.ToDictionary(o => o.ResidentId, o => o.ResidentName);
        var (statements, isPreview) = GetStatements(period);

        return new BillingPeriodDto(
            Id: period.Id,
            ReferenceMonth: period.ReferenceMonth.ToString(),
            Status: period.Status.ToString(),
            PublishedAt: period.PublishedAt,
            SharedAreaPercent: period.Settings.SharedAreaShare.Fraction * 100m,
            KittyPerResident: period.Settings.KittyPerResident.Amount,
            RentRule: period.Settings.RentRule.ToString(),
            BillsRule: period.Settings.BillsRule.ToString(),
            Rent: period.Rent.Amount,
            SharedExpenses: period.SharedExpenses.Amount,
            TotalExpenses: period.TotalExpenses.Amount,
            Occupancies: period.Occupancies
                .OrderBy(o => o.RoomName).ThenBy(o => o.ResidentName)
                .Select(o => new OccupancyDto(o.ResidentId, o.ResidentName, o.RoomId, o.RoomName, o.RoomScore.Value, o.FixedAmount?.Amount, o.Weight))
                .ToList(),
            Expenses: period.Expenses
                .OrderBy(e => e.Category).ThenBy(e => e.Description)
                .Select(e => new ExpenseDto(
                    e.Id,
                    e.Category.ToString(),
                    e.Description,
                    e.Amount.Amount,
                    e.PaidByResidentId,
                    e.PaidByResidentId is { } id ? names.GetValueOrDefault(id) : null,
                    e.Source.ToString(),
                    e.ExternalReference,
                    e.RecurringExpenseId,
                    e.PaidOn,
                    e.PaidFromPersonalAccount))
                .ToList(),
            PendingExpenses: period.PendingExpenses
                .OrderBy(p => p.Description)
                .Select(p => new PendingExpenseDto(p.RecurringExpenseId, p.Description, p.Category.ToString()))
                .ToList(),
            Adjustments: period.Adjustments
                .OrderBy(a => names.GetValueOrDefault(a.ResidentId))
                .Select(a => new AdjustmentDto(
                    a.Id,
                    a.ResidentId,
                    names.GetValueOrDefault(a.ResidentId) ?? "?",
                    a.Type.ToString(),
                    a.Amount.Amount,
                    a.Reason))
                .ToList(),
            StatementsArePreview: isPreview,
            Statements: statements.Select(ToDto).ToList(),
            TotalDue: statements.Sum(s => s.AmountDue).Amount,
            IsSettled: period.IsSettled);
    }

    public static StatementDto ToDto(ResidentStatement statement) => new(
        statement.ResidentId,
        statement.ResidentName,
        statement.RoomName,
        statement.SharedAreaShare.Amount,
        statement.RoomShare.Amount,
        statement.ExpensesShare.Amount,
        statement.RentSubtotal.Amount,
        statement.Kitty.Amount,
        statement.Fines.Amount,
        statement.Reimbursements.Amount,
        statement.Discounts.Amount,
        statement.AmountDue.Amount);

    /// <summary>Published periods show the frozen statements; open ones show a live preview when it can be calculated.</summary>
    internal static (IReadOnlyList<ResidentStatement> Statements, bool IsPreview) GetStatements(BillingPeriod period)
    {
        if (period.Status != BillingPeriodStatus.Open)
            return (OrderByName(period.Statements), false);

        if (period.Occupancies.Count == 0)
            return (Array.Empty<ResidentStatement>(), true);

        try
        {
            return (OrderByName(period.PreviewStatements()), true);
        }
        catch (DomainException)
        {
            return (Array.Empty<ResidentStatement>(), true); // e.g. every occupied room still has score 0
        }
    }

    private static List<ResidentStatement> OrderByName(IEnumerable<ResidentStatement> statements) =>
        statements.OrderBy(s => s.ResidentName, StringComparer.Ordinal).ToList();
}
