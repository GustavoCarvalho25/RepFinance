using Microsoft.EntityFrameworkCore;
using RepFinance.Domain.Entities;
using RepFinance.Domain.Repositories;

namespace RepFinance.Infrastructure.Persistence.Repositories;

internal sealed class ResidentPurchaseRepository(RepFinanceDbContext context) : IResidentPurchaseRepository
{
    public Task<ResidentPurchase?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        context.ResidentPurchases.FirstOrDefaultAsync(p => p.Id == id, cancellationToken);

    public async Task<IReadOnlyList<ResidentPurchase>> ListAsync(Guid? residentId = null, CancellationToken cancellationToken = default) =>
        await context.ResidentPurchases
            .Where(p => residentId == null || p.ResidentId == residentId)
            .OrderByDescending(p => p.SubmittedAt)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ResidentPurchase>> ListPendingAsync(CancellationToken cancellationToken = default) =>
        await context.ResidentPurchases
            .Where(p => p.Status == PurchaseStatus.Pending)
            .OrderBy(p => p.SubmittedAt)
            .ToListAsync(cancellationToken);

    public Task<ResidentPurchase?> FindByExpenseAsync(Guid expenseId, CancellationToken cancellationToken = default) =>
        context.ResidentPurchases.FirstOrDefaultAsync(p => p.ExpenseId == expenseId, cancellationToken);

    public void Add(ResidentPurchase purchase) => context.ResidentPurchases.Add(purchase);
}
