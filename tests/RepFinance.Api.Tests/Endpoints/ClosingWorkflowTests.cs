using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using RepFinance.Api.Tests.Infrastructure;
using RepFinance.Application.BankStatements;
using RepFinance.Application.BillingPeriods;
using RepFinance.Application.Dashboard;
using RepFinance.Application.RecurringExpenses;
using RepFinance.Application.Residents;
using RepFinance.Application.Rooms;

namespace RepFinance.Api.Tests.Endpoints;

/// <summary>
/// The new closing routine: recurring expenses come pre-filled → edit what changed →
/// upload the bank statement → import the selected lines → dashboard.
/// </summary>
public class ClosingWorkflowTests(ApiFactory factory) : ApiTestBase(factory)
{
    private const string Month = "2026-11";
    private const string BasePath = $"/api/billing-periods/{Month}";

    private const string Ofx = """
        OFXHEADER:100
        DATA:OFXSGML
        CHARSET:1252

        <OFX><BANKMSGSRSV1><STMTTRNRS><STMTRS><BANKTRANLIST>
        <STMTTRN>
        <TRNTYPE>DEBIT
        <DTPOSTED>20261117
        <TRNAMT>-651.68
        <FITID>CPFL-1117
        <MEMO>PAGAMENTO DE PIX QR CODE CPFL PAULISTA
        </STMTTRN>
        <STMTTRN>
        <TRNTYPE>DEBIT
        <DTPOSTED>20261117
        <TRNAMT>-519.02
        <FITID>AGUA-1117
        <MEMO>PAGAMENTO DE BOLETO COMPANHIA SANEAMENTO DE BAURU
        </STMTTRN>
        <STMTTRN>
        <TRNTYPE>DEBIT
        <DTPOSTED>20261129
        <TRNAMT>-377.67
        <FITID>LOJA-1129
        <MEMO>PAGAMENTO DE PIX QR CODE LOJA EXEMPLO
        </STMTTRN>
        <STMTTRN>
        <TRNTYPE>CREDIT
        <DTPOSTED>20261110
        <TRNAMT>545.09
        <FITID>PIX-1110
        <MEMO>PIX RECEBIDO CICLANO
        </STMTTRN>
        </BANKTRANLIST></STMTRS></STMTTRNRS></BANKMSGSRSV1></OFX>
        """;

    [Fact]
    public async Task ClosingNovember_WithRecurringExpensesAndBankStatement()
    {
        // Arrange: settings
        await PostAsync<object>("/api/recurring-expenses", new { description = "Aluguel", category = "Rent", defaultAmount = 3203.72m });
        await PostAsync<object>("/api/recurring-expenses", new { description = "Fátima", category = "Housekeeping", defaultAmount = 600m });
        await PostAsync<object>("/api/recurring-expenses", new { description = "Vivo", category = "Internet", defaultAmount = 120m });
        await PostAsync<object>("/api/recurring-expenses", new { description = "Antiga", category = "Other", defaultAmount = 10m, isActive = false });
        var electricityBill = await PostAsync<RecurringExpenseDto>("/api/recurring-expenses", new { description = "Luz", category = "Electricity" }); // no default
        await PostAsync<object>("/api/import-rules", new { pattern = "cpfl", category = "Electricity", description = "Luz" });
        await PostAsync<object>("/api/import-rules", new { pattern = "Saneamento", category = "Water", description = "Água" });

        var room = await PostAsync<RoomDto>("/api/rooms", new { name = "Suíte", score = 9m, capacity = 2 });
        var oscar = await PostAsync<ResidentDto>("/api/residents", new { name = "Oscar" });

        // Act 1: opening the month brings the ACTIVE recurring expenses; electricity (no default) is pending
        var period = await PostAsync<BillingPeriodDto>("/api/billing-periods", new { referenceMonth = Month });
        period.Expenses.Should().HaveCount(3).And.OnlyContain(e => e.Source == "Recurring");
        period.PendingExpenses.Should().ContainSingle().Which.Description.Should().Be("Luz");
        period = await PostAsync<BillingPeriodDto>($"{BasePath}/occupancies", new { residentId = oscar.Id, roomId = room.Id });

        var publishTooEarly = await Client.PostAsync($"{BasePath}/publish", null);
        publishTooEarly.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        // Act 2: this month's internet bill was different → edit it in place
        var internet = period.Expenses.Single(e => e.Category == "Internet");
        var updateResponse = await Client.PutAsJsonAsync($"{BasePath}/expenses/{internet.Id}",
            new { category = "Internet", description = "Vivo", amount = 122.55m }, Json);
        await EnsureOk(updateResponse);

        // Act 3: upload the statement
        var statement = await UploadAsync("extrato.ofx", Ofx);

        statement.Format.Should().Be("OFX");
        statement.Lines.Should().HaveCount(4);
        var electricity = statement.Lines.Single(l => l.Description.Contains("CPFL"));
        electricity.Direction.Should().Be("Debit");
        electricity.SuggestedCategory.Should().Be("Electricity");
        electricity.SuggestedDescription.Should().Be("Luz");
        statement.Lines.Single(l => l.Description.Contains("LOJA")).SuggestedCategory.Should().BeNull(); // no rule
        statement.Lines.Single(l => l.Description.Contains("CICLANO")).Direction.Should().Be("Credit");

        // Act 4: import the debits. The CPFL line FILLS the pending "Luz"; the shop goes as groceries.
        var toImport = statement.Lines
            .Where(l => l.Direction == "Debit")
            .Select(l => new
            {
                category = l.SuggestedCategory ?? "Groceries",
                description = l.SuggestedDescription,
                amount = l.Amount,
                externalReference = l.Reference,
                recurringExpenseId = l.SuggestedCategory == "Electricity" ? electricityBill.Id : (Guid?)null
            })
            .ToList();

        period = await PostAsync<BillingPeriodDto>($"{BasePath}/expenses/batch", toImport);

        // Assert: 3 recurring (one edited) + 3 imported
        period.Expenses.Should().HaveCount(6);
        period.Expenses.Count(e => e.Source == "BankStatement").Should().Be(3);
        period.Expenses.Single(e => e.Category == "Internet").Amount.Should().Be(122.55m);
        period.PendingExpenses.Should().BeEmpty();
        period.Expenses.Single(e => e.Category == "Electricity").RecurringExpenseId.Should().Be(electricityBill.Id);
        period.TotalExpenses.Should().Be(3203.72m + 600m + 122.55m + 651.68m + 519.02m + 377.67m);

        // The same statement again: imported lines are flagged, and importing them twice is refused
        var again = await UploadAsync("extrato.ofx", Ofx);
        again.Lines.Where(l => l.Direction == "Debit").Should().OnlyContain(l => l.AlreadyImported);

        var duplicate = await Client.PostAsJsonAsync($"{BasePath}/expenses/batch", toImport.Take(1), Json);
        duplicate.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        // Dashboard
        var dashboard = await GetAsync<DashboardDto>("/api/dashboard?months=6");
        var november = dashboard.Months.Should().ContainSingle().Subject;
        november.ByCategory.Should().ContainSingle(c => c.Category == "Electricity").Which.Amount.Should().Be(651.68m);
        november.TotalExpenses.Should().Be(period.TotalExpenses);
        dashboard.Residents.Should().ContainSingle().Which.ResidentName.Should().Be("Oscar");
    }

