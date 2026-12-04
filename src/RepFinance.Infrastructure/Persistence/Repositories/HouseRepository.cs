using Microsoft.EntityFrameworkCore;
using RepFinance.Domain.Entities;
using RepFinance.Domain.Repositories;

namespace RepFinance.Infrastructure.Persistence.Repositories;

internal sealed class HouseRepository(RepFinanceDbContext context) : IHouseRepository
{
    public Task<House?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Houses.FirstOrDefaultAsync(h => h.Id == id, cancellationToken);

    public async Task<IReadOnlyList<House>> ListAsync(Guid? userId, CancellationToken cancellationToken = default) =>
        await context.Houses
            .Where(h => userId == null || h.Members.Any(m => m.UserId == userId))
            .OrderBy(h => h.Name)
            .ToListAsync(cancellationToken);

    public Task<bool> SlugExistsAsync(string slug, CancellationToken cancellationToken = default) =>
        context.Houses.AnyAsync(h => h.Slug == slug, cancellationToken);

    public void Add(House house) => context.Houses.Add(house);
}
