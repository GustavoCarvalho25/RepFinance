using System.Net;
using System.Net.Http.Json;
using RepFinance.Api.Tests.Infrastructure;
using RepFinance.Application.BillingPeriods;

namespace RepFinance.Api.Tests.Endpoints;

/// <summary>Fixing a month opened too early: bring the recurring bills registered later, or delete it and open again.</summary>
public class OpenMonthCorrectionsTests(ApiFactory factory) : ApiTestBase(factory)
{
    private const string Month = "2026-11";

    [Fact]
    public async Task RecurringBillsRegisteredLater_CanBeBroughtToTheOpenMonth()
    {
        // Arrange: the month was opened before any recurring bill existed
        var opened = await PostAsync<BillingPeriodDto>("/api/billing-periods", new { referenceMonth = Month });
        await PostAsync<object>("/api/recurring-expenses", new { description = "Internet", category = "Internet", defaultAmount = 120m });
        await PostAsync<object>("/api/recurring-expenses", new { description = "Luz", category = "Electricity" });

        // Act
        var brought = await PostAsync<BillingPeriodDto>($"/api/billing-periods/{Month}/recurring-expenses");
        var again = await PostAsync<BillingPeriodDto>($"/api/billing-periods/{Month}/recurring-expenses");

        // Assert: with a default amount it is an expense; without, it waits for the amount; nothing twice
        opened.Expenses.Should().BeEmpty();
        brought.Expenses.Should().ContainSingle(e => e.Description == "Internet" && e.Amount == 120m);
        brought.PendingExpenses.Should().ContainSingle(p => p.Description == "Luz");
        again.Expenses.Should().HaveCount(1);
        again.PendingExpenses.Should().HaveCount(1);
    }

    [Fact]
    public async Task AnOpenMonth_CanBeDeletedAndOpenedAgain()
    {
        // Arrange
        await PostAsync<BillingPeriodDto>("/api/billing-periods", new { referenceMonth = Month });
        await PostAsync<object>("/api/recurring-expenses", new { description = "Internet", category = "Internet", defaultAmount = 120m });

        // Act
        var delete = await Client.DeleteAsync($"/api/billing-periods/{Month}");
        var gone = await Client.GetAsync($"/api/billing-periods/{Month}");
        var reopened = await PostAsync<BillingPeriodDto>("/api/billing-periods", new { referenceMonth = Month });

        // Assert
        delete.StatusCode.Should().Be(HttpStatusCode.NoContent);
        gone.StatusCode.Should().Be(HttpStatusCode.NotFound);
        reopened.Expenses.Should().ContainSingle(e => e.Description == "Internet");
    }
}
