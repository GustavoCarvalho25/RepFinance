using RepFinance.Domain.Entities;
using RepFinance.Domain.Enums;
using RepFinance.Domain.Exceptions;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Domain.Tests.Entities;

/// <summary>Recurring bills without default amount (electricity, water) must be filled before publishing.</summary>
public class PendingExpenseTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);
    private readonly RecurringExpense _electricity = new("Luz", ExpenseCategory.Electricity);

    [Fact]
    public void ExpectExpense_ShouldShowItAsPending()
    {
        var period = NewPeriod();

        period.ExpectExpense(_electricity);

        period.PendingExpenses.Should().ContainSingle().Which.Description.Should().Be("Luz");
    }

    [Fact]
    public void Publish_WithPendingBill_ShouldThrowDomainException()
    {
        // Arrange
        var period = NewPeriod();
        period.ExpectExpense(_electricity);

        // Act
        var act = () => period.Publish(Now);

        // Assert
        act.Should().Throw<DomainException>().WithMessage("*pending*Luz*");
    }

    [Fact]
    public void FillPendingExpense_ShouldCreateTheExpenseAndClearThePending()
    {
        // Arrange
        var period = NewPeriod();
        period.ExpectExpense(_electricity);

        // Act
        var expense = period.FillPendingExpense(_electricity.Id, new Money(651.68m));
        period.Publish(Now);

        // Assert
        expense.Category.Should().Be(ExpenseCategory.Electricity);
        expense.Description.Should().Be("Luz");
        expense.RecurringExpenseId.Should().Be(_electricity.Id);
        period.PendingExpenses.Should().BeEmpty();
        period.Status.Should().Be(BillingPeriodStatus.Published);
    }

    [Fact]
    public void FillPendingExpense_FromBankStatement_ShouldKeepTheReference()
    {
        var period = NewPeriod();
        period.ExpectExpense(_electricity);

        var expense = period.FillPendingExpense(_electricity.Id, new Money(651.68m), externalReference: "pdf:abc");

        expense.Source.Should().Be(ExpenseSource.BankStatement);
        expense.ExternalReference.Should().Be("pdf:abc");
    }

    [Fact]
    public void RemovingTheFilledExpense_ShouldMakeTheBillPendingAgain()
    {
        // Arrange
        var period = NewPeriod();
        period.ExpectExpense(_electricity);
        var expense = period.FillPendingExpense(_electricity.Id, new Money(651.68m));

        // Act: typed the wrong value, removed it
        period.RemoveExpense(expense.Id);

        // Assert
        period.PendingExpenses.Should().ContainSingle();
    }

    [Fact]
    public void DismissExpectedExpense_ShouldAllowPublishing()
    {
        var period = NewPeriod();
        period.ExpectExpense(_electricity);

        period.DismissExpectedExpense(_electricity.Id); // no bill this month
        period.Publish(Now);

        period.Status.Should().Be(BillingPeriodStatus.Published);
    }

    [Fact]
    public void FillPendingExpense_ThatIsNotPending_ShouldThrowDomainException()
    {
        var period = NewPeriod();

        var act = () => period.FillPendingExpense(_electricity.Id, new Money(10m));

        act.Should().Throw<DomainException>().WithMessage("*not pending*");
    }

    private static BillingPeriod NewPeriod()
    {
        var period = new BillingPeriod(new ReferenceMonth(2026, 12), BillingSettings.Default);
        period.AssignResident(new Resident("Oscar"), new Room("Suíte", new RoomScore(9m), 2));
        period.AddExpense(ExpenseCategory.Rent, "Aluguel", new Money(1000m));
        return period;
    }
}
