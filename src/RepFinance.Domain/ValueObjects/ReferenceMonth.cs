using Ardalis.GuardClauses;

namespace RepFinance.Domain.ValueObjects;

/// <summary>
/// The month a billing period refers to (e.g. 2026-09). Fixes the spreadsheet problem of
/// month columns without a year ("Julho" appeared five times).
/// It is a class (not a struct) so it is impossible to create an invalid default value (0000-00).
/// </summary>
public sealed record ReferenceMonth : IComparable<ReferenceMonth>
{
    public int Year { get; }
    public int Month { get; }

    public ReferenceMonth(int year, int month)
    {
        Guard.Against.OutOfRange(year, nameof(year), 2000, 2100);
        Guard.Against.OutOfRange(month, nameof(month), 1, 12);

        Year = year;
        Month = month;
    }

    public ReferenceMonth Next() => Month == 12 ? new(Year + 1, 1) : new(Year, Month + 1);

    public ReferenceMonth Previous() => Month == 1 ? new(Year - 1, 12) : new(Year, Month - 1);

    public int CompareTo(ReferenceMonth? other) =>
        other is null ? 1 : ToMonthIndex().CompareTo(other.ToMonthIndex());

    private int ToMonthIndex() => (Year * 12) + Month;

    public override string ToString() => $"{Year:D4}-{Month:D2}";
}
