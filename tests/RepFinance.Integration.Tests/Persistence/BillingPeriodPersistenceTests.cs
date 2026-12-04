using Microsoft.EntityFrameworkCore;
using RepFinance.Domain.Entities;
using RepFinance.Domain.Enums;
using RepFinance.Domain.Tests.Scenarios;
using RepFinance.Domain.ValueObjects;
using RepFinance.Infrastructure.Persistence.Repositories;
using RepFinance.Integration.Tests.Infrastructure;

namespace RepFinance.Integration.Tests.Persistence;

/// <summary>
/// Saves the real September/2026 month in Postgres and reads it back with a NEW DbContext
/// (nothing cached in memory), proving the mapping keeps every rule and every cent.
/// </summary>
public class BillingPeriodPersistenceTests(PostgresFixture fixture) : IntegrationTestBase(fixture)
{
    private static readonly ReferenceMonth September = new(2026, 9);

    [Fact]
    public async Task SaveAndReload_ShouldRestoreTheWholeAggregate()
    {
        // Arrange
        var scenario = new September2026Scenario();
        var period = scenario.BillingPeriodWithItemizedExpenses();
        var expectedStatements = period.PreviewStatements();
        await SaveAsync(period);

        // Act
        await using var context = CreateContext();
        var loaded = await new BillingPeriodRepository(context).GetByReferenceMonthAsync(September);

        // Assert
        loaded.Should().NotBeNull();
        loaded!.Status.Should().Be(BillingPeriodStatus.Open);
        loaded.Settings.Should().Be(BillingSettings.Default);
        loaded.Expenses.Should().HaveCount(18);
        loaded.Occupancies.Should().HaveCount(14);
        loaded.Adjustments.Should().HaveCount(3);
        loaded.TotalExpenses.Should().Be(new Money(6475.16m));

        loaded.PreviewStatements().Should().BeEquivalentTo(expectedStatements);
    }

    [Fact]
    public async Task SaveAndReload_ShouldKeepRoomScoresWithoutTruncation()
    {
        // Arrange: 59/6 = 9.8333… with 28 decimal places
        var scenario = new September2026Scenario();
        await SaveAsync(scenario.BillingPeriodWithItemizedExpenses());

        // Act
        await using var context = CreateContext();
        var loaded = await new BillingPeriodRepository(context).GetByReferenceMonthAsync(September);

        // Assert
        loaded!.Occupancies.First(o => o.RoomName == "Suíte").RoomScore.Should().Be(new RoomScore(59m / 6m));
    }

    [Fact]
    public async Task Publish_ShouldPersistFrozenStatements()
    {
        // Arrange
        var publishedAt = new DateTimeOffset(2026, 10, 1, 9, 30, 0, TimeSpan.FromHours(-3));
        var period = new September2026Scenario().BillingPeriodWithItemizedExpenses();
        period.Publish(publishedAt);
        await SaveAsync(period);

        // Act
        await using var context = CreateContext();
        var loaded = await new BillingPeriodRepository(context).GetByIdAsync(period.Id);

        // Assert
        loaded!.Status.Should().Be(BillingPeriodStatus.Published);
        loaded.PublishedAt.Should().Be(publishedAt); // same instant, stored as UTC
        loaded.Statements.Should().HaveCount(14);
        loaded.Statements.Single(s => s.ResidentName == "Tiriça").AmountDue.Should().Be(new Money(442.73m));
        loaded.Statements.Sum(s => s.RentSubtotal).Should().Be(new Money(6475.16m));
    }

    [Fact]
    public async Task ChangesAfterLoading_ShouldInsertAndDeleteChildRows()
    {
        // Arrange
        var period = new September2026Scenario().BillingPeriodWithItemizedExpenses();
        await SaveAsync(period);

        // Act: load in one context, change, save
        await using (var context = CreateContext())
        {
            var loaded = await new BillingPeriodRepository(context).GetByIdAsync(period.Id);
            var gas = loaded!.Expenses.Single(e => e.Category == ExpenseCategory.Gas);

            loaded.RemoveExpense(gas.Id);
            loaded.AddExpense(ExpenseCategory.Gas, "Gás (corrigido)", new Money(125m));

            await context.SaveChangesAsync();
        }

        // Assert: read again from a clean context
        await using var verification = CreateContext();
        var reloaded = await new BillingPeriodRepository(verification).GetByIdAsync(period.Id);

        reloaded!.Expenses.Should().ContainSingle(e => e.Category == ExpenseCategory.Gas)
            .Which.Amount.Should().Be(new Money(125m));
        reloaded.TotalExpenses.Should().Be(new Money(6480.16m)); // 6475,16 − 120 + 125

        // The removed row must be gone from the table, not left behind as an orphan.
        (await verification.Set<Expense>().CountAsync()).Should().Be(18);
    }

    [Fact]
    public async Task RemovingAnAdjustment_ShouldDeleteTheRow()
    {
        // Arrange
        var period = new September2026Scenario().BillingPeriodWithItemizedExpenses();
        await SaveAsync(period);

        // Act
        await using (var context = CreateContext())
        {
            var loaded = await new BillingPeriodRepository(context).GetByIdAsync(period.Id);
            loaded!.RemoveAdjustment(loaded.Adjustments.First().Id);
            await context.SaveChangesAsync();
        }

        // Assert
        await using var verification = CreateContext();
        (await verification.Set<Adjustment>().CountAsync()).Should().Be(2);
    }

    [Fact]
    public async Task SavingTwoPeriodsForTheSameMonth_ShouldBeRejectedByTheDatabase()
    {
        // Arrange
        await SaveAsync(new BillingPeriod(September, BillingSettings.Default));

        // Act
        var act = () => SaveAsync(new BillingPeriod(September, BillingSettings.Default));

        // Assert: the unique index on ReferenceMonth is the last line of defense
        await act.Should().ThrowAsync<DbUpdateException>();
    }

    [Fact]
    public async Task GetLatest_ShouldReturnTheMostRecentMonth()
    {
        // Arrange
        await SaveAsync(new BillingPeriod(new ReferenceMonth(2026, 8), BillingSettings.Default));
        await SaveAsync(new BillingPeriod(new ReferenceMonth(2026, 10), BillingSettings.Default));
        await SaveAsync(new BillingPeriod(new ReferenceMonth(2025, 12), BillingSettings.Default));

        // Act
        await using var context = CreateContext();
        var latest = await new BillingPeriodRepository(context).GetLatestAsync();

        // Assert
        latest!.ReferenceMonth.Should().Be(new ReferenceMonth(2026, 10));
    }

    private async Task SaveAsync(BillingPeriod period)
    {
        await using var context = CreateContext();
        new BillingPeriodRepository(context).Add(period);
        await context.SaveChangesAsync();
    }
}
