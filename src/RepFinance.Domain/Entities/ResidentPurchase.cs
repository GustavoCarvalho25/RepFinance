using Ardalis.GuardClauses;
using RepFinance.Domain.Enums;
using RepFinance.Domain.Exceptions;
using RepFinance.Domain.SeedWork;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Domain.Entities;

public enum PurchaseStatus
{
    /// <summary>Waiting for the next month to be opened (the latest one was already sent to the residents).</summary>
    Pending = 1,
    /// <summary>In a month, as an expense paid by the resident: an advance of their rent.</summary>
    Included = 2,
    /// <summary>Taken out by the treasurer (or cancelled by the resident). Kept for the record: never deleted.</summary>
    Removed = 3
}

/// <summary>
/// Something a resident bought for the house (a network cable, groceries…) and sent through the portal,
/// instead of a message in the group. It becomes an expense paid by them in the open month; when the latest
/// month was already published, it waits for the next one.
/// </summary>
public sealed class ResidentPurchase : Entity, IAggregateRoot
{
    public Guid ResidentId { get; private set; }
    public string ResidentName { get; private set; }
    public string Description { get; private set; }
    public ExpenseCategory Category { get; private set; }
    public Money Amount { get; private set; }
    public DateOnly PurchasedOn { get; private set; }

    public DateTimeOffset SubmittedAt { get; private set; }
    public Guid SubmittedByUserId { get; private set; }

    public PurchaseStatus Status { get; private set; }

    /// <summary>The month it went into, and the expense it became there.</summary>
    public ReferenceMonth? IncludedIn { get; private set; }
    public Guid? ExpenseId { get; private set; }

    public DateTimeOffset? RemovedAt { get; private set; }
    public Guid? RemovedByUserId { get; private set; }
    public string? RemovalReason { get; private set; }

    public ResidentPurchase(
        Resident resident, string description, ExpenseCategory category, Money amount, DateOnly purchasedOn,
        Guid submittedByUserId, DateTimeOffset submittedAt)
    {
        Guard.Against.Null(resident, nameof(resident));
        Guard.Against.EnumOutOfRange(category, nameof(category));
        if (category == ExpenseCategory.Rent)
            throw new DomainException("The rent cannot be sent as a purchase.");
        if (!amount.IsPositive || !amount.HasAtMostTwoDecimalPlaces)
            throw new DomainException("The amount must be greater than zero, in cents.");

        ResidentId = resident.Id;
        ResidentName = resident.Name;
        Description = Guard.Against.NullOrWhiteSpace(description, nameof(description)).Trim();
        Category = category;
        Amount = amount;
        PurchasedOn = purchasedOn;
        SubmittedByUserId = submittedByUserId;
        SubmittedAt = submittedAt;
        Status = PurchaseStatus.Pending;
    }

    private ResidentPurchase()
    {
        ResidentName = null!;
        Description = null!;
    }

    /// <summary>Only an open month that the resident is part of takes purchases.</summary>
    public bool CanJoin(BillingPeriod period) =>
        Status == PurchaseStatus.Pending
        && period.Status == BillingPeriodStatus.Open
        && period.Occupancies.Any(o => o.ResidentId == ResidentId);

    public void IncludeIn(BillingPeriod period)
    {
        if (!CanJoin(period))
            throw new DomainException($"This purchase cannot go into {period.ReferenceMonth}.");

        var expense = period.AddExpense(Category, Description, Amount, ResidentId, ExpenseSource.Resident);
        IncludedIn = period.ReferenceMonth;
        ExpenseId = expense.Id;
        Status = PurchaseStatus.Included;
    }

    /// <summary>
    /// Puts a purchase that is out of the expenses (waiting, or removed) into an open month the resident is part of.
    /// A removed one comes back as if it had never left (the removal is forgotten).
    /// </summary>
    public void IncludeAgain(BillingPeriod period)
    {
        if (Status == PurchaseStatus.Included)
            throw new DomainException($"This purchase is already in {IncludedIn}.");

        if (Status == PurchaseStatus.Removed)
        {
            Status = PurchaseStatus.Pending;
            RemovedAt = null;
            RemovedByUserId = null;
            RemovalReason = null;
            IncludedIn = null;
            ExpenseId = null;
        }

        if (period.Status != BillingPeriodStatus.Open)
            throw new DomainException($"{period.ReferenceMonth} was already sent to the residents: purchases go into an open month.");
        if (!period.Occupancies.Any(o => o.ResidentId == ResidentId))
            throw new DomainException($"{ResidentName} is not one of the residents of {period.ReferenceMonth}.");

        IncludeIn(period);
    }

    /// <summary>
    /// Takes the purchase out (soft delete): it leaves the month, but the record stays with who removed it and why.
    /// A purchase already in a published month needs the month reopened first.
    /// </summary>
    /// <param name="period">The month it is in, when <see cref="Status"/> is Included.</param>
    public void Remove(BillingPeriod? period, Guid removedByUserId, string? reason, DateTimeOffset removedAt)
    {
        if (Status == PurchaseStatus.Removed)
            throw new DomainException("This purchase was already removed.");

        if (Status == PurchaseStatus.Included)
        {
            if (period is null || period.ReferenceMonth != IncludedIn)
                throw new DomainException("The month of this purchase is needed to remove it.");
            if (period.Status != BillingPeriodStatus.Open)
                throw new DomainException($"{period.ReferenceMonth} was already sent to the residents: reopen it to remove this purchase.");

            period.RemoveExpense(ExpenseId!.Value);
        }

        MarkRemoved(removedByUserId, reason, removedAt);
    }

    /// <summary>The expense was deleted straight from the closing screen: the purchase follows.</summary>
    public void ExpenseWasRemoved(Guid removedByUserId, DateTimeOffset removedAt) =>
        MarkRemoved(removedByUserId, "Excluída no fechamento", removedAt);

    private void MarkRemoved(Guid removedByUserId, string? reason, DateTimeOffset removedAt)
    {
        Status = PurchaseStatus.Removed;
        RemovedByUserId = removedByUserId;
        RemovedAt = removedAt;
        RemovalReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
    }
}

/// <summary>
/// A link the treasurer sends (WhatsApp) so someone creates their account already in the house: tied to a resident
/// record, or, for a general house invite (<see cref="ResidentId"/> null), as a guest who waits for the treasurer
/// to say which resident they are. Only a hash of the token is stored: the link itself is shown once.
/// </summary>
public sealed class HouseInvite : Entity
{
    public Guid HouseId { get; private set; }
    public Guid? ResidentId { get; private set; }
    public string TokenHash { get; private set; }
    public DateTimeOffset CreatedAt { get; private set; }
    public DateTimeOffset ExpiresAt { get; private set; }
    public DateTimeOffset? AcceptedAt { get; private set; }

    /// <param name="residentId">Null for a general house invite (the person joins as a guest).</param>
    public HouseInvite(Guid houseId, Guid? residentId, string tokenHash, DateTimeOffset createdAt, TimeSpan validFor)
    {
        HouseId = Guard.Against.Default(houseId, nameof(houseId));
        ResidentId = residentId;
        TokenHash = Guard.Against.NullOrWhiteSpace(tokenHash, nameof(tokenHash));
        CreatedAt = createdAt;
        ExpiresAt = createdAt + validFor;
    }

    private HouseInvite() => TokenHash = null!;

    public bool IsUsable(DateTimeOffset now) => AcceptedAt is null && now < ExpiresAt;

    public void Accept(DateTimeOffset now)
    {
        if (!IsUsable(now))
            throw new DomainException("This invite was already used or expired. Ask for a new one.");
        AcceptedAt = now;
    }
}
