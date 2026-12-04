using System.Globalization;

namespace RepFinance.Domain.ValueObjects;

/// <summary>
/// An amount in BRL. Always decimal (never double) so 0.1 + 0.2 is exactly 0.3.
/// It is a struct because default(Money) == R$ 0,00 is a meaningful value.
/// Intermediate results may keep more than 2 decimal places; call <see cref="RoundToCents"/> when a
/// value becomes something a person actually pays.
/// </summary>
public readonly record struct Money : IComparable<Money>
{
    private static readonly CultureInfo BrazilianCulture = CultureInfo.GetCultureInfo("pt-BR");

    public decimal Amount { get; }

    public Money(decimal amount) => Amount = amount;

    public static Money Zero => new(0m);

    public bool IsNegative => Amount < 0m;
    public bool IsZero => Amount == 0m;
    public bool IsPositive => Amount > 0m;
    public bool HasAtMostTwoDecimalPlaces => Amount == Math.Round(Amount, 2);

    public Money RoundToCents() => new(Math.Round(Amount, 2, MidpointRounding.AwayFromZero));

    public static Money operator +(Money left, Money right) => new(left.Amount + right.Amount);
    public static Money operator -(Money left, Money right) => new(left.Amount - right.Amount);
    public static Money operator -(Money value) => new(-value.Amount);
    public static Money operator *(Money value, decimal factor) => new(value.Amount * factor);

    public static Money operator /(Money value, decimal divisor)
    {
        if (divisor == 0m)
            throw new DivideByZeroException("Cannot divide money by zero.");

        return new(value.Amount / divisor);
    }

    public static bool operator >(Money left, Money right) => left.Amount > right.Amount;
    public static bool operator <(Money left, Money right) => left.Amount < right.Amount;
    public static bool operator >=(Money left, Money right) => left.Amount >= right.Amount;
    public static bool operator <=(Money left, Money right) => left.Amount <= right.Amount;

    public int CompareTo(Money other) => Amount.CompareTo(other.Amount);

    public override string ToString() => Amount.ToString("C", BrazilianCulture);
}

public static class MoneyExtensions
{
    public static Money Sum(this IEnumerable<Money> values) =>
        values.Aggregate(Money.Zero, (total, value) => total + value);

    public static Money Sum<T>(this IEnumerable<T> source, Func<T, Money> selector) =>
        source.Select(selector).Sum();
}
