using Microsoft.EntityFrameworkCore;
using RepFinance.Domain.Entities;
using RepFinance.Domain.Repositories;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Infrastructure.Persistence.Repositories;

// No try/catch + log + rethrow here: exceptions bubble up to a single handler in the API (phase 4).
internal sealed class BillingPeriodRepository(RepFinanceDbContext context) : IBillingPeriodRepository
{
    // Owned collections (occupancies, statements) are always loaded; entity children need Include.
    private IQueryable<BillingPeriod> Aggregate =>
        context.BillingPeriods
            .Include(b => b.Expenses)
            .Include(b => b.Adjustments)
            .Include(b => b.Payments)
            .AsSplitQuery(); // one query per collection instead of a big cartesian JOIN

    public Task<BillingPeriod?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) =>
        Aggregate.FirstOrDefaultAsync(b => b.Id == id, cancellationToken);

    public Task<BillingPeriod?> GetByReferenceMonthAsync(ReferenceMonth referenceMonth, CancellationToken cancellationToken = default) =>
        Aggregate.FirstOrDefaultAsync(b => b.ReferenceMonth == referenceMonth, cancellationToken);

    public Task<BillingPeriod?> GetLatestAsync(CancellationToken cancellationToken = default) =>
        Aggregate.OrderByDescending(b => b.ReferenceMonth).FirstOrDefaultAsync(cancellationToken);

    public async Task<IReadOnlyList<BillingPeriod>> ListAsync(CancellationToken cancellationToken = default) =>
        await Aggregate.OrderByDescending(b => b.ReferenceMonth).ToListAsync(cancellationToken);

    public Task<bool> ExistsAsync(ReferenceMonth referenceMonth, CancellationToken cancellationToken = default) =>
        context.BillingPeriods.AnyAsync(b => b.ReferenceMonth == referenceMonth, cancellationToken);

    public async Task<IReadOnlySet<string>> GetImportedReferencesAsync(
        IReadOnlyCollection<string> references, CancellationToken cancellationToken = default)
    {
        if (references.Count == 0)
            return new HashSet<string>();

        // A line is "used" when it became an expense, proved that a bill was paid, or proved a resident's payment.
        // Always through BillingPeriods, so only this house's months count (the house filter is on the aggregate).
        var asExpense = await context.BillingPeriods
            .SelectMany(b => b.Expenses)
            .Where(e => e.ExternalReference != null && references.Contains(e.ExternalReference))
            .Select(e => e.ExternalReference!)
            .ToListAsync(cancellationToken);

        var asPaidBill = await context.BillingPeriods
            .SelectMany(b => b.Expenses)
            .Where(e => e.PaymentReference != null && references.Contains(e.PaymentReference))
            .Select(e => e.PaymentReference!)
            .ToListAsync(cancellationToken);

        var asPayment = await context.BillingPeriods
            .SelectMany(b => b.Payments)
            .Where(p => p.ExternalReference != null && references.Contains(p.ExternalReference))
            .Select(p => p.ExternalReference!)
            .ToListAsync(cancellationToken);

        return asExpense.Concat(asPaidBill).Concat(asPayment).ToHashSet();
    }

    public void Add(BillingPeriod billingPeriod) => context.BillingPeriods.Add(billingPeriod);

    public void Remove(BillingPeriod billingPeriod) => context.BillingPeriods.Remove(billingPeriod);
}
