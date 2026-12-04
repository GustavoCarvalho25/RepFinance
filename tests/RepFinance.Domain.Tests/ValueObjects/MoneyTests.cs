using RepFinance.Domain.ValueObjects;

namespace RepFinance.Domain.Tests.ValueObjects;

public class MoneyTests
{
    [Fact]
    public void Addition_ShouldBeExact()
    {
        // With double, 0.1 + 0.2 = 0.30000000000000004. Money uses decimal.
        (new Money(0.1m) + new Money(0.2m)).Should().Be(new Money(0.3m));
    }

    [Theory]
    [InlineData(1.005, 1.01)]
    [InlineData(1.004, 1.00)]
    [InlineData(-1.005, -1.01)]
    public void RoundToCents_ShouldRoundHalfAwayFromZero(decimal value, decimal expected)
    {
        new Money(value).RoundToCents().Should().Be(new Money(expected));
    }

    [Fact]
    public void Sum_ShouldAddAllValues()
    {
        Money[] values = [new(10m), new(20.50m), new(0.25m)];

        values.Sum().Should().Be(new Money(30.75m));
    }

    [Fact]
    public void Equality_ShouldIgnoreTrailingZeros()
    {
        new Money(10m).Should().Be(new Money(10.00m));
    }

    [Fact]
    public void Divide_ByZero_ShouldThrow()
    {
        var act = () => new Money(10m) / 0m;

        act.Should().Throw<DivideByZeroException>();
    }
}
