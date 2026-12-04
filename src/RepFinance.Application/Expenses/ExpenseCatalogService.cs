using RepFinance.Domain.Enums;
using RepFinance.Domain.Repositories;
using RepFinance.Domain.SeedWork;

namespace RepFinance.Application.Expenses;

/// <summary>Every distinct expense (description + category) across all months, to fix categories in bulk.</summary>
/// <param name="Count">In how many expenses (usually one per month) it appears.</param>
public sealed record ExpenseDescriptionDto(
    string Description, ExpenseCategory Category, int Count, decimal Total, string FirstMonth, string LastMonth);

public sealed record RecategorizeRequest(string Description, ExpenseCategory From, ExpenseCategory To);

public sealed record RecategorizeResultDto(int Changed);

/// <summary>
/// The categories of the whole history. The spreadsheet import puts unknown columns (the dog, the housekeeper...)
/// under "Other"; this moves them, in every month at once, so the analysis groups them correctly.
/// </summary>
public sealed class ExpenseCatalogService(IBillingPeriodRepository billingPeriods, IUnitOfWork unitOfWork)
{
    public async Task<IReadOnlyList<ExpenseDescriptionDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        var periods = await billingPeriods.ListAsync(cancellationToken);

        return periods
            .SelectMany(p => p.Expenses.Select(e => (Month: p.ReferenceMonth.ToString(), Expense: e)))
            .GroupBy(x => (Description: x.Expense.Description.ToUpperInvariant(), x.Expense.Category))
            .Select(g => new ExpenseDescriptionDto(
                g.First().Expense.Description,
                g.Key.Category,
                g.Count(),
                g.Sum(x => x.Expense.Amount.Amount),
                g.Min(x => x.Month)!,
                g.Max(x => x.Month)!))
            .OrderByDescending(d => d.Total)
            .ToList();
    }

    public async Task<RecategorizeResultDto> RecategorizeAsync(RecategorizeRequest request, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Description);

        var changed = 0;
        foreach (var period in await billingPeriods.ListAsync(cancellationToken))
            changed += period.RecategorizeExpenses(request.Description, request.From, request.To);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return new RecategorizeResultDto(changed);
    }
}
