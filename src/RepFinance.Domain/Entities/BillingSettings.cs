using Ardalis.GuardClauses;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Domain.Entities;

/// <summary>
/// The house rules used to split the rent. Copied into each billing period, so changing the
/// rules later does not rewrite history.
/// </summary>
public sealed record BillingSettings
{
    /// <summary>Part of the rent split equally among everyone ("Valor das áreas compartilhadas" = 50%).</summary>
    public Percentage SharedAreaShare { get; }

    /// <summary>Fixed amount each resident adds to the house fund every month ("Caixinha").</summary>
    public Money KittyPerResident { get; }

    public BillingSettings(Percentage sharedAreaShare, Money kittyPerResident)
    {
        SharedAreaShare = Guard.Against.Null(sharedAreaShare, nameof(sharedAreaShare));

        if (kittyPerResident.IsNegative)
            throw new ArgumentOutOfRangeException(nameof(kittyPerResident), "Kitty cannot be negative.");

        KittyPerResident = kittyPerResident;
    }

    public static BillingSettings Default => new(Percentage.FromPercent(50m), new Money(10m));
}
