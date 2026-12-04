using System.Net;
using System.Net.Http.Json;
using RepFinance.Api.Tests.Infrastructure;
using RepFinance.Application.BillingPeriods;
using RepFinance.Application.Residents;
using RepFinance.Application.Rooms;

namespace RepFinance.Api.Tests.Endpoints;

/// <summary>
/// The whole monthly routine through HTTP, with the real numbers of September/2026:
/// register rooms and residents → open the month → assign rooms → add expenses → preview → publish → WhatsApp.
/// </summary>
public class SeptemberFlowTests(ApiFactory factory) : ApiTestBase(factory)
{
    private const string Month = "2026-09";
    private const string BasePath = $"/api/billing-periods/{Month}";

    [Fact]
    public async Task ClosingSeptember_ShouldMatchTheSpreadsheetAndProduceTheWhatsAppMessage()
    {
        // Arrange: rooms and residents
        var rooms = new Dictionary<string, RoomDto>
        {
            ["Suíte"] = await CreateRoomAsync("Suíte", 59m / 6m, 2),
            ["Frente Maior"] = await CreateRoomAsync("Quarto Frente Maior", 47m / 6m, 2),
            ["Frente Menor"] = await CreateRoomAsync("Quarto Frente Menor", 6.5m, 2),
            ["Fundo Maior"] = await CreateRoomAsync("Quarto Fundo Maior", 8.95m, 3),
            ["Fundo Menor"] = await CreateRoomAsync("Quarto Fundo Menor", 7m, 2),
            ["Quartozinha"] = await CreateRoomAsync("Quartozinha", 2m, 1),
            ["Fodaragem"] = await CreateRoomAsync("Fodaragem", 0m, 2),
        };

        var assignments = new (string Resident, string Room)[]
        {
            ("Oscar", "Suíte"), ("Boli", "Suíte"),
            ("Tonny", "Frente Maior"), ("Buzz", "Frente Maior"),
            ("Tyrone", "Frente Menor"), ("Tiriça", "Frente Menor"),
            ("Tete", "Fundo Maior"), ("Prima", "Fundo Maior"), ("Chedder", "Fundo Maior"),
            ("Graja", "Fundo Menor"), ("Noiva", "Fundo Menor"),
            ("Xinxila", "Quartozinha"),
            ("DJ", "Fodaragem"), ("Madruga", "Fodaragem"),
        };

        var residents = new Dictionary<string, Guid>();
        foreach (var (name, _) in assignments)
            residents[name] = (await PostAsync<ResidentDto>("/api/residents", new { name })).Id;

        // Act 1: open the month and assign rooms
        var opened = await PostAsync<BillingPeriodDto>("/api/billing-periods", new { referenceMonth = Month, copyOccupanciesFromPrevious = false });
        opened.Status.Should().Be("Open");

        foreach (var (resident, room) in assignments)
            await PostAsync<BillingPeriodDto>($"{BasePath}/occupancies", new { residentId = residents[resident], roomId = rooms[room].Id });

        // Act 2: expenses (house account and paid by residents) and fines
        (string Category, string Description, decimal Amount, string? PaidBy)[] expenses =
        [
            ("Rent", "Aluguel", 3203.72m, null),
            ("Housekeeping", "Fátima", 600m, null),
            ("Security", "Guardinha", 50m, null),
            ("Water", "Água", 519.02m, null),
            ("Electricity", "Luz", 651.68m, null),
            ("Internet", "Vivo", 120m, null),
            ("Groceries", "Compras", 687.89m, null),
            ("Gas", "Gás", 120m, null),
            ("Subscription", "Gamepass", 76.90m, "Buzz"),
            ("Groceries", "Compras", 18.98m, "Tiriça"),
            ("Groceries", "Compras", 29.84m, "Noiva"),
            ("Groceries", "Compras", 35.10m, "Tonny"),
            ("Groceries", "Compras", 20.00m, "Tiriça"),
            ("Groceries", "Compras", 7.44m, "Chedder"),
            ("Maintenance", "Vidraceiro", 200m, "Tonny"),
            ("Groceries", "Uber Compras", 20.00m, "Noiva"),
            ("Maintenance", "Cadeado e vedante", 51.69m, "DJ"),
            ("Maintenance", "Cabo internet", 62.90m, "Madruga"),
        ];

        foreach (var (category, description, amount, paidBy) in expenses)
        {
            await PostAsync<BillingPeriodDto>($"{BasePath}/expenses", new
            {
                category,
                description,
                amount,
                paidByResidentId = paidBy is null ? (Guid?)null : residents[paidBy]
            });
        }

        foreach (var name in new[] { "Buzz", "Prima", "Chedder" })
            await PostAsync<BillingPeriodDto>($"{BasePath}/adjustments", new { residentId = residents[name], type = "Fine", amount = 10m, reason = "Multa" });

        // Assert 1: preview
        var preview = await GetAsync<List<StatementDto>>($"{BasePath}/preview");
        preview.Should().HaveCount(14);
        preview.Sum(s => s.RentSubtotal).Should().Be(6475.16m);
        preview.Single(s => s.ResidentName == "Oscar").AmountDue.Should().Be(545.09m);
        preview.Single(s => s.ResidentName == "Tonny").AmountDue.Should().Be(271.96m);
        preview.Single(s => s.ResidentName == "Tiriça").AmountDue.Should().Be(442.73m);

        // Act 3: publish
        var published = await PostAsync<BillingPeriodDto>($"{BasePath}/publish");

        // Assert 2: frozen statements and the message for the group
        published.Status.Should().Be("Published");
        published.StatementsArePreview.Should().BeFalse();
        published.TotalExpenses.Should().Be(6475.16m);
        published.TotalDue.Should().Be(preview.Sum(s => s.AmountDue));

        var message = await Client.GetStringAsync($"{BasePath}/whatsapp-message");
        message.Should().StartWith("*Aluguel 09/2026*");
        message.Should().Contain("Total das contas: R$ 6.475,16");
        message.Should().Contain("• Oscar: R$ 545,09");
        message.Should().Contain("• Tonny: R$ 271,96 (reembolso de R$ 235,10)");
        message.Should().Contain("• Buzz: R$ 440,16 (multa de R$ 10,00; reembolso de R$ 76,90)");

        // Assert 3: a published month can no longer change
        var lateExpense = await Client.PostAsJsonAsync($"{BasePath}/expenses",
            new { category = "Other", description = "Pizza", amount = 50m }, Json);
        lateExpense.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    [Fact]
    public async Task OpeningOctober_ShouldCopyOccupanciesAndSettingsFromSeptember()
    {
        // Arrange
        var suite = await CreateRoomAsync("Suíte", 9m, 2);
        var oscar = await PostAsync<ResidentDto>("/api/residents", new { name = "Oscar" });
        var cadu = await PostAsync<ResidentDto>("/api/residents", new { name = "Cadu" });

        await PostAsync<BillingPeriodDto>("/api/billing-periods", new { referenceMonth = Month, copyOccupanciesFromPrevious = false });
        await PostAsync<BillingPeriodDto>($"{BasePath}/occupancies", new { residentId = oscar.Id, roomId = suite.Id });
        await PostAsync<BillingPeriodDto>($"{BasePath}/occupancies", new { residentId = cadu.Id, roomId = suite.Id });

        await PostAsync<ResidentDto>($"/api/residents/{cadu.Id}/deactivate"); // Cadu moved out

        // Act
        var october = await PostAsync<BillingPeriodDto>("/api/billing-periods", new { referenceMonth = "2026-10" });

        // Assert
        october.Occupancies.Should().ContainSingle().Which.ResidentName.Should().Be("Oscar");
        october.SharedAreaPercent.Should().Be(50m);
        october.KittyPerResident.Should().Be(10m);
        october.Expenses.Should().BeEmpty();
    }

    private Task<RoomDto> CreateRoomAsync(string name, decimal score, int capacity) =>
        PostAsync<RoomDto>("/api/rooms", new { name, score, capacity });
}
