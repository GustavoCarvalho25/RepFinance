using RepFinance.Domain.Entities;
using RepFinance.Domain.Enums;
using RepFinance.Domain.Exceptions;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Domain.Services;

/// <summary>
/// The rule from the "3. Cálculo do Aluguel" tab, as a pure function:
///
///   shared area  = rent × SharedAreaShare ÷ number of residents
///   room         = rent × (1 − SharedAreaShare) × (room score ÷ sum of occupied room scores) ÷ people in the room
///   expenses     = (all non-rent expenses) ÷ number of residents
///   subtotal     = shared area + room + expenses   (cents allocated by <see cref="CentAllocator"/>)
///   amount due   = subtotal + kitty + fines − reimbursements − discounts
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
        var residentCount = occupancies.Count;

        var sharedAreaPool = input.Rent * input.Settings.SharedAreaShare.Fraction;
        var roomPool = input.Rent - sharedAreaPool;

        var sharedAreaPerResident = sharedAreaPool / residentCount;
        var expensesPerResident = input.SharedExpenses / residentCount;
        var roomSharePerResident = CalculateRoomSharePerResident(occupancies, roomPool);

        var exactSubtotals = occupancies
            .Select(o => (sharedAreaPerResident + roomSharePerResident[o.RoomId] + expensesPerResident).Amount)
            .ToList();

        var subtotals = CentAllocator.Allocate(input.Rent + input.SharedExpenses, exactSubtotals);

        return occupancies
            .Select((occupancy, index) => new ResidentStatement(
                ResidentId: occupancy.ResidentId,
                ResidentName: occupancy.ResidentName,
                RoomName: occupancy.RoomName,
                SharedAreaShare: sharedAreaPerResident.RoundToCents(),
                RoomShare: roomSharePerResident[occupancy.RoomId].RoundToCents(),
                ExpensesShare: expensesPerResident.RoundToCents(),
                RentSubtotal: subtotals[index],
                Kitty: input.Settings.KittyPerResident,
                Fines: SumAdjustments(input.Adjustments, occupancy.ResidentId, AdjustmentType.Fine),
                Reimbursements: input.ReimbursementsByResident.GetValueOrDefault(occupancy.ResidentId, Money.Zero),
                Discounts: SumAdjustments(input.Adjustments, occupancy.ResidentId, AdjustmentType.Discount)))
            .ToList();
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
