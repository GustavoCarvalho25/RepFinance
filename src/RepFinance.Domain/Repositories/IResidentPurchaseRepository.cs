using RepFinance.Domain.Entities;

namespace RepFinance.Domain.Repositories;

public interface IResidentPurchaseRepository
{
    Task<ResidentPurchase?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    /// <summary>Newest first; only one resident's when <paramref name="residentId"/> is given.</summary>
    Task<IReadOnlyList<ResidentPurchase>> ListAsync(Guid? residentId = null, CancellationToken cancellationToken = default);

    Task<IReadOnlyList<ResidentPurchase>> ListPendingAsync(CancellationToken cancellationToken = default);

    Task<ResidentPurchase?> FindByExpenseAsync(Guid expenseId, CancellationToken cancellationToken = default);

    void Add(ResidentPurchase purchase);
}
