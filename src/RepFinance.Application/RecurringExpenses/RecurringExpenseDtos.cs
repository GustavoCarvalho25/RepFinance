using RepFinance.Domain.Entities;
using RepFinance.Domain.Enums;

namespace RepFinance.Application.RecurringExpenses;

/// <param name="DefaultAmount">Null when the amount changes every month (the bill becomes pending when the month opens).</param>
public sealed record RecurringExpenseDto(Guid Id, string Description, string Category, decimal? DefaultAmount, bool IsActive)
{
    public static RecurringExpenseDto From(RecurringExpense expense) => new(
        expense.Id, expense.Description, expense.Category.ToString(), expense.DefaultAmount?.Amount, expense.IsActive);
}

/// <param name="DefaultAmount">Leave empty (or 0) for bills that change every month, like electricity and water.</param>
public sealed record SaveRecurringExpenseRequest(string Description, ExpenseCategory Category, decimal? DefaultAmount = null, bool IsActive = true);
