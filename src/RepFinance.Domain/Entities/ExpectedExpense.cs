using RepFinance.Domain.Enums;

namespace RepFinance.Domain.Entities;

/// <summary>
/// A recurring bill without a default amount that this month is waiting for (e.g. "Luz").
/// It is PENDING while no expense of the month points to it (<see cref="Expense.RecurringExpenseId"/>).
/// </summary>
public sealed record ExpectedExpense(Guid RecurringExpenseId, string Description, ExpenseCategory Category);
