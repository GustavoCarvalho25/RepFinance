using RepFinance.Domain.ValueObjects;

namespace RepFinance.Domain.Tests.ValueObjects;

public class PercentageAndRoomScoreTests
{
    [Fact]
    public void Percentage_FromPercent_ShouldStoreFraction()
    {
        Percentage.FromPercent(50m).Fraction.Should().Be(0.5m);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(101)]
    public void Percentage_OutOfRange_ShouldThrow(decimal percent)
    {
        var act = () => Percentage.FromPercent(percent);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(10.1)]
    public void RoomScore_OutOfRange_ShouldThrow(decimal value)
    {
        var act = () => new RoomScore(value);

        act.Should().Throw<ArgumentOutOfRangeException>();
    }
}
