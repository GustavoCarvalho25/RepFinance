using RepFinance.Domain.Entities;
using RepFinance.Domain.Enums;
using RepFinance.Domain.Exceptions;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Domain.Tests.Entities;

public class HistoricalImportTests
{
    private static readonly Guid Ana = Guid.NewGuid();
    private static readonly Guid Beto = Guid.NewGuid();

    [Fact]
    public void ImportHistory_WithResidents_ShouldComeClosedAndSettled()
    {
        // Arrange
        var month = new HistoricalMonth(
            new ReferenceMonth(2024, 3),
            [new HistoricalResident(Ana, "Ana", new Money(490m), Money.Zero, new Money(10m), Money.Zero), new HistoricalResident(Beto, "Beto", new Money(465m), new Money(30m), new Money(10m), new Money(5m))],
            [
                new HistoricalExpense(ExpenseCategory.Rent, "Aluguel", new Money(800m), null),
                new HistoricalExpense(ExpenseCategory.Groceries, "Compras", new Money(30m), Beto)
            ],
            [
                new HistoricalPayment(Ana, new Money(500m), new DateOnly(2024, 4, 30), "Importado"),
                new HistoricalPayment(Beto, new Money(450m), new DateOnly(2024, 4, 30), "Importado")
            ]);

        // Act
        var period = BillingPeriod.ImportHistory(month);

        // Assert
        period.Status.Should().Be(BillingPeriodStatus.Closed);
        period.IsImported.Should().BeTrue();
        period.IsSettled.Should().BeTrue();
        period.Statements.Should().HaveCount(2);
        period.BalanceOf(Ana).Should().Be(Money.Zero);
        period.Expenses.Single(e => e.IsRent).IsPaid.Should().BeTrue();
        period.Expenses.Single(e => !e.IsRent).PaidByResidentId.Should().Be(Beto);
        period.Statements.Single(st => st.ResidentId == Beto).AmountDue.Should().Be(new Money(450m)); // 465 + 10 kitty + 5 fine − 30 bought
    }

    [Fact]
    public void ImportHistory_WithoutResidents_ShouldComeOpenToBeFinishedHere()
    {
        var month = new HistoricalMonth(
            new ReferenceMonth(2026, 9), [],
            [new HistoricalExpense(ExpenseCategory.Water, "Água", new Money(519.02m), null)], []);

        var period = BillingPeriod.ImportHistory(month);

        period.Status.Should().Be(BillingPeriodStatus.Open);
        period.Expenses.Should().ContainSingle().Which.IsPaid.Should().BeFalse();
    }

    [Fact]
    public void Reopen_AnImportedClosedMonth_ShouldThrow()
    {
        var period = BillingPeriod.ImportHistory(new HistoricalMonth(
            new ReferenceMonth(2024, 3), [new HistoricalResident(Ana, "Ana", new Money(500m), Money.Zero, Money.Zero, Money.Zero)], [], []));

        var act = () => period.Reopen();

        act.Should().Throw<DomainException>().WithMessage("*spreadsheet*");
    }

    [Theory]
    [InlineData(2026, 1, -1, 2025, 12)]
    [InlineData(2025, 12, 1, 2026, 1)]
    [InlineData(2026, 9, -62, 2021, 7)]
    public void AddMonths_ShouldCrossYears(int year, int month, int add, int expectedYear, int expectedMonth) =>
        new ReferenceMonth(year, month).AddMonths(add).Should().Be(new ReferenceMonth(expectedYear, expectedMonth));
}
