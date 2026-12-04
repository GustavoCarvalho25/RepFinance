using Ardalis.GuardClauses;
using RepFinance.Domain.Enums;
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

    /// <summary>How the rent is divided (the shared-area part only applies to <see cref="RentSplitRule.RoomScore"/>).</summary>
    public RentSplitRule RentRule { get; }

    /// <summary>How the other bills are divided.</summary>
    public BillsSplitRule BillsRule { get; }

    public BillingSettings(
        Percentage sharedAreaShare,
        Money kittyPerResident,
        RentSplitRule rentRule = RentSplitRule.RoomScore,
        BillsSplitRule billsRule = BillsSplitRule.Equal)
    {
        SharedAreaShare = Guard.Against.Null(sharedAreaShare, nameof(sharedAreaShare));

        if (kittyPerResident.IsNegative)
            throw new ArgumentOutOfRangeException(nameof(kittyPerResident), "Kitty cannot be negative.");

        KittyPerResident = kittyPerResident;
        RentRule = Guard.Against.EnumOutOfRange(rentRule, nameof(rentRule));
        BillsRule = Guard.Against.EnumOutOfRange(billsRule, nameof(billsRule));
    }

    /// <summary>Residents need a weight when the rent or the bills are split by weight.</summary>
    public bool UsesWeights => RentRule == RentSplitRule.Weight || BillsRule == BillsSplitRule.Weight;

    public static BillingSettings Default => new(Percentage.FromPercent(50m), new Money(10m));
}
