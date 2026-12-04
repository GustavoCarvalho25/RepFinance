using RepFinance.Application.BillingPeriods;
using RepFinance.Application.Common;
using RepFinance.Application.Purchases;
using RepFinance.Domain.Entities;
using RepFinance.Domain.Enums;
using RepFinance.Domain.Repositories;

namespace RepFinance.Application.Portal;

/// <param name="IsPreview">True while the month is open: the amount can still change until the treasurer sends it.</param>
public sealed record PortalMonthDto(
    string Month, string Status, bool IsPreview, decimal RentSubtotal, decimal Kitty, decimal Fines, decimal Reimbursements,
    decimal Discounts, decimal AmountDue, decimal Paid, decimal Balance);

/// <param name="Current">The latest month the resident is part of.</param>
/// <param name="PurchasesGoTo">Month a purchase sent now goes into; null = it waits for the next month to open.</param>
public sealed record PortalDto(
    Guid ResidentId, string Name, PortalMonthDto? Current, IReadOnlyList<PortalMonthDto> History,
    IReadOnlyList<PurchaseDto> Purchases, string? PurchasesGoTo);

/// <summary>What a resident sees about themselves: their bill, their history and the purchases they sent.</summary>
public sealed class PortalService(
    ICurrentUser currentUser,
    IResidentRepository residents,
    IBillingPeriodRepository billingPeriods,
    IResidentPurchaseRepository purchases)
{
    /// <summary>The resident record of the caller in this house.</summary>
    public async Task<Resident> MeAsync(CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId ?? throw new ForbiddenException("Sign in first.");
        return await residents.GetByUserIdAsync(userId, cancellationToken)
            ?? throw new ForbiddenException("Sua conta ainda não está ligada a um morador desta casa.");
    }

    public async Task<PortalDto> GetAsync(CancellationToken cancellationToken = default)
    {
        var me = await MeAsync(cancellationToken);
        var periods = await billingPeriods.ListAsync(cancellationToken); // most recent first

        var months = periods
            .Where(p => p.Occupancies.Any(o => o.ResidentId == me.Id))
            .Select(p => MonthOf(p, me.Id))
            .OfType<PortalMonthDto>()
            .ToList();

        var latest = periods.FirstOrDefault();
        var goesTo = latest is { Status: BillingPeriodStatus.Open } && latest.Occupancies.Any(o => o.ResidentId == me.Id)
            ? latest.ReferenceMonth.ToString()
            : null;

        return new PortalDto(
            me.Id, me.Name,
            months.FirstOrDefault(),
            months.Where(m => !m.IsPreview).ToList(),
            (await purchases.ListAsync(me.Id, cancellationToken)).Select(ResidentPurchaseService.ToDto).ToList(),
            goesTo);
    }

    private static PortalMonthDto? MonthOf(BillingPeriod period, Guid residentId)
    {
        var (statements, isPreview) = BillingPeriodMapper.GetStatements(period);
        var statement = statements.FirstOrDefault(s => s.ResidentId == residentId);
        if (statement is null) return null;

        var paid = period.Payments.Where(p => p.ResidentId == residentId).Sum(p => p.Amount.Amount);
        return new PortalMonthDto(
            period.ReferenceMonth.ToString(), period.Status.ToString(), isPreview,
            statement.RentSubtotal.Amount, statement.Kitty.Amount, statement.Fines.Amount, statement.Reimbursements.Amount,
            statement.Discounts.Amount, statement.AmountDue.Amount, paid, statement.AmountDue.Amount - paid);
    }
}
