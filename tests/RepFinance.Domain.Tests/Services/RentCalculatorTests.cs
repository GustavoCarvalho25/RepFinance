using RepFinance.Domain.Entities;
using RepFinance.Domain.Exceptions;
using RepFinance.Domain.Services;
using RepFinance.Domain.Tests.Scenarios;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Domain.Tests.Services;

public class RentCalculatorTests
{
    private readonly September2026Scenario _september = new();

    /// <summary>
    /// "A Pagar" column of the spreadsheet for September/2026.
    /// Tyrone and Tiriça differ by R$ 0,01: the spreadsheet rounds each person on its own and
    /// collects R$ 6.475,14 for R$ 6.475,16 of expenses. The CentAllocator assigns those 2 missing cents.
    /// </summary>
    public static TheoryData<string, decimal, decimal> SeptemberExpectedValues => new()
    {
        // resident,  rent subtotal, amount due
        { "Oscar",   535.09m, 545.09m },
        { "Boli",    535.09m, 545.09m },
        { "Tonny",   497.06m, 271.96m },
        { "Buzz",    497.06m, 440.16m },
        { "Tyrone",  471.71m, 481.71m }, // spreadsheet: 481,70
        { "Tiriça",  471.71m, 461.71m }, // spreadsheet: 461,70
        { "Tete",    461.56m, 471.56m },
        { "Prima",   461.56m, 481.56m },
        { "Chedder", 461.56m, 474.12m },
        { "Graja",   481.21m, 491.21m },
        { "Noiva",   481.21m, 461.37m },
        { "Xinxila", 424.16m, 434.16m },
        { "DJ",      348.09m, 306.40m },
        { "Madruga", 348.09m, 295.19m },
    };

    [Theory]
    [MemberData(nameof(SeptemberExpectedValues))]
    public void Calculate_September2026_ShouldMatchSpreadsheet(string residentName, decimal expectedSubtotal, decimal expectedAmountDue)
    {
        // Arrange
        var input = _september.CalculationInputAsInSpreadsheet();

        // Act
        var statements = RentCalculator.Calculate(input);

        // Assert
        var statement = statements.Single(s => s.ResidentName == residentName);
        statement.RentSubtotal.Should().Be(new Money(expectedSubtotal));
        statement.AmountDue.Should().Be(new Money(expectedAmountDue));
    }

    [Fact]
    public void Calculate_September2026_SubtotalsShouldAddUpExactlyToExpenses()
    {
        // Arrange
        var input = _september.CalculationInputAsInSpreadsheet();

        // Act
        var statements = RentCalculator.Calculate(input);

        // Assert
        statements.Sum(s => s.RentSubtotal).Should().Be(new Money(6475.16m));
        statements.Sum(s => s.Kitty).Should().Be(new Money(140m));
        statements.Sum(s => s.AmountDue).Should().Be(new Money(6161.29m));
    }

    [Fact]
    public void Calculate_September2026_ShouldShowTheBreakdownOfEachStatement()
    {
        // Arrange
        var input = _september.CalculationInputAsInSpreadsheet();

        // Act
        var oscar = RentCalculator.Calculate(input).Single(s => s.ResidentName == "Oscar");

        // Assert: same columns as "Cálculo Final" in the spreadsheet
        oscar.SharedAreaShare.Should().Be(new Money(114.42m));
        oscar.RoomShare.Should().Be(new Money(187.00m));
        oscar.ExpensesShare.Should().Be(new Money(233.67m));
        oscar.Kitty.Should().Be(new Money(10m));
        oscar.RoomName.Should().Be("Suíte");
    }

    [Fact]
    public void Calculate_WhenAllRentIsSharedArea_EveryoneShouldPayTheSame()
    {
        // Arrange
        var input = _september.CalculationInputAsInSpreadsheet() with
        {
            Settings = new BillingSettings(Percentage.FromPercent(100m), Money.Zero),
            Adjustments = []
        };

        // Act
        var statements = RentCalculator.Calculate(input);

        // Assert: (3203,72 + 3271,44) / 14 = 462,5114… → everyone between 462,51 and 462,52
        statements.Select(s => s.RentSubtotal.Amount).Should().OnlyContain(v => v == 462.51m || v == 462.52m);
        statements.Sum(s => s.RentSubtotal).Should().Be(new Money(6475.16m));
    }

    [Fact]
    public void Calculate_WhenEveryOccupiedRoomHasScoreZero_ShouldThrowDomainException()
    {
        // Arrange
        var room = new Room("Sem nota", RoomScore.Zero, 2);
        var resident = new Resident("Fulano");
        var input = new RentCalculationInput(
            new Money(1000m),
            new Money(100m),
            [new Occupancy(resident.Id, resident.Name, room.Id, room.Name, room.Score)],
            BillingSettings.Default,
            [],
            new Dictionary<Guid, Money>());

        // Act
        var act = () => RentCalculator.Calculate(input);

        // Assert
        act.Should().Throw<DomainException>().WithMessage("*score greater than zero*");
    }

    [Fact]
    public void Calculate_WithoutResidents_ShouldThrowDomainException()
    {
        // Arrange
        var input = _september.CalculationInputAsInSpreadsheet() with { Occupancies = [] };

        // Act
        var act = () => RentCalculator.Calculate(input);

        // Assert
        act.Should().Throw<DomainException>();
    }
}
