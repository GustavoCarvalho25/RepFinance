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

    /// <summary>All billing periods, most recent first.</summary>
    Task<IReadOnlyList<BillingPeriod>> ListAsync(CancellationToken cancellationToken = default);

    Task<bool> ExistsAsync(ReferenceMonth referenceMonth, CancellationToken cancellationToken = default);

    /// <summary>
    /// Which of these bank statement references were already used in any billing period:
    /// imported as an expense, as proof that a bill was paid, or as a resident's payment.
    /// </summary>
    Task<IReadOnlySet<string>> GetImportedReferencesAsync(IReadOnlyCollection<string> references, CancellationToken cancellationToken = default);

    void Add(BillingPeriod billingPeriod);

    void Remove(BillingPeriod billingPeriod);
}
