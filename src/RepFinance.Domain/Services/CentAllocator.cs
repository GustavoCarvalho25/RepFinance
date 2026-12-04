using RepFinance.Domain.ValueObjects;

namespace RepFinance.Domain.Services;

/// <summary>
/// Turns exact shares (with many decimal places) into amounts in cents that add up EXACTLY to the total.
///
/// Rounding each share on its own leaks money: in Sept/2026 the 14 rounded shares added up to
/// R$ 6.475,14 while the expenses were R$ 6.475,16. This uses the largest remainder method:
///   1. round every share down to the cent;
///   2. the cents still missing go, one each, to the shares that lost the most in step 1.
/// Nobody pays more than one cent above their exact share.
/// </summary>
public static class CentAllocator
{
    private const decimal Cent = 0.01m;

    public static IReadOnlyList<Money> Allocate(Money total, IReadOnlyList<decimal> exactShares)
    {
        ArgumentNullException.ThrowIfNull(exactShares);

        if (exactShares.Count == 0)
            throw new ArgumentException("At least one share is required.", nameof(exactShares));

        if (!total.HasAtMostTwoDecimalPlaces)
            throw new ArgumentException("Total must be expressed in cents.", nameof(total));

        var allocated = exactShares.Select(FloorToCent).ToArray();
        var missingCents = (int)Math.Round((total.Amount - allocated.Sum()) / Cent);

        if (missingCents < 0 || missingCents > exactShares.Count)
            throw new InvalidOperationException(
                $"Shares add up to {exactShares.Sum():0.####}, which does not match the total {total.Amount:0.00}.");

        var sharesThatLostMost = exactShares
            .Select((share, index) => (Index: index, Remainder: share - allocated[index]))
            .OrderByDescending(item => item.Remainder)
            .ThenBy(item => item.Index) // deterministic tie-break: same input, same output
            .Take(missingCents);

        foreach (var (index, _) in sharesThatLostMost)
            allocated[index] += Cent;

        return allocated.Select(amount => new Money(amount)).ToList();
    }

    private static decimal FloorToCent(decimal value) => Math.Floor(value / Cent) * Cent;
}
