using RepFinance.Domain.Entities;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Domain.Services;

/// <summary>Everything the calculator needs, and nothing else (no database, no clock).</summary>
public sealed record RentCalculationInput(
    Money Rent,
    Money SharedExpenses,
    IReadOnlyList<Occupancy> Occupancies,
    BillingSettings Settings,
    IReadOnlyList<Adjustment> Adjustments,
    IReadOnlyDictionary<Guid, Money> ReimbursementsByResident);
