using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using RepFinance.Api.Tests.Infrastructure;
using RepFinance.Application.BillingPeriods;
using RepFinance.Application.Imports;
using RepFinance.Application.Residents;

namespace RepFinance.Api.Tests.Endpoints;

/// <summary>Any house brings its history through the RepFin template (plain Excel, columns found by title).</summary>
public class TemplateImportTests(ApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task TheTemplate_IsAnExcelWithInstructionsAndTheFourSheets()
    {
        var response = await Client.GetAsync("/api/imports/template");
        response.EnsureSuccessStatusCode();

        await using var stream = await response.Content.ReadAsStreamAsync();
        var sheets = factory.Services.GetRequiredService<ISpreadsheetReader>().Read(stream);

        sheets.Select(s => s.Name).Should().Equal("Instruções", "Moradores", "Quartos", "Despesas", "Cobranças");
        sheets.Single(s => s.Name == "Cobranças").Rows[0].Select(c => c.Text).Should().Contain("Valor cobrado");
    }

    [Fact]
    public async Task AFilledTemplate_ImportsTheMonths_WithResidentsChargesAndPayments()
    {
        // Arrange: Ana already exists; columns in a different order than the template, months typed in two formats
        await PostAsync<ResidentDto>("/api/residents", new { name = "Ana" });
        var file = XlsxBuilder.Build(
            Sheet("Moradores", ["Nome", "Nome no extrato"], ["Ana", ""], ["Beto", "ROBERTO S"]),
            Sheet("Despesas", ["Valor", "Mês", "Descrição", "Categoria", "Quem pagou"],
                ["1000", "2026-01", "Aluguel", "Aluguel", ""],
                ["150,50", "01/2026", "Luz", "Luz", ""],
                ["40", "2026-01", "Cabo de rede", "Manutenção", "Beto"],
                ["1000", "2026-02", "Aluguel", "Aluguel", ""]),
            Sheet("Cobranças", ["Mês", "Morador", "Valor cobrado", "Valor pago", "Data do pagamento"],
                ["2026-01", "Ana", "595,25", "595,25", "05/02/2026"],
                ["2026-01", "beto", "555,25", "500", ""]));

        // Act
        var preview = await PostFileAsync<TemplatePreviewDto>("/api/imports/template/preview", file);
        var result = await PostFileAsync<TemplateImportResultDto>("/api/imports/template", file);

        // Assert: January closed with both; February (no charges, the latest) stays open
        preview.Months.Should().HaveCount(2);
        preview.Residents.Should().Contain(r => r.Name == "Beto" && !r.AlreadyExists);
        result.ImportedMonths.Should().Be(2);
        result.CreatedResidents.Should().Equal("Beto");

        var january = await GetAsync<BillingPeriodDto>("/api/billing-periods/2026-01");
        january.Status.Should().Be("Closed");
        january.TotalExpenses.Should().Be(1190.50m);
        january.Statements.Single(s => s.ResidentName == "Beto").AmountDue.Should().Be(555.25m);
        january.Expenses.Single(e => e.Description == "Cabo de rede").PaidByResidentName.Should().Be("Beto");
        (await GetAsync<BillingPeriodDto>("/api/billing-periods/2026-02")).Status.Should().Be("Open");

        // Importing again changes nothing
        (await PostFileAsync<TemplateImportResultDto>("/api/imports/template", file)).ImportedMonths.Should().Be(0);
    }

    /// <summary>A sheet typed as text (as someone filling the template by hand would), the first row being the titles.</summary>
    private static SpreadsheetSheet Sheet(string name, string[] titles, params string[][] rows) =>
        new(name, new[] { titles }.Concat(rows)
            .Select(r => (IReadOnlyList<SpreadsheetCell>)r.Select(text => new SpreadsheetCell(text, null)).ToList())
            .ToList());

    private async Task<T> PostFileAsync<T>(string url, byte[] file)
    {
        var content = new ByteArrayContent(file);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        var response = await Client.PostAsync(url, new MultipartFormDataContent { { content, "file", "modelo.xlsx" } });
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
        return (await response.Content.ReadFromJsonAsync<T>(Json))!;
    }
}
