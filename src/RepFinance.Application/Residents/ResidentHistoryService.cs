using RepFinance.Application.BillingPeriods;
using RepFinance.Domain.Enums;
using RepFinance.Domain.Repositories;

namespace RepFinance.Application.Residents;

/// <summary>The stay of each resident, worked out from the months they appear in (nothing extra to keep in sync).</summary>
public sealed class ResidentHistoryService(IBillingPeriodRepository billingPeriods, IResidentRepository residents)
{
    public async Task<IReadOnlyList<ResidentStayDto>> GetAsync(CancellationToken cancellationToken = default)
    {
        var periods = (await billingPeriods.ListAsync(cancellationToken)).OrderBy(p => p.ReferenceMonth).ToList();
        var active = (await residents.ListAsync(onlyActive: false, cancellationToken)).ToDictionary(r => r.Id, r => r.IsActive);

        var stays = new Dictionary<Guid, (string Name, List<ResidentStayMonthDto> Months)>();

        foreach (var period in periods)
        {
            var (statements, _) = BillingPeriodMapper.GetStatements(period);
            foreach (var statement in statements)
            {
                if (!stays.TryGetValue(statement.ResidentId, out var stay))
                    stays[statement.ResidentId] = stay = (statement.ResidentName, new List<ResidentStayMonthDto>());

                decimal? paid = period.Status == BillingPeriodStatus.Open
                    ? null
                    : period.Payments.Where(p => p.ResidentId == statement.ResidentId).Sum(p => p.Amount.Amount);

                stay.Months.Add(new ResidentStayMonthDto(period.ReferenceMonth.ToString(), statement.AmountDue.Amount, paid));
            }
        }

        return stays
            .Select(s => new ResidentStayDto(
                s.Key,
                s.Value.Name,
                active.GetValueOrDefault(s.Key),
                s.Value.Months[0].ReferenceMonth,
                s.Value.Months[^1].ReferenceMonth,
                s.Value.Months.Count,
                s.Value.Months.Sum(m => m.AmountDue),
                s.Value.Months.Sum(m => m.Paid ?? 0m),
                s.Value.Months))
            .OrderByDescending(s => s.IsActive)
            .ThenBy(s => s.FirstMonth, StringComparer.Ordinal)
            .ThenBy(s => s.Name, StringComparer.Ordinal)
            .ToList();
    }
}