    [Fact]
    public async Task PendingBill_CanBeFilledFromTheModalOrDismissed()
    {
        // Arrange
        var water = await PostAsync<RecurringExpenseDto>("/api/recurring-expenses", new { description = "Água", category = "Water", defaultAmount = 0m });
        var gas = await PostAsync<RecurringExpenseDto>("/api/recurring-expenses", new { description = "Gás", category = "Gas" });
        water.DefaultAmount.Should().BeNull(); // 0 = "no default"

        var period = await PostAsync<BillingPeriodDto>("/api/billing-periods", new { referenceMonth = "2026-12" });
        period.PendingExpenses.Should().HaveCount(2);

        // Act: fill water in the modal, dismiss gas (no refill this month)
        period = await PostAsync<BillingPeriodDto>($"/api/billing-periods/2026-12/pending-expenses/{water.Id}", new { amount = 519.02m, saveAsDefault = true });
        var dismissed = await Client.DeleteAsync($"/api/billing-periods/2026-12/pending-expenses/{gas.Id}");
        await EnsureOk(dismissed);
        period = (await dismissed.Content.ReadFromJsonAsync<BillingPeriodDto>(Json))!;

        // Assert
        period.PendingExpenses.Should().BeEmpty();
        period.Expenses.Should().ContainSingle(e => e.Description == "Água").Which.Amount.Should().Be(519.02m);

        var recurring = await GetAsync<List<RecurringExpenseDto>>("/api/recurring-expenses");
        recurring.Single(r => r.Id == water.Id).DefaultAmount.Should().Be(519.02m); // next month comes filled
        recurring.Single(r => r.Id == gas.Id).DefaultAmount.Should().BeNull();
    }

    [Fact]
    public async Task ChangingTheSplitRules_ShouldApplyToTheMonth()
    {
        await PostAsync<object>("/api/billing-periods", new { referenceMonth = "2026-12" });

        var response = await Client.PutAsJsonAsync("/api/billing-periods/2026-12/settings", new { sharedAreaPercent = 40m, kittyPerResident = 15m }, Json);
        await EnsureOk(response);
        var period = (await response.Content.ReadFromJsonAsync<BillingPeriodDto>(Json))!;

        period.SharedAreaPercent.Should().Be(40m);
        period.KittyPerResident.Should().Be(15m);
    }

    [Fact]
    public async Task UploadingAnUnsupportedFile_ShouldReturn400()
    {
        var response = await Client.PostAsync("/api/bank-statements", FileContent("planilha.xlsx", "not a statement"));

        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    [Fact]
    public async Task ImportRuleWithDuplicatedPattern_ShouldReturn422()
    {
        await PostAsync<object>("/api/import-rules", new { pattern = "CPFL", category = "Electricity" });

        var response = await Client.PostAsJsonAsync("/api/import-rules", new { pattern = "cpfl", category = "Water" }, Json);

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    private async Task<BankStatementDto> UploadAsync(string fileName, string content)
    {
        var response = await Client.PostAsync("/api/bank-statements", FileContent(fileName, content));
        await EnsureOk(response);
        return (await response.Content.ReadFromJsonAsync<BankStatementDto>(Json))!;
    }

    private static MultipartFormDataContent FileContent(string fileName, string content)
    {
        var file = new ByteArrayContent(Encoding.Latin1.GetBytes(content));
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        return new MultipartFormDataContent { { file, "file", fileName } };
    }

    private static async Task EnsureOk(HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");
    }
}
