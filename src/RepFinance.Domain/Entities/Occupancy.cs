using RepFinance.Domain.ValueObjects;

namespace RepFinance.Domain.Entities;

/// <summary>
/// "Who lived in which room" for one billing period. It is a snapshot: names and the room score are
/// copied, so renaming a resident or re-scoring a room later never changes a past month's numbers.
/// </summary>
public sealed record Occupancy(
    Guid ResidentId,
    string ResidentName,
    Guid RoomId,
    string RoomName,
    RoomScore RoomScore);
