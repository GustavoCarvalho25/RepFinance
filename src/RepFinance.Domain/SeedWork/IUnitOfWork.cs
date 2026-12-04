namespace RepFinance.Domain.SeedWork;

/// <summary>
/// Commits everything changed in the current operation in a single transaction.
/// Repositories only add/load aggregates; nothing is written until SaveChangesAsync is called.
/// </summary>
public interface IUnitOfWork
{
    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);
}
