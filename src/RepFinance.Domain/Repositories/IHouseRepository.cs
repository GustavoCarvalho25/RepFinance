using RepFinance.Domain.Entities;

namespace RepFinance.Domain.Repositories;

/// <summary>Houses are the tenants: this repository is never filtered by the current house.</summary>
public interface IHouseRepository
{
    Task<House?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Houses where the person is a member (all houses when <paramref name="userId"/> is null).</summary>
    Task<IReadOnlyList<House>> ListAsync(Guid? userId, CancellationToken cancellationToken = default);

    Task<bool> SlugExistsAsync(string slug, CancellationToken cancellationToken = default);

    void Add(House house);
}
