using Ardalis.GuardClauses;
using RepFinance.Domain.SeedWork;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Domain.Entities;

/// <summary>
/// Money that settled (part of) a resident's statement:
///   • positive → the resident paid the house (the Pix in the statement);
///   • negative → the house paid the resident back (their amount due was negative).
/// </summary>
public sealed class Payment : Entity
{
    public Guid ResidentId { get; private set; }
    public Money Amount { get; private set; }
    public DateOnly PaidOn { get; private set; }

    /// <summary>The bank statement line that proves it. Null when confirmed by hand (cash, another account).</summary>
    public string? ExternalReference { get; private set; }

    public string? Note { get; private set; }

    internal Payment(Guid residentId, Money amount, DateOnly paidOn, string? externalReference, string? note)
    {
        Guard.Against.Default(residentId, nameof(residentId));

        if (amount.Amount == 0m)
            throw new ArgumentOutOfRangeException(nameof(amount), "Payment amount cannot be zero.");

        if (!amount.HasAtMostTwoDecimalPlaces)
            throw new ArgumentException("Payment amount must have at most two decimal places.", nameof(amount));

        ResidentId = residentId;
        Amount = amount;
        PaidOn = paidOn;
        ExternalReference = string.IsNullOrWhiteSpace(externalReference) ? null : externalReference.Trim();
        Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim();
    }

    private Payment() { }
}
