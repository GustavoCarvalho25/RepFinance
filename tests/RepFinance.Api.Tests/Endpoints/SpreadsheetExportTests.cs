using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using RepFinance.Api.Tests.Application;
using RepFinance.Api.Tests.Infrastructure;
using RepFinance.Application.Imports;

namespace RepFinance.Api.Tests.Endpoints;

/// <summary>Exporting months back to the layout of tabs 1, 2 and 4, to paste into the old spreadsheet.</summary>
public class SpreadsheetExportTests(ApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task Export_ShouldLayOutTheMonthsLikeTheSpreadsheetTabs()
    {
        // Arrange: the fake history (August closed, September open with Ana's R$ 25 of groceries)
        await ImportAsync();

        // Act
        var response = await Client.GetAsync("/api/exports/spreadsheet?from=2026-08&to=2026-09");

        // Assert: a real .xlsx that our own reader opens
        response.EnsureSuccessStatusCode();
        response.Content.Headers.ContentDisposition!.FileName.Should().Contain("repfinance-2026-08-a-2026-09.xlsx");
        await using var stream = await response.Content.ReadAsStreamAsync();
        var sheets = factory.Services.GetRequiredService<ISpreadsheetReader>().Read(stream);
        sheets.Select(s => s.Name).Should().Equal("1. Fluxo de Caixa", "2. Contas do Mês", "4. Controle de Pagamentos");

        // Tab 2: one row per month; "Arrecadado" only once the month is closed
        var bills = sheets[1];
        bills.Cell(1, 1).Text.Should().Be("Agosto");
        bills.Cell(1, 12).Number.Should().Be(FakeSheets.Spent(9)); // Gasto Total
        bills.Cell(1, 13).Number.Should().Be(FakeSheets.Collected(9)); // Arrecadado
        bills.Cell(1, 14).Number.Should().Be(FakeSheets.Collected(9) - FakeSheets.Spent(9)); // Lucro
        bills.Cell(2, 1).Text.Should().Be("Setembro");
        bills.Cell(2, 13).IsEmpty.Should().BeTrue();

        // Tab 4: residents down, months across, share without the kitty
        var payments = sheets[2];
        var ana = payments.Rows.Single(r => r.Count > 0 && r[0].Text == "Ana");
        ana[1].Number.Should().Be(510.10m);

        // Tab 1: a block per month; the advance is its own negative line, the rent line comes before discounting it
        var cashFlow = sheets[0];
        cashFlow.Rows.Should().Contain(r => r.Count > 1 && r[1].Text == "GASTOS Setembro");
        var september = cashFlow.Rows.SkipWhile(r => r.Count < 2 || r[1].Text != "GASTOS Setembro").ToList();
        september.Should().Contain(r => r.Count > 4 && r[2].Text == "Ana" && r[3].Text == "Compras" && r[4].Number == -25m);
        september.Should().Contain(r => r.Count > 4 && r[2].Text == "Ana" && r[3].Text == "Aluguel");
    }

    private async Task ImportAsync()
    {
        var file = XlsxBuilder.Build(FakeSheets.Bills(), FakeSheets.Payments(), FakeSheets.CashFlow(), FakeSheets.Calculation());
        using var content = new MultipartFormDataContent();
        var bytes = new ByteArrayContent(file);
        bytes.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        content.Add(bytes, "file", "planilha.xlsx");
        content.Add(new StringContent("{}"), "request");
        var response = await Client.PostAsync("/api/imports/spreadsheet", content);
        response.EnsureSuccessStatusCode();
        (await response.Content.ReadFromJsonAsync<HistoryImportResultDto>(Json))!.ClosedMonths.Should().Be(10);
    }
}
