using RepFinance.Application.Common;
using RepFinance.Domain.Entities;
using RepFinance.Domain.Enums;
using RepFinance.Domain.Repositories;
using RepFinance.Domain.SeedWork;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Application.Purchases;

/// <param name="Status">"Pending" (waiting for the next month), "Included" (in <paramref name="Month"/>) or "Removed".</param>
/// <param name="RemovedByResident">True when the resident cancelled it; false when the treasurer took it out.</param>
public sealed record PurchaseDto(
    Guid Id, Guid ResidentId, string ResidentName, string Description, string Category, decimal Amount, DateOnly PurchasedOn,
    DateTimeOffset SubmittedAt, string Status, string? Month, DateTimeOffset? RemovedAt, string? RemovalReason, bool RemovedByResident);

public sealed record SubmitPurchaseRequest(string Description, decimal Amount, DateOnly PurchasedOn, ExpenseCategory Category = ExpenseCategory.Groceries);

public sealed record RemovePurchaseRequest(string? Reason);

/// <summary>
/// Purchases residents send through the portal. Where one goes:
/// <list type="bullet">
/// <item>the latest month is open (still gathering bills) → into it, as an expense paid by the resident;</item>
/// <item>the latest month was already sent to the residents (or there is none) → it waits, and goes into the next month when it opens.</item>
/// </list>
/// </summary>
public sealed class ResidentPurchaseService(
    IResidentPurchaseRepository purchases,
    IBillingPeriodRepository billingPeriods,
    IResidentRepository residents,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    TimeProvider clock)
{
    public async Task<IReadOnlyList<PurchaseDto>> ListAsync(Guid? residentId = null, CancellationToken cancellationToken = default) =>
        (await purchases.ListAsync(residentId, cancellationToken)).Select(ToDto).ToList();

    public async Task<PurchaseDto> SubmitAsync(Guid residentId, SubmitPurchaseRequest request, CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId ?? throw new ForbiddenException("Sign in first.");
        var resident = await residents.GetByIdAsync(residentId, cancellationToken)
            ?? throw new NotFoundException($"Resident {residentId} was not found.");

        var purchase = new ResidentPurchase(resident, request.Description, request.Category, new Money(request.Amount),
            request.PurchasedOn, userId, clock.GetUtcNow());

        var latest = await billingPeriods.GetLatestAsync(cancellationToken);
        if (latest is not null && purchase.CanJoin(latest))
            purchase.IncludeIn(latest);

        purchases.Add(purchase);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ToDto(purchase);
    }

    /// <summary>Soft delete: the purchase leaves its month (if it was in one) and stays recorded as removed.</summary>
    /// <param name="onlyOf">When a resident cancels, only their own purchases.</param>
    public async Task<PurchaseDto> RemoveAsync(Guid purchaseId, RemovePurchaseRequest request, Guid? onlyOf = null, CancellationToken cancellationToken = default)
    {
        var userId = currentUser.UserId ?? throw new ForbiddenException("Sign in first.");
        var purchase = await purchases.GetByIdAsync(purchaseId, cancellationToken)
            ?? throw new NotFoundException($"Purchase {purchaseId} was not found.");

        if (onlyOf is { } residentId && purchase.ResidentId != residentId)
            throw new ForbiddenException("This purchase is not yours.");

        var period = purchase.IncludedIn is { } month ? await billingPeriods.GetByReferenceMonthAsync(month, cancellationToken) : null;
        purchase.Remove(period, userId, request.Reason, clock.GetUtcNow());

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ToDto(purchase);
    }

    /// <summary>Back into the expenses of an open month (a waiting purchase, or one taken out by mistake).</summary>
    public async Task<PurchaseDto> IncludeAsync(Guid purchaseId, string month, CancellationToken cancellationToken = default)
    {
        var purchase = await purchases.GetByIdAsync(purchaseId, cancellationToken)
            ?? throw new NotFoundException($"Purchase {purchaseId} was not found.");
        var period = await billingPeriods.GetByReferenceMonthAsync(ReferenceMonth.Parse(month), cancellationToken)
            ?? throw new NotFoundException($"Billing period {month} was not found.");

        purchase.IncludeAgain(period);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ToDto(purchase);
    }

    /// <summary>Called when a month opens (or someone joins it): the purchases that were waiting go in.</summary>
    public static async Task IncludePendingAsync(IResidentPurchaseRepository purchases, BillingPeriod period, CancellationToken cancellationToken)
    {
        foreach (var purchase in await purchases.ListPendingAsync(cancellationToken))
        {
            if (purchase.CanJoin(period))
                purchase.IncludeIn(period);
        }
    }

    public static PurchaseDto ToDto(ResidentPurchase p) => new(
        p.Id, p.ResidentId, p.ResidentName, p.Description, p.Category.ToString(), p.Amount.Amount, p.PurchasedOn, p.SubmittedAt,
        p.Status.ToString(), p.IncludedIn?.ToString(), p.RemovedAt, p.RemovalReason,
        p.Status == PurchaseStatus.Removed && p.RemovedByUserId == p.SubmittedByUserId);
}
