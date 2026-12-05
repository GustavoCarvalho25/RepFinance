using RepFinance.Domain.Entities;
using RepFinance.Domain.Enums;
using RepFinance.Domain.Exceptions;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Domain.Services;

/// <summary>
/// Splits a month among its residents, as a pure function. Each house chooses how
/// (<see cref="BillingSettings.RentRule"/> and <see cref="BillingSettings.BillsRule"/>):
///
/// Rent:
///   RoomScore = rent × SharedAreaShare ÷ residents  +  rent × (1 − SharedAreaShare) × (room score ÷ occupied scores) ÷ people in the room
///               (the "3. Cálculo do Aluguel" tab of the república)
///   Equal     = rent ÷ residents
///   Fixed     = each resident's fixed amount (a house rented by the room; the rent expense itself does not matter)
///   Weight    = rent × (resident's weight ÷ sum of weights)
/// Bills (everything that is not rent):
///   Equal     = bills ÷ residents
///   Weight    = bills × (resident's weight ÷ sum of weights)
///   Included  = nothing (already in the rent; the house covers them)
///
///   subtotal   = rent part + bills part   (cents allocated by <see cref="CentAllocator"/>)
///   amount due = subtotal + kitty + fines − reimbursements − discounts
///
/// Pure = same input always gives the same output and nothing is read or written elsewhere,
/// which is what makes it trivial to test against the spreadsheet.
/// </summary>
public static class RentCalculator
{
    public static IReadOnlyList<ResidentStatement> Calculate(RentCalculationInput input)
    {
        ArgumentNullException.ThrowIfNull(input);
        EnsureIsValid(input);

        // A fixed order makes the result independent of how the list was built or loaded:
        // databases do not guarantee row order, and the CentAllocator breaks ties by position.
        var occupancies = input.Occupancies
            .OrderBy(o => o.ResidentName, StringComparer.Ordinal)
            .ThenBy(o => o.ResidentId)
            .ToList();

        var settings = input.Settings;
        var rent = RentParts(occupancies, input.Rent, settings);
        var bills = BillParts(occupancies, input.SharedExpenses, settings.BillsRule);

        var exactSubtotals = occupancies
            .Select(o => (rent[o.ResidentId].SharedArea + rent[o.ResidentId].Room + bills[o.ResidentId]).Amount)
            .ToList();

        // What the residents pay in total: the rent (or the sum of the fixed amounts) plus the bills they share
        var rentCharged = settings.RentRule == RentSplitRule.Fixed
            ? occupancies.Sum(o => o.FixedAmount ?? Money.Zero)
            : input.Rent;
        var billsCharged = settings.BillsRule == BillsSplitRule.Included ? Money.Zero : input.SharedExpenses;

        var subtotals = CentAllocator.Allocate(rentCharged + billsCharged, exactSubtotals);

        return occupancies
            .Select((occupancy, index) => new ResidentStatement(
                ResidentId: occupancy.ResidentId,
                ResidentName: occupancy.ResidentName,
                RoomName: occupancy.RoomName,
                SharedAreaShare: rent[occupancy.ResidentId].SharedArea.RoundToCents(),
                RoomShare: rent[occupancy.ResidentId].Room.RoundToCents(),
                ExpensesShare: bills[occupancy.ResidentId].RoundToCents(),
                RentSubtotal: subtotals[index],
                Kitty: settings.KittyPerResident,
                Fines: SumAdjustments(input.Adjustments, occupancy.ResidentId, AdjustmentType.Fine),
                Reimbursements: input.ReimbursementsByResident.GetValueOrDefault(occupancy.ResidentId, Money.Zero),
                Discounts: SumAdjustments(input.Adjustments, occupancy.ResidentId, AdjustmentType.Discount)))
            .ToList();
    }

    /// <summary>Each resident's part of the rent, split in "common areas" and "room" (only RoomScore has both).</summary>
    private static Dictionary<Guid, (Money SharedArea, Money Room)> RentParts(List<Occupancy> occupancies, Money rent, BillingSettings settings)
    {
        var count = occupancies.Count;
        switch (settings.RentRule)
        {
            case RentSplitRule.Equal:
                return occupancies.ToDictionary(o => o.ResidentId, _ => (rent / count, Money.Zero));

            case RentSplitRule.Fixed:
                // Missing amounts count as zero in the preview; publishing asks for them
                return occupancies.ToDictionary(o => o.ResidentId, o => (Money.Zero, o.FixedAmount ?? Money.Zero));

            case RentSplitRule.Weight:
                var shares = WeightShares(occupancies);
                return occupancies.ToDictionary(o => o.ResidentId, o => (Money.Zero, rent * shares[o.ResidentId]));

            default:
                var sharedAreaPool = rent * settings.SharedAreaShare.Fraction;
                var sharedAreaPerResident = sharedAreaPool / count;
                var roomShare = CalculateRoomSharePerResident(occupancies, rent - sharedAreaPool);
                return occupancies.ToDictionary(o => o.ResidentId, o => (sharedAreaPerResident, roomShare[o.RoomId]));
        }
    }

    private static Dictionary<Guid, Money> BillParts(List<Occupancy> occupancies, Money bills, BillsSplitRule rule)
    {
        switch (rule)
        {
            case BillsSplitRule.Included:
                return occupancies.ToDictionary(o => o.ResidentId, _ => Money.Zero);
            case BillsSplitRule.Weight:
                var shares = WeightShares(occupancies);
                return occupancies.ToDictionary(o => o.ResidentId, o => bills * shares[o.ResidentId]);
            default:
                return occupancies.ToDictionary(o => o.ResidentId, _ => bills / occupancies.Count);
        }
    }

    /// <summary>Weight ÷ sum of weights. Someone without a weight counts as 1 in the preview; publishing asks for it.</summary>
    private static Dictionary<Guid, decimal> WeightShares(List<Occupancy> occupancies)
    {
        var total = occupancies.Sum(o => o.Weight ?? 1m);
        return occupancies.ToDictionary(o => o.ResidentId, o => (o.Weight ?? 1m) / total);
    }

    private static Dictionary<Guid, Money> CalculateRoomSharePerResident(List<Occupancy> occupancies, Money roomPool)
    {
        var occupiedRooms = occupancies
            .GroupBy(o => o.RoomId)
            .Select(group => (RoomId: group.Key, Score: group.First().RoomScore.Value, People: group.Count()))
            .ToList();

        var totalScore = occupiedRooms.Sum(room => room.Score);

        if (totalScore <= 0m)
            throw new DomainException("At least one occupied room must have a score greater than zero.");

        return occupiedRooms.ToDictionary(
            room => room.RoomId,
            room => roomPool * (room.Score / totalScore) / room.People);
    }

    private static Money SumAdjustments(IEnumerable<Adjustment> adjustments, Guid residentId, AdjustmentType type) =>
        adjustments
            .Where(a => a.ResidentId == residentId && a.Type == type)
            .Sum(a => a.Amount);

    private static void EnsureIsValid(RentCalculationInput input)
    {
        if (input.Occupancies.Count == 0)
            throw new DomainException("A billing period needs at least one resident to be calculated.");

        if (input.Rent.IsNegative || input.SharedExpenses.IsNegative)
            throw new DomainException("Rent and expenses cannot be negative.");

        var duplicated = input.Occupancies
            .GroupBy(o => o.ResidentId)
            .FirstOrDefault(group => group.Count() > 1);

        if (duplicated is not null)
            throw new DomainException($"Resident {duplicated.First().ResidentName} is assigned more than once.");
    }
}
