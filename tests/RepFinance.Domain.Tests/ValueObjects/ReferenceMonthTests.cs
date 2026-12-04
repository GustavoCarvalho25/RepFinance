using RepFinance.Domain.ValueObjects;

namespace RepFinance.Domain.Tests.ValueObjects;

public class ReferenceMonthTests
{
    [Fact]
    public void Next_FromDecember_ShouldGoToJanuaryOfNextYear()
    {
        new ReferenceMonth(2026, 12).Next().Should().Be(new ReferenceMonth(2027, 1));
    }

    [Fact]
    public void Previous_FromJanuary_ShouldGoToDecemberOfPreviousYear()
    {
        new ReferenceMonth(2027, 1).Previous().Should().Be(new ReferenceMonth(2026, 12));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(13)]
    public void Constructor_WithInvalidMonth_ShouldThrow(int month)
    {
        var act = () => new ReferenceMonth(2026, month);

        act.Should().Throw<ArgumentOutOfRangeException>().Which.ParamName.Should().Be("month");
    }

    [Fact]
    public void ToString_ShouldUseYearAndMonth()
    {
        new ReferenceMonth(2026, 9).ToString().Should().Be("2026-09");
    }

    [Fact]
    public void CompareTo_ShouldOrderChronologically()
    {
        var months = new[] { new ReferenceMonth(2026, 1), new ReferenceMonth(2025, 12), new ReferenceMonth(2026, 9) };

        months.Order().Should().Equal(new ReferenceMonth(2025, 12), new ReferenceMonth(2026, 1), new ReferenceMonth(2026, 9));
    }

    [Fact]
    public void Parse_ShouldReadTheUrlFormat()
    {
        ReferenceMonth.Parse("2026-09").Should().Be(new ReferenceMonth(2026, 9));
    }

    [Theory]
    [InlineData("2026-9")]
    [InlineData("2026-13")]
    [InlineData("09-2026")]
    [InlineData("setembro")]
    [InlineData("")]
    public void TryParse_WithInvalidValue_ShouldReturnFalse(string value)
    {
        ReferenceMonth.TryParse(value, out var month).Should().BeFalse();
        month.Should().BeNull();
    }
}
