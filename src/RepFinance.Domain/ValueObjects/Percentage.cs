using Ardalis.GuardClauses;

namespace RepFinance.Domain.ValueObjects;

/// <summary>
/// A share between 0% and 100%, stored as a fraction (0.5 = 50%).
/// The factory methods make the unit explicit, so nobody passes 50 meaning 0.5.
/// </summary>
public sealed record Percentage
{
    public decimal Fraction { get; }

    private Percentage(decimal fraction)
    {
        Guard.Against.OutOfRange(fraction, nameof(fraction), 0m, 1m);
        Fraction = fraction;
    }

    public static Percentage FromFraction(decimal fraction) => new(fraction);

    public static Percentage FromPercent(decimal percent) => new(percent / 100m);

    public Percentage Complement() => new(1m - Fraction);

    public override string ToString() => $"{Fraction * 100m:0.##}%";
}
