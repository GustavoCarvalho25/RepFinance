using Ardalis.GuardClauses;
using RepFinance.Domain.Enums;
using RepFinance.Domain.Exceptions;
using RepFinance.Domain.SeedWork;
using RepFinance.Domain.Services;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Domain.Entities;

/// <summary>
/// One month of house bills ("competência"). It is the aggregate root: expenses, occupancies,
/// adjustments and statements only change through its methods, so the rules below can never be skipped:
///   • nothing changes after publishing (unless it is explicitly reopened);
///   • a resident appears at most once, and a room never exceeds its capacity;
///   • expenses paid by a resident and adjustments must refer to someone who lives in the house that month.
/// </summary>
public sealed class BillingPeriod : Entity, IAggregateRoot
{
    // Private lists + read-only views: code outside can read, but only these methods can change them.
    private readonly List<Expense> _expenses = [];
    private readonly List<Occupancy> _occupancies = [];
    private readonly List<Adjustment> _adjustments = [];
    private readonly List<ResidentStatement> _statements = [];
    private readonly List<ExpectedExpense> _expectedExpenses = [];

    public ReferenceMonth ReferenceMonth { get; private set; }
    public BillingPeriodStatus Status { get; private set; }
    public BillingSettings Settings { get; private set; }
    public DateTimeOffset? PublishedAt { get; private set; }

    public IReadOnlyCollection<Expense> Expenses => _expenses.AsReadOnly();
    public IReadOnlyCollection<Occupancy> Occupancies => _occupancies.AsReadOnly();
    public IReadOnlyCollection<Adjustment> Adjustments => _adjustments.AsReadOnly();

    /// <summary>Recurring bills without default amount that this month waits for (pending or already filled).</summary>
    public IReadOnlyCollection<ExpectedExpense> ExpectedExpenses => _expectedExpenses.AsReadOnly();

    /// <summary>Expected bills that still have no expense. Publishing is blocked while there is any.</summary>
    public IReadOnlyList<ExpectedExpense> PendingExpenses =>
        _expectedExpenses.Where(x => !_expenses.Any(e => e.RecurringExpenseId == x.RecurringExpenseId)).ToList();

    /// <summary>Empty while open. Filled (and frozen) when the period is published.</summary>
    public IReadOnlyCollection<ResidentStatement> Statements => _statements.AsReadOnly();

    public Money Rent => _expenses.Where(e => e.IsRent).Sum(e => e.Amount);
    public Money SharedExpenses => _expenses.Where(e => !e.IsRent).Sum(e => e.Amount);
    public Money TotalExpenses => Rent + SharedExpenses;

    public BillingPeriod(ReferenceMonth referenceMonth, BillingSettings settings)
    {
        ReferenceMonth = Guard.Against.Null(referenceMonth, nameof(referenceMonth));
        Settings = Guard.Against.Null(settings, nameof(settings));
        Status = BillingPeriodStatus.Open;
    }

    private BillingPeriod()
    {
        ReferenceMonth = null!;
        Settings = null!;
    }

    public void AssignResident(Resident resident, Room room)
    {
        Guard.Against.Null(resident, nameof(resident));
        Guard.Against.Null(room, nameof(room));
        EnsureIsOpen();

        if (!resident.IsActive)
            throw new DomainException($"{resident.Name} is not an active resident.");

        if (IsOccupant(resident.Id))
            throw new DomainException($"{resident.Name} is already assigned to a room in {ReferenceMonth}.");

        var peopleInRoom = _occupancies.Count(o => o.RoomId == room.Id);
        if (peopleInRoom >= room.Capacity)
            throw new DomainException($"{room.Name} is full (capacity {room.Capacity}).");

        _occupancies.Add(new Occupancy(resident.Id, resident.Name, room.Id, room.Name, room.Score));
    }

    public void UnassignResident(Guid residentId)
    {
        EnsureIsOpen();

        var occupancy = _occupancies.FirstOrDefault(o => o.ResidentId == residentId)
            ?? throw new DomainException("Resident is not assigned in this billing period.");

        var hasEntries = _expenses.Any(e => e.PaidByResidentId == residentId)
            || _adjustments.Any(a => a.ResidentId == residentId);

        if (hasEntries)
            throw new DomainException(
                $"Remove the expenses and adjustments of {occupancy.ResidentName} before unassigning them.");

        _occupancies.Remove(occupancy);
    }

    public Expense AddExpense(
        ExpenseCategory category,
        string description,
        Money amount,
        Guid? paidByResidentId = null,
        ExpenseSource source = ExpenseSource.Manual,
        string? externalReference = null,
        Guid? recurringExpenseId = null)
    {
        EnsureIsOpen();
        EnsurePayerLivesHere(paidByResidentId);

        if (externalReference is not null && _expenses.Any(e => e.ExternalReference == externalReference.Trim()))
            throw new DomainException("This bank statement line was already imported in this billing period.");

        var expense = new Expense(category, description, amount, paidByResidentId, source, externalReference, recurringExpenseId);
        _expenses.Add(expense);
        return expense;
    }

    /// <summary>Registers a recurring bill without default amount: it shows as pending until filled.</summary>
    public void ExpectExpense(RecurringExpense recurringExpense)
    {
        Guard.Against.Null(recurringExpense, nameof(recurringExpense));
        EnsureIsOpen();

        if (_expectedExpenses.Any(x => x.RecurringExpenseId == recurringExpense.Id))
            return;

        _expectedExpenses.Add(new ExpectedExpense(recurringExpense.Id, recurringExpense.Description, recurringExpense.Category));
    }

