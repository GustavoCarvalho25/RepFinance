using Ardalis.GuardClauses;
using RepFinance.Domain.SeedWork;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Domain.Entities;

public sealed class Room : Entity, IAggregateRoot
{
    public string Name { get; private set; }
    public RoomScore Score { get; private set; }
    public int Capacity { get; private set; }

    public Room(string name, RoomScore score, int capacity)
    {
        Name = Guard.Against.NullOrWhiteSpace(name, nameof(name)).Trim();
        Score = Guard.Against.Null(score, nameof(score));
        Capacity = Guard.Against.NegativeOrZero(capacity, nameof(capacity));
    }

    private Room()
    {
        Name = null!;
        Score = null!;
    }

    public void Rename(string name) =>
        Name = Guard.Against.NullOrWhiteSpace(name, nameof(name)).Trim();

    /// <summary>
    /// Changing the score only affects billing periods opened from now on: published periods keep
    /// the score they were calculated with (see <see cref="Occupancy"/>).
    /// </summary>
    public void ChangeScore(RoomScore score) =>
        Score = Guard.Against.Null(score, nameof(score));

    public void ChangeCapacity(int capacity) =>
        Capacity = Guard.Against.NegativeOrZero(capacity, nameof(capacity));
}
