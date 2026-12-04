using Microsoft.EntityFrameworkCore;
using RepFinance.Domain.Entities;
using RepFinance.Domain.Repositories;

namespace RepFinance.Infrastructure.Persistence.Repositories;

internal sealed class ImportRuleRepository(RepFinanceDbContext context) : IImportRuleRepository
{
    public Task<ImportRule?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.ImportRules.FirstOrDefaultAsync(r => r.Id == id, cancellationToken);

    public async Task<IReadOnlyList<ImportRule>> ListAsync(CancellationToken cancellationToken = default) =>
        await context.ImportRules.OrderBy(r => r.Pattern).ToListAsync(cancellationToken);

    public void Add(ImportRule rule) => context.ImportRules.Add(rule);

    public void Remove(ImportRule rule) => context.ImportRules.Remove(rule);
}
