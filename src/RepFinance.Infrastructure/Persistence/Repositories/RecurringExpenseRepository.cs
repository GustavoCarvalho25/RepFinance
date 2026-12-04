using Microsoft.EntityFrameworkCore;
using RepFinance.Domain.Entities;
using RepFinance.Domain.Repositories;

namespace RepFinance.Infrastructure.Persistence.Repositories;

internal sealed class RecurringExpenseRepository(RepFinanceDbContext context) : IRecurringExpenseRepository
{
    public Task<RecurringExpense?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.RecurringExpenses.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

    public async Task<IReadOnlyList<RecurringExpense>> ListAsync(bool onlyActive = false, CancellationToken cancellationToken = default) =>
        await context.RecurringExpenses
            .Where(r => !onlyActive || r.IsActive)
            .OrderBy(r => r.Description)
            .ToListAsync(cancellationToken);

    public void Add(RecurringExpense recurringExpense) => context.RecurringExpenses.Add(recurringExpense);

    public void Remove(RecurringExpense recurringExpense) => context.RecurringExpenses.Remove(recurringExpense);
}
