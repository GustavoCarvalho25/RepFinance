using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using RepFinance.Api.Tests.Application;
using RepFinance.Api.Tests.Infrastructure;
using RepFinance.Application.Dashboard;
using RepFinance.Application.Expenses;
using RepFinance.Application.Imports;

namespace RepFinance.Api.Tests.Endpoints;

/// <summary>Fixing categories of the whole history at once (e.g. the dog's column imported as "Other").</summary>
public class ExpenseCatalogTests(ApiFactory factory) : ApiTestBase(factory)
{
    [Fact]
    public async Task Recategorizing_ShouldMoveTheExpenseInEveryMonth_ButNeverTheRentOfClosedMonths()
    {
        // Arrange: the history of the fake spreadsheet, "Fatima" left as the importer guessed
        await ImportAsync();
        var before = (await GetAsync<List<ExpenseDescriptionDto>>("/api/expenses/descriptions"))
            .Single(d => d.Description == "Fatima");

        // Act
        var result = await PutAsync<RecategorizeResultDto>("/api/expenses/category",
            new { description = "fatima", from = before.Category.ToString(), to = "Pet" });

        // Assert: every month changed, amounts untouched
        result.Changed.Should().Be(before.Count);
        var after = (await GetAsync<List<ExpenseDescriptionDto>>("/api/expenses/descriptions")).Single(d => d.Description == "Fatima");
        after.Category.ToString().Should().Be("Pet");
        after.Total.Should().Be(before.Total);

        var dashboard = await GetAsync<DashboardDto>("/api/dashboard?months=0");
        dashboard.Months.Should().HaveCount(11);
        dashboard.Expenses.Where(e => e.Description == "Fatima").Should().OnlyContain(e => e.Category == "Pet");

        // The rent is split by room score: closed months keep it
        var rent = await Client.PutAsJsonAsync("/api/expenses/category", new { description = "Aluguel", from = "Rent", to = "Other" }, Json);
        rent.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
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
