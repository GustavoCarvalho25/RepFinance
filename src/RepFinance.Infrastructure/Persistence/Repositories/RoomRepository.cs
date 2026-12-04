using Microsoft.EntityFrameworkCore;
using RepFinance.Domain.Entities;
using RepFinance.Domain.Repositories;

namespace RepFinance.Infrastructure.Persistence.Repositories;

internal sealed class RoomRepository(RepFinanceDbContext context) : IRoomRepository
{
    public Task<Room?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Rooms.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

    public async Task<IReadOnlyList<Room>> ListAsync(CancellationToken cancellationToken = default) =>
        await context.Rooms.OrderBy(r => r.Name).ToListAsync(cancellationToken);

    public void Add(Room room) => context.Rooms.Add(room);
}
