using Microsoft.EntityFrameworkCore;
using RepFinance.Domain.Entities;
using RepFinance.Domain.Repositories;

namespace RepFinance.Infrastructure.Persistence.Repositories;

internal sealed class ResidentRepository(RepFinanceDbContext context) : IResidentRepository
{
    public Task<Resident?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.Residents.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

    public Task<Resident?> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default) =>
        context.Residents.FirstOrDefaultAsync(r => r.UserId == userId, cancellationToken);

    public async Task<IReadOnlyList<Resident>> ListAsync(bool onlyActive = false, CancellationToken cancellationToken = default) =>
        await context.Residents
            .Where(r => !onlyActive || r.IsActive)
            .OrderBy(r => r.Name)
            .ToListAsync(cancellationToken);

    public void Add(Resident resident) => context.Residents.Add(resident);
}