    /// <summary>
    /// Informs this month's amount of a pending bill (typed in the modal, or taken from a bank statement line).
    /// If the expense is removed later, the bill becomes pending again.
    /// </summary>
    public Expense FillPendingExpense(Guid recurringExpenseId, Money amount, Guid? paidByResidentId = null, string? externalReference = null)
    {
        var pending = PendingExpenses.FirstOrDefault(x => x.RecurringExpenseId == recurringExpenseId)
            ?? throw new DomainException("This bill is not pending in this billing period.");

        return AddExpense(
            pending.Category,
            pending.Description,
            amount,
            paidByResidentId,
            externalReference is null ? ExpenseSource.Recurring : ExpenseSource.BankStatement,
            externalReference,
            recurringExpenseId);
    }

    /// <summary>"This bill did not come this month": stops waiting for it.</summary>
    public void DismissExpectedExpense(Guid recurringExpenseId)
    {
        EnsureIsOpen();

        var expected = _expectedExpenses.FirstOrDefault(x => x.RecurringExpenseId == recurringExpenseId)
            ?? throw new DomainException("This bill is not expected in this billing period.");

        _expectedExpenses.Remove(expected);
    }

    public Expense UpdateExpense(Guid expenseId, ExpenseCategory category, string description, Money amount, Guid? paidByResidentId)
    {
        EnsureIsOpen();
        EnsurePayerLivesHere(paidByResidentId);

        var expense = _expenses.FirstOrDefault(e => e.Id == expenseId)
            ?? throw new DomainException("Expense not found in this billing period.");

        expense.Update(category, description, amount, paidByResidentId);
        return expense;
    }

    public void RemoveExpense(Guid expenseId)
    {
        EnsureIsOpen();

        var expense = _expenses.FirstOrDefault(e => e.Id == expenseId)
            ?? throw new DomainException("Expense not found in this billing period.");

        _expenses.Remove(expense);
    }

    public Adjustment AddAdjustment(Guid residentId, AdjustmentType type, Money amount, string reason)
    {
        EnsureIsOpen();

        if (!IsOccupant(residentId))
            throw new DomainException("Adjustments can only be given to residents assigned to this billing period.");

        var adjustment = new Adjustment(residentId, type, amount, reason);
        _adjustments.Add(adjustment);
        return adjustment;
    }

    public void RemoveAdjustment(Guid adjustmentId)
    {
        EnsureIsOpen();

        var adjustment = _adjustments.FirstOrDefault(a => a.Id == adjustmentId)
            ?? throw new DomainException("Adjustment not found in this billing period.");

        _adjustments.Remove(adjustment);
    }

    /// <summary>Calculates the statements without changing anything. Use it to review before publishing.</summary>
    public IReadOnlyList<ResidentStatement> PreviewStatements() => RentCalculator.Calculate(BuildCalculationInput());

    /// <summary>Freezes the statements: from now on this is what each resident owes for the month.</summary>
    public void Publish(DateTimeOffset publishedAt)
    {
        EnsureIsOpen();

        if (!Rent.IsPositive)
            throw new DomainException($"Add the rent expense before publishing {ReferenceMonth}.");

        var pending = PendingExpenses;
        if (pending.Count > 0)
            throw new DomainException(
                $"Fill in the pending bills before publishing: {string.Join(", ", pending.Select(p => p.Description))}.");

        var statements = PreviewStatements();

        _statements.Clear();
        _statements.AddRange(statements);
        Status = BillingPeriodStatus.Published;
        PublishedAt = publishedAt.ToUniversalTime(); // stored as UTC; convert to local time only for display
    }

    /// <summary>Undo a publish to fix a mistake. Statements are discarded and recalculated on the next publish.</summary>
    public void Reopen()
    {
        if (Status != BillingPeriodStatus.Published)
            throw new DomainException($"Only published billing periods can be reopened ({ReferenceMonth} is {Status}).");

        _statements.Clear();
        Status = BillingPeriodStatus.Open;
        PublishedAt = null;
    }

    private RentCalculationInput BuildCalculationInput()
    {
        var reimbursements = _expenses
            .Where(e => e.PaidByResidentId.HasValue)
            .GroupBy(e => e.PaidByResidentId!.Value)
            .ToDictionary(group => group.Key, group => group.Sum(e => e.Amount));

        return new RentCalculationInput(
            Rent: Rent,
            SharedExpenses: SharedExpenses,
            Occupancies: _occupancies,
            Settings: Settings,
            Adjustments: _adjustments,
            ReimbursementsByResident: reimbursements);
    }

    private bool IsOccupant(Guid residentId) => _occupancies.Any(o => o.ResidentId == residentId);

    private void EnsurePayerLivesHere(Guid? paidByResidentId)
    {
        if (paidByResidentId is { } residentId && !IsOccupant(residentId))
            throw new DomainException("Expenses can only be paid by residents assigned to this billing period.");
    }

    private void EnsureIsOpen()
    {
        if (Status != BillingPeriodStatus.Open)
            throw new DomainException($"Billing period {ReferenceMonth} is {Status} and can no longer be changed.");
    }
}
