using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Infrastructure.Persistence.Converters;

// Value converters translate a domain type into a database column type and back.
// The domain keeps its rich types (Money, RoomScore...); the database only sees numbers.
// They are registered once for the whole model in RepFinanceDbContext.ConfigureConventions.

public sealed class MoneyConverter() : ValueConverter<Money, decimal>(
    money => money.Amount,
    amount => new Money(amount));

public sealed class RoomScoreConverter() : ValueConverter<RoomScore, decimal>(
    score => score.Value,
    value => new RoomScore(value));

public sealed class PercentageConverter() : ValueConverter<Percentage, decimal>(
    percentage => percentage.Fraction,
    fraction => Percentage.FromFraction(fraction));

/// <summary>Stored as an int (2026-09 → 202609): one sortable column that is easy to index.</summary>
public sealed class ReferenceMonthConverter() : ValueConverter<ReferenceMonth, int>(
    month => (month.Year * 100) + month.Month,
    value => new ReferenceMonth(value / 100, value % 100));
