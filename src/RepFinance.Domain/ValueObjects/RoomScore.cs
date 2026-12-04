using Ardalis.GuardClauses;

namespace RepFinance.Domain.ValueObjects;

/// <summary>
/// How good a room is, from 0 to 10. Better rooms pay a bigger part of the rent.
/// </summary>
public sealed record RoomScore
{
    public const decimal MinValue = 0m;
    public const decimal MaxValue = 10m;

    public decimal Value { get; }

    public RoomScore(decimal value)
    {
        Guard.Against.OutOfRange(value, nameof(value), MinValue, MaxValue);
        Value = value;
    }

    public static RoomScore Zero => new(0m);

    public override string ToString() => Value.ToString("0.##");
}
