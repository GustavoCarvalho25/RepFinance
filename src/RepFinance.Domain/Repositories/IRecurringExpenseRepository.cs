using RepFinance.Domain.Entities;

namespace RepFinance.Domain.Repositories;

public interface IRecurringExpenseRepository
{
    Task<RecurringExpense?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<RecurringExpense>> ListAsync(bool onlyActive = false, CancellationToken cancellationToken = default);

    void Add(RecurringExpense recurringExpense);

    void Remove(RecurringExpense recurringExpense);
}
