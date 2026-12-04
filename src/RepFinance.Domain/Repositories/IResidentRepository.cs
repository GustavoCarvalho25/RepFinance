using RepFinance.Domain.Entities;

namespace RepFinance.Domain.Repositories;

public interface IResidentRepository
{
    Task<Resident?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<Resident>> ListAsync(bool onlyActive = false, CancellationToken cancellationToken = default);

    void Add(Resident resident);
}
