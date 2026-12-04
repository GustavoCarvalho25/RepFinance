using RepFinance.Domain.Services;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Domain.Tests.Services;

public class CentAllocatorTests
{
    [Fact]
    public void Allocate_TenReaisForThreePeople_ShouldGiveTheExtraCentToTheFirst()
    {
        // Arrange
        var third = 10m / 3m;

        // Act
        var result = CentAllocator.Allocate(new Money(10m), [third, third, third]);

        // Assert
        result.Select(m => m.Amount).Should().Equal(3.34m, 3.33m, 3.33m);
    }

    [Fact]
    public void Allocate_ShouldGiveMissingCentsToTheLargestRemainders()
    {
        // Arrange: floors are 1,00 + 2,00 + 3,00 = 6,00 → 2 cents missing
        decimal[] shares = [1.001m, 2.009m, 3.0099m];

        // Act
        var result = CentAllocator.Allocate(new Money(6.02m), shares);

        // Assert: 2,009 and 3,0099 lost the most when rounded down
        result.Select(m => m.Amount).Should().Equal(1.00m, 2.01m, 3.01m);
    }

    [Theory]
    [InlineData(100.00, 3)]
    [InlineData(6475.16, 14)]
    [InlineData(0.05, 7)]
    [InlineData(1234.57, 9)]
    public void Allocate_ShouldAlwaysAddUpExactlyToTheTotal(decimal total, int people)
    {
        // Arrange
        var shares = Enumerable.Repeat(total / people, people).ToList();

        // Act
        var result = CentAllocator.Allocate(new Money(total), shares);

        // Assert
        result.Sum().Should().Be(new Money(total));
        result.Should().OnlyContain(m => m.HasAtMostTwoDecimalPlaces);
    }

    [Fact]
    public void Allocate_WhenSharesDoNotMatchTheTotal_ShouldThrow()
    {
        // Act
        var act = () => CentAllocator.Allocate(new Money(100m), [10m, 10m]);

        // Assert
        act.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Allocate_WhenTotalHasFractionsOfCents_ShouldThrow()
    {
        // Act
        var act = () => CentAllocator.Allocate(new Money(10.001m), [10.001m]);

        // Assert
        act.Should().Throw<ArgumentException>();
    }
}
