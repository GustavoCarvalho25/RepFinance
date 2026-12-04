using RepFinance.Domain.Entities;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Domain.Repositories;

public interface IBillingPeriodRepository
{
    /// <summary>Loads the whole aggregate (expenses, occupancies, adjustments and statements).</summary>
    Task<BillingPeriod?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default);

    Task<BillingPeriod?> GetByReferenceMonthAsync(ReferenceMonth referenceMonth, CancellationToken cancellationToken = default);

    /// <summary>The most recent billing period, used to open the next month.</summary>
    Task<BillingPeriod?> GetLatestAsync(CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(ReferenceMonth referenceMonth, CancellationToken cancellationToken = default);

    void Add(BillingPeriod billingPeriod);
}
