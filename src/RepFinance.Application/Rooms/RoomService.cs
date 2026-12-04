using RepFinance.Application.Common;
using RepFinance.Domain.Entities;
using RepFinance.Domain.Repositories;
using RepFinance.Domain.SeedWork;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Application.Rooms;

public sealed class RoomService(IRoomRepository rooms, IUnitOfWork unitOfWork)
{
    public async Task<IReadOnlyList<RoomDto>> ListAsync(CancellationToken cancellationToken = default) =>
        (await rooms.ListAsync(cancellationToken)).Select(RoomDto.From).ToList();

    public async Task<RoomDto> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        RoomDto.From(await FindAsync(id, cancellationToken));

    public async Task<RoomDto> CreateAsync(CreateRoomRequest request, CancellationToken cancellationToken = default)
    {
        var room = new Room(request.Name, new RoomScore(request.Score), request.Capacity);

        rooms.Add(room);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return RoomDto.From(room);
    }

    /// <summary>Only affects billing periods opened from now on (each period keeps its own snapshot).</summary>
    public async Task<RoomDto> UpdateAsync(Guid id, UpdateRoomRequest request, CancellationToken cancellationToken = default)
    {
        var room = await FindAsync(id, cancellationToken);

        room.Rename(request.Name);
        room.ChangeScore(new RoomScore(request.Score));
        room.ChangeCapacity(request.Capacity);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return RoomDto.From(room);
    }

    private async Task<Room> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await rooms.GetByIdAsync(id, cancellationToken)
        ?? throw new NotFoundException($"Room {id} was not found.");
}
