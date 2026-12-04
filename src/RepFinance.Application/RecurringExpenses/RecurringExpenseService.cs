using RepFinance.Application.Common;
using RepFinance.Domain.Entities;
using RepFinance.Domain.Repositories;
using RepFinance.Domain.SeedWork;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Application.RecurringExpenses;

public sealed class RecurringExpenseService(IRecurringExpenseRepository recurringExpenses, IUnitOfWork unitOfWork)
{
    public async Task<IReadOnlyList<RecurringExpenseDto>> ListAsync(CancellationToken cancellationToken = default) =>
        (await recurringExpenses.ListAsync(cancellationToken: cancellationToken)).Select(RecurringExpenseDto.From).ToList();

    public async Task<RecurringExpenseDto> CreateAsync(SaveRecurringExpenseRequest request, CancellationToken cancellationToken = default)
    {
        var expense = new RecurringExpense(request.Description, request.Category, ToMoney(request.DefaultAmount));
        if (!request.IsActive)
            expense.Deactivate();

        recurringExpenses.Add(expense);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return RecurringExpenseDto.From(expense);
    }

    public async Task<RecurringExpenseDto> UpdateAsync(Guid id, SaveRecurringExpenseRequest request, CancellationToken cancellationToken = default)
    {
        var expense = await FindAsync(id, cancellationToken);

        expense.Update(request.Description, request.Category, ToMoney(request.DefaultAmount));
        if (request.IsActive) expense.Activate(); else expense.Deactivate();

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return RecurringExpenseDto.From(expense);
    }

    /// <summary>Removing does not touch months already opened: their expenses are copies.</summary>
    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        recurringExpenses.Remove(await FindAsync(id, cancellationToken));
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private static Money? ToMoney(decimal? amount) => amount is { } value ? new Money(value) : null;

    private async Task<RecurringExpense> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await recurringExpenses.GetByIdAsync(id, cancellationToken)
        ?? throw new NotFoundException($"Recurring expense {id} was not found.");
}
