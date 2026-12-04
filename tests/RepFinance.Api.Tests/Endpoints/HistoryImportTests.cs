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
    public async Task ImportingTheSpreadsheet_ShouldCreateClosedMonthsResidentsAndCashFlow()
    {
        // Arrange: Ana already exists here, with another spelling in the spreadsheet handled by the mapping
        var ana = await PostAsync<ResidentDto>("/api/residents", new { name = "Ana" });
        var file = XlsxBuilder.Build(FakeSheets.Payments(), FakeSheets.CashFlow());

        // Act 1: preview (nothing saved)
        var preview = await PostFileAsync<HistoryImportPreviewDto>("/api/imports/spreadsheet/preview", file);

        // Assert 1
        preview.Months.Should().Contain(m => m.Outcome == "Open"); // the latest block, rent not calculated yet
        preview.Names.Single(n => n.Name == "Ana").SuggestedResidentId.Should().Be(ana.Id);
        preview.Names.Single(n => n.Name == "Rep").SuggestedAction.Should().Be("House");
        preview.Names.Single(n => n.Name == "Caio").SuggestedAction.Should().Be("New");
        preview.Names.Single(n => n.Name == "Caio").RentMonths.Should().HaveCount(9).And.StartWith("2025-12");
        (await GetAsync<List<BillingPeriodSummaryDto>>("/api/billing-periods")).Should().BeEmpty();

        // Act 2: import, "Caio" will be called "Caio C." here; "Agua" is categorized by hand
        var result = await PostFileAsync<HistoryImportResultDto>("/api/imports/spreadsheet", file, new
        {
            names = new object[] { new { name = "Caio", action = "New", newName = "Caio C." } },
            categories = new object[] { new { description = "Agua", category = "Water" } }
        });

        // Assert 2
        result.ClosedMonths.Should().Be(11);
        result.OpenMonths.Should().Be(1);
        result.CreatedResidents.Should().BeEquivalentTo(["Beto", "Caio C."]);

        var stays = await GetAsync<List<ResidentStayDto>>("/api/residents/history");
        var caio = stays.Single(s => s.Name == "Caio C.");
        caio.FirstMonth.Should().Be("2025-12");
        caio.LastMonth.Should().Be("2026-08");
        caio.TotalPaid.Should().Be(caio.TotalDue);

        var cashFlow = await GetAsync<CashFlowDto>("/api/cash-flow");
        var august = cashFlow.Months.Single(m => m.ReferenceMonth == "2026-08");
        august.In.Should().Be(510.10m + 480.20m + 470.30m);
        august.Out.Should().Be(300m); // Beto's purchase was discounted from his rent, not paid by the house

        var detail = await GetAsync<CashFlowMonthDetailDto>("/api/cash-flow/2026-08");
        detail.Lines.Should().Contain(l => l.Kind == "ResidentPurchase" && l.Who == "Beto");

        var september = await GetAsync<BillingPeriodDto>("/api/billing-periods/2026-09");
        september.Status.Should().Be("Open");
        september.Expenses.Single().Category.Should().Be("Water");

        // Importing again changes nothing: existing months are skipped
        var again = await PostFileAsync<HistoryImportResultDto>("/api/imports/spreadsheet", file);
        again.ClosedMonths.Should().Be(0);
        again.SkippedMonths.Should().HaveCount(12);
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
