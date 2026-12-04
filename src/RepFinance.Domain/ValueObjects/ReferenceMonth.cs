using System.Diagnostics.CodeAnalysis;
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

    /// <summary>Parses "2026-09" (the format used in URLs, e.g. /api/billing-periods/2026-09).</summary>
    public static ReferenceMonth Parse(string value) =>
        TryParse(value, out var month)
            ? month
            : throw new ArgumentException($"'{value}' is not a valid month. Use the format yyyy-MM (e.g. 2026-09).", nameof(value));

    public static bool TryParse(string? value, [NotNullWhen(true)] out ReferenceMonth? month)
    {
        month = null;

        if (value is not { Length: 7 } || value[4] != '-')
            return false;

        if (!int.TryParse(value.AsSpan(0, 4), out var year) || !int.TryParse(value.AsSpan(5, 2), out var monthNumber))
            return false;

        if (year is < 2000 or > 2100 || monthNumber is < 1 or > 12)
            return false;

        month = new ReferenceMonth(year, monthNumber);
        return true;
    }

    public ReferenceMonth Next() => Month == 12 ? new(Year + 1, 1) : new(Year, Month + 1);

    public ReferenceMonth Previous() => Month == 1 ? new(Year - 1, 12) : new(Year, Month - 1);

    public ReferenceMonth AddMonths(int months)
    {
        var index = ToMonthIndex() - 1 + months;
        return new ReferenceMonth(index / 12, (index % 12) + 1);
    }

    public int CompareTo(ReferenceMonth? other) =>
        other is null ? 1 : ToMonthIndex().CompareTo(other.ToMonthIndex());

    private int ToMonthIndex() => (Year * 12) + Month;

    public override string ToString() => $"{Year:D4}-{Month:D2}";
}
