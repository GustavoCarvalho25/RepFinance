using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using RepFinance.Api.Tests.Application;
using RepFinance.Api.Tests.Infrastructure;
using RepFinance.Application.BillingPeriods;
using RepFinance.Application.CashFlow;
using RepFinance.Application.Imports;
using RepFinance.Application.Residents;

namespace RepFinance.Api.Tests.Endpoints;

/// <summary>Old spreadsheet → preview → import → stay of each resident and cash flow.</summary>
public class HistoryImportTests(ApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task ImportingTheSpreadsheet_ShouldMatchTab2AndLeaveTheCurrentMonthReadyToPublish()
    {
        // Arrange: Ana already exists here
        var ana = await PostAsync<ResidentDto>("/api/residents", new { name = "Ana" });
        var file = XlsxBuilder.Build(FakeSheets.Bills(), FakeSheets.Payments(), FakeSheets.CashFlow(), FakeSheets.Calculation());

        // Act 1: preview (nothing saved)
        var preview = await PostFileAsync<HistoryImportPreviewDto>("/api/imports/spreadsheet/preview", file);

        // Assert 1
        preview.Months.Should().HaveCount(11);
        preview.Months.Should().ContainSingle(m => m.Outcome == "Open")
            .Which.ResidentCount.Should().Be(3); // September, with who lives where (tab 3)
        preview.Rooms.Should().HaveCount(2);
        preview.SharedAreaPercent.Should().Be(50m);
        preview.Names.Single(n => n.Name == "Ana").SuggestedResidentId.Should().Be(ana.Id);
        preview.Names.Single(n => n.Name == "Rep").SuggestedAction.Should().Be("House");
        preview.Names.Single(n => n.Name == "Caio").SuggestedAction.Should().Be("New");
        preview.Names.Single(n => n.Name == "Caio").RentMonths.Should().HaveCount(8).And.StartWith("2026-01");
        (await GetAsync<List<BillingPeriodSummaryDto>>("/api/billing-periods")).Should().BeEmpty();

        // Act 2: import; "Caio" will be called "Caio C."; "Fatima" is the housekeeper
        var result = await PostFileAsync<HistoryImportResultDto>("/api/imports/spreadsheet", file, new
        {
            names = new object[] { new { name = "Caio", action = "New", newName = "Caio C." } },
            categories = new object[] { new { description = "Fatima", category = "Housekeeping" } }
        });

        // Assert 2
        result.ClosedMonths.Should().Be(10);
        result.OpenMonths.Should().Be(1);
        result.CreatedResidents.Should().BeEquivalentTo(["Beto", "Caio C."]);

        // Each month adds up like tab 2: in = "Arrecadado", out = "Gasto Total", result = "Lucro"
        var cashFlow = await GetAsync<CashFlowDto>("/api/cash-flow");
        var august = cashFlow.Months.Single(m => m.ReferenceMonth == "2026-08");
        august.In.Should().Be(FakeSheets.Collected(9));
        august.Out.Should().Be(FakeSheets.Spent(9));
        august.Net.Should().Be(30m); // R$ 10 of kitty from each of the 3
        cashFlow.Months.Single(m => m.ReferenceMonth == "2025-11").Detailed.Should().BeTrue();

        var detail = await GetAsync<CashFlowMonthDetailDto>("/api/cash-flow/2026-08");
        detail.Lines.Should().Contain(l => l.Kind == "Bill" && l.What == "Luz" && l.Amount == -200m);

        var stays = await GetAsync<List<ResidentStayDto>>("/api/residents/history");
        var caio = stays.Single(s => s.Name == "Caio C.");
        caio.FirstMonth.Should().Be("2026-01");
        caio.LastMonth.Should().Be("2026-09"); // lives in the room of tab 3, in the open month
        caio.Months.Where(m => m.Paid is not null).Should().OnlyContain(m => m.Paid == m.AmountDue);

        var august2026 = await GetAsync<BillingPeriodDto>("/api/billing-periods/2026-08");
        august2026.Expenses.Single(e => e.Description == "Fatima").Category.Should().Be("Housekeeping");
        august2026.Statements.Single(s => s.ResidentName == "Ana").AmountDue.Should().Be(520.10m); // share + R$ 10

        var september = await GetAsync<BillingPeriodDto>("/api/billing-periods/2026-09");
        september.Status.Should().Be("Open");
        september.Occupancies.Should().HaveCount(3);
        september.SharedAreaPercent.Should().Be(50m);
        september.KittyPerResident.Should().Be(10m);
        september.TotalExpenses.Should().Be(1225m);
        september.Expenses.Single(e => e.Description == "Compras").PaidByResidentName.Should().Be("Ana"); // from tab 1

        // Ana's R$ 25 of groceries is an advance of her rent: in and out at once, result unchanged
        var septemberFlow = cashFlow.Months.Single(m => m.ReferenceMonth == "2026-09");
        septemberFlow.Advances.Should().Be(25m);
        septemberFlow.In.Should().Be(25m); // nobody paid yet: only the advance
        septemberFlow.Out.Should().Be(25m); // the other bills are still to pay
        septemberFlow.Net.Should().Be(0m);
        var septemberDetail = await GetAsync<CashFlowMonthDetailDto>("/api/cash-flow/2026-09");
        septemberDetail.Lines.Should().ContainSingle(l => l.Kind == "Advance")
            .Which.Should().Match<CashFlowLineDto>(l => l.Who == "Ana" && l.What == "Compras" && l.Amount == 25m);

        var rooms = await GetAsync<List<RepFinance.Application.Rooms.RoomDto>>("/api/rooms");
        rooms.Should().ContainSingle(r => r.Name == "Quartinho" && r.Score == 6.75m);

        // Importing again changes nothing: existing months are skipped
        var again = await PostFileAsync<HistoryImportResultDto>("/api/imports/spreadsheet", file);
        again.ClosedMonths.Should().Be(0);
        again.SkippedMonths.Should().HaveCount(11);
    }

    private async Task<T> PostFileAsync<T>(string url, byte[] file, object? request = null)
    {
        var content = new ByteArrayContent(file);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        var form = new MultipartFormDataContent { { content, "file", "planilha.xlsx" } };
        if (request is not null)
            form.Add(new StringContent(JsonSerializer.Serialize(request, Json)), "request");

        var response = await Client.PostAsync(url, form);
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");

        return (await response.Content.ReadFromJsonAsync<T>(Json))!;
    }
}
