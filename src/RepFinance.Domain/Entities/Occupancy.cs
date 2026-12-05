using RepFinance.Domain.ValueObjects;

namespace RepFinance.Domain.Entities;

/// <summary>
/// "Who lived in which room" for one billing period. It is a snapshot: names and the room score are
/// copied, so renaming a resident or re-scoring a room later never changes a past month's numbers.
/// </summary>
/// <param name="FixedAmount">What this resident pays of rent when the rule is <see cref="Enums.RentSplitRule.Fixed"/>.</param>
/// <param name="Weight">This resident's weight when the rent or the bills are split by weight.</param>
public sealed record Occupancy(
    Guid ResidentId,
    string ResidentName,
    Guid RoomId,
    string RoomName,
    RoomScore RoomScore,
    Money? FixedAmount = null,
    decimal? Weight = null);
