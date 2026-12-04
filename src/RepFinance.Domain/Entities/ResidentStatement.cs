using RepFinance.Domain.ValueObjects;

namespace RepFinance.Domain.Entities;

/// <summary>
/// What one resident owes for a billing period, with every component visible.
/// The breakdown fields (shared area, room, expenses) are rounded for display only; the authoritative
/// value is <see cref="RentSubtotal"/>, whose cents are allocated so that all subtotals add up exactly
/// to the house's expenses.
/// </summary>
public sealed record ResidentStatement(
    Guid ResidentId,
    string ResidentName,
    string RoomName,
    Money SharedAreaShare,
    Money RoomShare,
    Money ExpensesShare,
    Money RentSubtotal,
    Money Kitty,
    Money Fines,
    Money Reimbursements,
    Money Discounts)
{
    public Money AmountDue => RentSubtotal + Kitty + Fines - Reimbursements - Discounts;
}
