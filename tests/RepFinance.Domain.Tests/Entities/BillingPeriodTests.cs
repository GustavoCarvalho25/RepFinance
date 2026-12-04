using RepFinance.Domain.Entities;
using RepFinance.Domain.Enums;
using RepFinance.Domain.Exceptions;
using RepFinance.Domain.Tests.Scenarios;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Domain.Tests.Entities;

public class BillingPeriodTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 1, 12, 0, 0, TimeSpan.FromHours(-3));

    private readonly September2026Scenario _september = new();

    [Fact]
    public void PreviewStatements_WithItemizedExpenses_ShouldReimburseWhoPaidAutomatically()
    {
        // Arrange
        var period = _september.BillingPeriodWithItemizedExpenses();

        // Act
        var statements = period.PreviewStatements();

        // Assert
        StatementOf(statements, "Tonny").Reimbursements.Should().Be(new Money(235.10m));
        StatementOf(statements, "DJ").Reimbursements.Should().Be(new Money(51.69m));

        // The spreadsheet discounted only R$ 20,00 (Tiriça) and R$ 29,84 (Noiva):
        StatementOf(statements, "Tiriça").Reimbursements.Should().Be(new Money(38.98m)); // 18,98 + 20,00
        StatementOf(statements, "Noiva").Reimbursements.Should().Be(new Money(49.84m));  // 29,84 + 20,00 (Uber)
    }

    [Fact]
    public void PreviewStatements_WithItemizedExpenses_ShouldSplitTheSameTotalsAsTheSpreadsheet()
    {
        // Arrange
        var period = _september.BillingPeriodWithItemizedExpenses();

        // Act
        var statements = period.PreviewStatements();

        // Assert
        period.Rent.Should().Be(new Money(3203.72m));
        period.SharedExpenses.Should().Be(new Money(3271.44m));
        statements.Sum(s => s.RentSubtotal).Should().Be(period.TotalExpenses);
        StatementOf(statements, "Oscar").AmountDue.Should().Be(new Money(545.09m));
        StatementOf(statements, "Buzz").AmountDue.Should().Be(new Money(440.16m));
        StatementOf(statements, "Tiriça").AmountDue.Should().Be(new Money(442.73m));
        StatementOf(statements, "Noiva").AmountDue.Should().Be(new Money(441.37m));
    }

    [Fact]
    public void Publish_ShouldFreezeStatementsAndBlockChanges()
    {
        // Arrange
        var period = _september.BillingPeriodWithItemizedExpenses();

        // Act
        period.Publish(Now);

        // Assert
        period.Status.Should().Be(BillingPeriodStatus.Published);
        period.PublishedAt.Should().Be(Now);
        period.Statements.Should().HaveCount(14);

        var addExpense = () => period.AddExpense(ExpenseCategory.Other, "Pizza", new Money(50m));
        addExpense.Should().Throw<DomainException>().WithMessage("*Published*");
    }

    [Fact]
    public void Publish_WithoutRent_ShouldThrowDomainException()
    {
        // Arrange
        var period = NewPeriodWithOneResident(out _);
        period.AddExpense(ExpenseCategory.Water, "Água", new Money(100m));

        // Act
        var act = () => period.Publish(Now);

        // Assert
        act.Should().Throw<DomainException>().WithMessage("*rent*");
    }

    [Fact]
    public void Reopen_ShouldDiscardStatementsAndAllowChangesAgain()
    {
        // Arrange
        var period = _september.BillingPeriodWithItemizedExpenses();
        period.Publish(Now);

        // Act
        period.Reopen();
        period.AddExpense(ExpenseCategory.Other, "Esquecido", new Money(14m));

        // Assert
        period.Status.Should().Be(BillingPeriodStatus.Open);
        period.Statements.Should().BeEmpty();
        period.PublishedAt.Should().BeNull();
    }

    [Fact]
    public void AssignResident_Twice_ShouldThrowDomainException()
    {
        // Arrange
        var period = NewPeriodWithOneResident(out var resident);
        var anotherRoom = new Room("Outro", new RoomScore(5m), 2);

        // Act
        var act = () => period.AssignResident(resident, anotherRoom);

        // Assert
        act.Should().Throw<DomainException>().WithMessage("*already assigned*");
    }

    [Fact]
    public void AssignResident_WhenRoomIsFull_ShouldThrowDomainException()
    {
        // Arrange
        var period = new BillingPeriod(new ReferenceMonth(2026, 10), BillingSettings.Default);
        var smallRoom = new Room("Quartozinha", new RoomScore(2m), capacity: 1);
        period.AssignResident(new Resident("Xinxila"), smallRoom);

        // Act
        var act = () => period.AssignResident(new Resident("Novato"), smallRoom);

        // Assert
        act.Should().Throw<DomainException>().WithMessage("*full*");
    }

    [Fact]
    public void AssignResident_Inactive_ShouldThrowDomainException()
    {
        // Arrange
        var period = new BillingPeriod(new ReferenceMonth(2026, 10), BillingSettings.Default);
        var formerResident = new Resident("Cadu");
        formerResident.Deactivate();

        // Act
        var act = () => period.AssignResident(formerResident, new Room("Suíte", new RoomScore(9m), 2));

        // Assert
        act.Should().Throw<DomainException>().WithMessage("*not an active resident*");
    }

    [Fact]
    public void AddExpense_PaidBySomeoneWhoDoesNotLiveInTheHouse_ShouldThrowDomainException()
    {
        // Arrange
        var period = NewPeriodWithOneResident(out _);
        var visitor = new Resident("Visita");

        // Act
        var act = () => period.AddExpense(ExpenseCategory.Groceries, "Compras", new Money(30m), visitor.Id);

        // Assert
        act.Should().Throw<DomainException>();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-10)]
    public void AddExpense_WithAmountNotPositive_ShouldThrow(decimal amount)
    {
        // Arrange
        var period = NewPeriodWithOneResident(out _);

        // Act
        var act = () => period.AddExpense(ExpenseCategory.Water, "Água", new Money(amount));

        // Assert
        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Fact]
    public void UnassignResident_WithExpensesPaidByThem_ShouldThrowDomainException()
    {
        // Arrange
        var period = NewPeriodWithOneResident(out var resident);
        period.AddExpense(ExpenseCategory.Groceries, "Compras", new Money(30m), resident.Id);

        // Act
        var act = () => period.UnassignResident(resident.Id);

        // Assert
        act.Should().Throw<DomainException>().WithMessage("*Remove the expenses*");
    }

    [Fact]
    public void Occupancy_ShouldKeepTheRoomScoreFromWhenItWasAssigned()
    {
        // Arrange
        var period = new BillingPeriod(new ReferenceMonth(2026, 10), BillingSettings.Default);
        var room = new Room("Suíte", new RoomScore(8m), 2);
        period.AssignResident(new Resident("Oscar"), room);

        // Act: re-scoring the room today must not rewrite this month
        room.ChangeScore(new RoomScore(3m));

        // Assert
        period.Occupancies.Single().RoomScore.Should().Be(new RoomScore(8m));
    }

    private static BillingPeriod NewPeriodWithOneResident(out Resident resident)
    {
        var period = new BillingPeriod(new ReferenceMonth(2026, 10), BillingSettings.Default);
        resident = new Resident("Oscar");
        period.AssignResident(resident, new Room("Suíte", new RoomScore(8m), 2));
        return period;
    }

    private static ResidentStatement StatementOf(IEnumerable<ResidentStatement> statements, string residentName) =>
        statements.Single(s => s.ResidentName == residentName);
}
