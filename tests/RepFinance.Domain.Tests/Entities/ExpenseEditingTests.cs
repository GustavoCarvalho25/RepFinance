using RepFinance.Domain.Entities;
using RepFinance.Domain.Enums;
using RepFinance.Domain.Exceptions;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Domain.Tests.Entities;

public class ExpenseEditingTests
{
    private static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void UpdateExpense_ShouldChangeEveryField()
    {
        // Arrange: opened with the recurring default of R$ 120 for internet
        var (period, oscar) = NewPeriod();
        var internet = period.AddExpense(ExpenseCategory.Internet, "Vivo", new Money(120m), source: ExpenseSource.Recurring);

        // Act: this month the bill came different and Oscar paid it
        period.UpdateExpense(internet.Id, ExpenseCategory.Internet, "Vivo (dezembro)", new Money(122.55m), oscar.Id);

        // Assert
        var updated = period.Expenses.Single();
        updated.Amount.Should().Be(new Money(122.55m));
        updated.Description.Should().Be("Vivo (dezembro)");
        updated.PaidByResidentId.Should().Be(oscar.Id);
        updated.Source.Should().Be(ExpenseSource.Recurring);
    }

    [Fact]
    public void UpdateExpense_AfterPublishing_ShouldThrowDomainException()
    {
        // Arrange
        var (period, _) = NewPeriod();
        period.AddExpense(ExpenseCategory.Rent, "Aluguel", new Money(1000m));
        var water = period.AddExpense(ExpenseCategory.Water, "Água", new Money(100m));
        period.Publish(Now);

        // Act
        var act = () => period.UpdateExpense(water.Id, ExpenseCategory.Water, "Água", new Money(90m), null);

        // Assert
        act.Should().Throw<DomainException>().WithMessage("*Published*");
    }

    [Fact]
    public void UpdateExpense_WithUnknownId_ShouldThrowDomainException()
    {
        var (period, _) = NewPeriod();

        var act = () => period.UpdateExpense(Guid.NewGuid(), ExpenseCategory.Water, "Água", new Money(90m), null);

        act.Should().Throw<DomainException>().WithMessage("*not found*");
    }

    [Fact]
    public void AddExpense_WithSameExternalReferenceTwice_ShouldThrowDomainException()
    {
        // Arrange
        var (period, _) = NewPeriod();
        period.AddExpense(ExpenseCategory.Electricity, "CPFL", new Money(651.68m), source: ExpenseSource.BankStatement, externalReference: "abc123");

        // Act
        var act = () => period.AddExpense(ExpenseCategory.Electricity, "CPFL", new Money(651.68m), source: ExpenseSource.BankStatement, externalReference: "abc123");

        // Assert
        act.Should().Throw<DomainException>().WithMessage("*already imported*");
    }

    private static (BillingPeriod Period, Resident Resident) NewPeriod()
    {
        var period = new BillingPeriod(new ReferenceMonth(2026, 12), BillingSettings.Default);
        var oscar = new Resident("Oscar");
        period.AssignResident(oscar, new Room("Suíte", new RoomScore(9m), 2));
        return (period, oscar);
    }
}
