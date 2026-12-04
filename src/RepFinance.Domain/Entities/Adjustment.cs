using Ardalis.GuardClauses;
using RepFinance.Domain.Enums;
using RepFinance.Domain.SeedWork;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Domain.Entities;

/// <summary>A manual change to one resident's statement: a fine or a discount, always with a reason.</summary>
public sealed class Adjustment : Entity
{
    public Guid ResidentId { get; private set; }
    public AdjustmentType Type { get; private set; }

    /// <summary>Always positive. <see cref="Type"/> decides whether it adds or subtracts.</summary>
    public Money Amount { get; private set; }

    public string Reason { get; private set; }

    internal Adjustment(Guid residentId, AdjustmentType type, Money amount, string reason)
    {
        Guard.Against.Default(residentId, nameof(residentId));
        Guard.Against.EnumOutOfRange(type, nameof(type));

        if (!amount.IsPositive)
            throw new ArgumentOutOfRangeException(nameof(amount), "Adjustment amount must be greater than zero.");

        if (!amount.HasAtMostTwoDecimalPlaces)
            throw new ArgumentException("Adjustment amount must have at most two decimal places.", nameof(amount));

        ResidentId = residentId;
        Type = type;
        Amount = amount;
        Reason = Guard.Against.NullOrWhiteSpace(reason, nameof(reason)).Trim();
    }

    private Adjustment() => Reason = null!;
}
