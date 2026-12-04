using RepFinance.Domain.Entities;

namespace RepFinance.Application.Rooms;

public sealed record RoomDto(Guid Id, string Name, decimal Score, int Capacity)
{
    public static RoomDto From(Room room) => new(room.Id, room.Name, room.Score.Value, room.Capacity);
}

public sealed record CreateRoomRequest(string Name, decimal Score, int Capacity);

public sealed record UpdateRoomRequest(string Name, decimal Score, int Capacity);
