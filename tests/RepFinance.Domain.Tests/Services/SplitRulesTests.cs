using RepFinance.Domain.Entities;
using RepFinance.Domain.Enums;
using RepFinance.Domain.Services;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Domain.Tests.Services;

/// <summary>Each house chooses how the rent and the bills are divided.</summary>
public class SplitRulesTests
{
    private static readonly Guid BigRoom = Guid.NewGuid();
    private static readonly Guid SmallRoom = Guid.NewGuid();

    private static Occupancy Ana(Money? fixedAmount = null, decimal? weight = null) =>
        new(Guid.Parse("00000000-0000-0000-0000-00000000000a"), "Ana", BigRoom, "Grande", new RoomScore(8m), fixedAmount, weight);

    private static Occupancy Beto(Money? fixedAmount = null, decimal? weight = null) =>
        new(Guid.Parse("00000000-0000-0000-0000-00000000000b"), "Beto", SmallRoom, "Pequeno", new RoomScore(4m), fixedAmount, weight);

    private static IReadOnlyList<ResidentStatement> Split(
        RentSplitRule rentRule, BillsSplitRule billsRule, decimal rent, decimal bills, params Occupancy[] occupancies) =>
        RentCalculator.Calculate(new RentCalculationInput(
            new Money(rent),
            new Money(bills),
            occupancies,
            new BillingSettings(Percentage.FromPercent(50m), Money.Zero, rentRule, billsRule),
            [],
            new Dictionary<Guid, Money>()));

    private static decimal Of(IReadOnlyList<ResidentStatement> statements, string name) =>
        statements.Single(s => s.ResidentName == name).RentSubtotal.Amount;

    [Fact]
    public void Equal_ShouldGiveEveryoneTheSame()
    {
        var result = Split(RentSplitRule.Equal, BillsSplitRule.Equal, rent: 1000m, bills: 200m, Ana(), Beto());

        Of(result, "Ana").Should().Be(600m);
        Of(result, "Beto").Should().Be(600m);
    }

    [Fact]
    public void Fixed_ChargesEachOnesAmount_WhateverTheRentExpenseIs()
    {
        // A house rented by the room: Ana pays 900, Beto 700; bills are included in the price
        var result = Split(RentSplitRule.Fixed, BillsSplitRule.Included, rent: 0m, bills: 300m,
            Ana(fixedAmount: new Money(900m)), Beto(fixedAmount: new Money(700m)));

        Of(result, "Ana").Should().Be(900m);
        Of(result, "Beto").Should().Be(700m);
    }

    [Fact]
    public void Fixed_WithBillsSplitEqually_AddsHalfOfTheBillsToEach()
    {
        var result = Split(RentSplitRule.Fixed, BillsSplitRule.Equal, rent: 1500m, bills: 301m,
            Ana(fixedAmount: new Money(900m)), Beto(fixedAmount: new Money(700m)));

        // 150.50 each; the cents always add up to what is charged
        (Of(result, "Ana") + Of(result, "Beto")).Should().Be(1901m);
        Of(result, "Ana").Should().Be(1050.50m);
    }

    [Fact]
    public void Weight_SplitsRentAndBillsProportionally()
    {
        // Ana's room counts 60, Beto's 40
        var result = Split(RentSplitRule.Weight, BillsSplitRule.Weight, rent: 1000m, bills: 100m,
            Ana(weight: 60m), Beto(weight: 40m));

        Of(result, "Ana").Should().Be(660m);
        Of(result, "Beto").Should().Be(440m);
    }

    [Fact]
    public void RoomScore_IsStillTheRepublicaRule()
    {
        // 50% equal (250 each) + 50% by score 8:4 (333.33 / 166.67) + bills equal (50 each)
        var result = Split(RentSplitRule.RoomScore, BillsSplitRule.Equal, rent: 1000m, bills: 100m, Ana(), Beto());

        Of(result, "Ana").Should().Be(633.33m);
        Of(result, "Beto").Should().Be(466.67m);
    }

    [Fact]
    public void Publishing_AskForTheMissingFixedAmounts()
    {
        // Arrange: fixed rent, but nobody has an amount yet
        var period = new BillingPeriod(new ReferenceMonth(2026, 11),
            new BillingSettings(Percentage.FromPercent(50m), Money.Zero, RentSplitRule.Fixed, BillsSplitRule.Included));
        var resident = new Resident("Ana");
        period.AssignResident(resident, new Room("Grande", new RoomScore(8m), 1));

        // Act + Assert: without Ana's amount it cannot be published
        var publish = () => period.Publish(DateTimeOffset.UnixEpoch);
        publish.Should().Throw<Exceptions.DomainException>().WithMessage("*fixed amount*Ana*");

        // With it, it can (no rent expense is needed with a fixed rent)
        period.SetOccupancySplit(resident.Id, new Money(900m), null);
        period.Publish(DateTimeOffset.UnixEpoch);
        period.Statements.Single().AmountDue.Should().Be(new Money(900m));
    }
}
