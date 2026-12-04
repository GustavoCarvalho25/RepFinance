using RepFinance.Domain.Entities;
using RepFinance.Domain.Enums;

namespace RepFinance.Application.RecurringExpenses;

public sealed record RecurringExpenseDto(Guid Id, string Description, string Category, decimal DefaultAmount, bool IsActive)
{
    public static RecurringExpenseDto From(RecurringExpense expense) => new(
        expense.Id, expense.Description, expense.Category.ToString(), expense.DefaultAmount.Amount, expense.IsActive);
}

public sealed record SaveRecurringExpenseRequest(string Description, ExpenseCategory Category, decimal DefaultAmount, bool IsActive = true);
