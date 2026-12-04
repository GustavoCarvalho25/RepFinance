using RepFinance.Application.BillingPeriods;
using RepFinance.Domain.Repositories;

namespace RepFinance.Application.Dashboard;

/// <summary>
/// Aggregates for the dashboard and history screens. The data is small (one row per month),
/// so it is computed in memory from the aggregates instead of with SQL GROUP BY.
/// </summary>
public sealed class DashboardService(IBillingPeriodRepository billingPeriods)
{
    public async Task<DashboardDto> GetAsync(int months = 12, CancellationToken cancellationToken = default)
    {
        months = Math.Clamp(months, 1, 60);

        var periods = (await billingPeriods.ListAsync(cancellationToken))
            .Take(months)              // list is most recent first
            .Reverse()                 // charts read left (old) to right (new)
            .ToList();

        var summaries = new List<MonthSummaryDto>();
        var residents = new Dictionary<Guid, (string Name, List<ResidentMonthDto> Months)>();

        foreach (var period in periods)
        {
            var month = period.ReferenceMonth.ToString();
            var (statements, _) = BillingPeriodMapper.GetStatements(period);
            var totalDue = statements.Sum(s => s.AmountDue.Amount);

            summaries.Add(new MonthSummaryDto(
                ReferenceMonth: month,
                Status: period.Status.ToString(),
                ResidentCount: period.Occupancies.Count,
                Rent: period.Rent.Amount,
                SharedExpenses: period.SharedExpenses.Amount,
                TotalExpenses: period.TotalExpenses.Amount,
                TotalDue: totalDue,
                AveragePerResident: period.Occupancies.Count == 0 ? 0m : Math.Round(totalDue / period.Occupancies.Count, 2),
                ByCategory: period.Expenses
                    .GroupBy(e => e.Category)
                    .Select(g => new CategoryAmountDto(g.Key.ToString(), g.Sum(e => e.Amount.Amount)))
                    .OrderByDescending(c => c.Amount)
                    .ToList()));

            foreach (var statement in statements)
            {
                if (!residents.TryGetValue(statement.ResidentId, out var history))
                    residents[statement.ResidentId] = history = (statement.ResidentName, new List<ResidentMonthDto>());

                history.Months.Add(new ResidentMonthDto(month, statement.AmountDue.Amount));
            }
        }

        return new DashboardDto(
            summaries,
            residents
                .Select(r => new ResidentHistoryDto(r.Key, r.Value.Name, r.Value.Months))
                .OrderBy(r => r.ResidentName, StringComparer.Ordinal)
                .ToList());
    }
}
