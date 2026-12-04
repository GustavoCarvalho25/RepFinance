using RepFinance.Domain.Entities;

namespace RepFinance.Domain.Repositories;

public interface IRoomRepository
{
    Task<Room?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Room>> ListAsync(CancellationToken cancellationToken = default);

    void Add(Room room);
}
