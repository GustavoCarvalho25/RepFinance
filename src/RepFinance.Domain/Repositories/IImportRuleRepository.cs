using RepFinance.Domain.Entities;

namespace RepFinance.Domain.Repositories;

public interface IImportRuleRepository
{
    Task<ImportRule?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ImportRule>> ListAsync(CancellationToken cancellationToken = default);

    void Add(ImportRule rule);

    void Remove(ImportRule rule);
}
