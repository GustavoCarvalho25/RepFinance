using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc;
using RepFinance.Api.Tests.Infrastructure;

namespace RepFinance.Api.Tests.Endpoints;

/// <summary>Each kind of failure becomes the right HTTP status with a Problem Details body.</summary>
public class ErrorResponseTests(ApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task GetUnknownMonth_ShouldReturn404()
    {
        var response = await Client.GetAsync("/api/billing-periods/2030-01");

        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        var problem = await response.Content.ReadFromJsonAsync<ProblemDetails>(Json);
        problem!.Detail.Should().Contain("2030-01");
    }

    [Fact]
    public async Task GetMonthInWrongFormat_ShouldReturn400()
    {
        var response = await Client.GetAsync("/api/billing-periods/setembro");

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CreateResidentWithoutName_ShouldReturn400()
    {
        var response = await Client.PostAsJsonAsync("/api/residents", new { name = "  " }, Json);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task CreateRoomWithScoreAboveTen_ShouldReturn400()
    {
        var response = await Client.PostAsJsonAsync("/api/rooms", new { name = "Suíte", score = 11m, capacity = 2 }, Json);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task OpeningTheSameMonthTwice_ShouldReturn422()
    {
        var request = new { referenceMonth = "2026-11", copyOccupanciesFromPrevious = false };
        (await Client.PostAsJsonAsync("/api/billing-periods", request, Json)).StatusCode.Should().Be(HttpStatusCode.Created);

        var second = await Client.PostAsJsonAsync("/api/billing-periods", request, Json);

        second.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
        var problem = await second.Content.ReadFromJsonAsync<ProblemDetails>(Json);
        problem!.Detail.Should().Contain("already exists");
    }

    [Fact]
    public async Task UnknownExpenseCategory_ShouldReturn400()
    {
        await Client.PostAsJsonAsync("/api/billing-periods", new { referenceMonth = "2026-12", copyOccupanciesFromPrevious = false }, Json);

        var response = await Client.PostAsJsonAsync("/api/billing-periods/2026-12/expenses",
            new { category = "Cerveja", description = "Festa", amount = 100m }, Json);

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task WhatsAppMessageBeforePublishing_ShouldReturn422()
    {
        await Client.PostAsJsonAsync("/api/billing-periods", new { referenceMonth = "2027-01", copyOccupanciesFromPrevious = false }, Json);

        var response = await Client.GetAsync("/api/billing-periods/2027-01/whatsapp-message");

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }
}
