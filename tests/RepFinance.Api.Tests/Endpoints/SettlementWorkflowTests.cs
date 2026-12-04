using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using RepFinance.Api.Tests.Infrastructure;
using RepFinance.Application.BillingPeriods;
using RepFinance.Application.Residents;
using RepFinance.Application.Rooms;
using RepFinance.Application.Settlements;

namespace RepFinance.Api.Tests.Endpoints;

/// <summary>
/// November was published in December. In January the statement arrives:
/// confirm the Pix, the paid bills, ignore the transfer to the personal account and close November.
/// </summary>
public class SettlementWorkflowTests(ApiFactory factory) : ApiTestBase(factory)
{
    private const string BasePath = "/api/billing-periods/2026-11";

    [Fact]
    public async Task ConfirmingNovemberWithTheStatement_ShouldCloseIt()
    {
        // Arrange: November with rent (paid from the personal account) and water (paid from the house account)
        await PostAsync<object>("/api/import-rules", new { pattern = "Saneamento", category = "Water" });
        await PostAsync<object>("/api/import-rules", new { pattern = "TRANSF CONTA PESSOAL", ignore = true });

        var room = await PostAsync<RoomDto>("/api/rooms", new { name = "Suíte", score = 9m, capacity = 1 });
        var oscar = await PostAsync<ResidentDto>("/api/residents", new { name = "Oscar" });
        await Client.PutAsJsonAsync($"/api/residents/{oscar.Id}", new { name = "Oscar", statementName = "Ciclano Beltrano" }, Json);

        await PostAsync<object>("/api/billing-periods", new { referenceMonth = "2026-11", includeRecurringExpenses = false });
        await PostAsync<object>($"{BasePath}/occupancies", new { residentId = oscar.Id, roomId = room.Id });
        await PostAsync<object>($"{BasePath}/expenses", new { category = "Rent", description = "Aluguel", amount = 1000m });
        await PostAsync<object>($"{BasePath}/expenses", new { category = "Water", description = "Água", amount = 519.02m });
        var published = await PostAsync<BillingPeriodDto>($"{BasePath}/publish");
        var due = published.Statements.Single().AmountDue; // 1000 + 519,02 + 10 (kitty)

        // Act 1: read the statement (nothing is saved)
        var suggested = await UploadAsync(Statement(due));

        // Assert 1
        var resident = suggested.Residents.Single();
        resident.Suggestion!.MatchedBy.Should().Be("Name");
        resident.Suggestion.Amount.Should().Be(due);

        var water = suggested.Bills.Single(b => b.Description == "Água");
        water.Suggestion!.Description.Should().Contain("SANEAMENTO");
        suggested.Bills.Single(b => b.Description == "Aluguel").Suggestion.Should().BeNull();

        suggested.IgnoredLineCount.Should().Be(1); // the transfer to the personal account changes nothing
        suggested.UnmatchedLines.Should().ContainSingle().Which.Description.Should().Contain("LOJA"); // forgot to post it
        suggested.IsSettled.Should().BeFalse();

        var closeTooEarly = await Client.PostAsync($"{BasePath}/close", null);
        closeTooEarly.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);

        // Act 2: confirm the suggestions + the rent paid from the personal account
        var rent = suggested.Bills.Single(b => b.Description == "Aluguel");
        var applied = await PostAsync<SettlementDto>($"{BasePath}/settlement/apply", new
        {
            payments = new[]
            {
                new { residentId = resident.ResidentId, amount = resident.Suggestion.Amount, paidOn = resident.Suggestion.Date, externalReference = resident.Suggestion.Reference }
            },
            paidBills = new object[]
            {
                new { expenseId = water.ExpenseId, paidOn = water.Suggestion.Date, paymentReference = water.Suggestion.Reference },
                new { expenseId = rent.ExpenseId, paidOn = "2026-12-05", paidFromPersonalAccount = true }
            }
        });

        applied.IsSettled.Should().BeTrue();
        applied.Residents.Single().Balance.Should().Be(0m);

        var closed = await PostAsync<SettlementDto>($"{BasePath}/close");
        closed.Status.Should().Be("Closed");

        // Assert 2: uploading the same statement again suggests nothing (the lines were used)
        var again = await UploadAsync(Statement(due));
        again.Residents.Single().Suggestion.Should().BeNull();
        again.UnmatchedLines.Should().ContainSingle();

        // A closed month can be reopened to fix a mistake: back to Published, payments kept
        var reopened = await PostAsync<BillingPeriodDto>($"{BasePath}/reopen");
        reopened.Status.Should().Be("Published");
    }

    [Fact]
    public async Task Settlement_OfAnOpenMonth_ShouldReturn422()
    {
        await PostAsync<object>("/api/billing-periods", new { referenceMonth = "2026-11" });

        var response = await Client.GetAsync($"{BasePath}/settlement");

        response.StatusCode.Should().Be(HttpStatusCode.UnprocessableEntity);
    }

    /// <summary>Fictional OFX: the resident's Pix, the water bill, a transfer to the personal account and a forgotten purchase.</summary>
    private static string Statement(decimal pix) => $"""
        OFXHEADER:100
        DATA:OFXSGML
        CHARSET:1252

        <OFX><BANKMSGSRSV1><STMTTRNRS><STMTRS><BANKTRANLIST>
        <STMTTRN>
        <TRNTYPE>CREDIT
        <DTPOSTED>20261203
        <TRNAMT>{pix.ToString("0.00", CultureInfo.InvariantCulture)}
        <FITID>PIX-1203
        <MEMO>PIX RECEBIDO CICLANO BELTRANO
        </STMTTRN>
        <STMTTRN>
        <TRNTYPE>DEBIT
        <DTPOSTED>20261204
        <TRNAMT>-519.02
        <FITID>AGUA-1204
        <MEMO>PAGAMENTO DE BOLETO COMPANHIA SANEAMENTO DE CIDADE
        </STMTTRN>
        <STMTTRN>
        <TRNTYPE>DEBIT
        <DTPOSTED>20261204
        <TRNAMT>-1000.00
        <FITID>TRANSF-1204
        <MEMO>PIX ENVIADO TRANSF CONTA PESSOAL
        </STMTTRN>
        <STMTTRN>
        <TRNTYPE>DEBIT
        <DTPOSTED>20261206
        <TRNAMT>-42.90
        <FITID>LOJA-1206
        <MEMO>PAGAMENTO DE PIX QR CODE LOJA EXEMPLO
        </STMTTRN>
        </BANKTRANLIST></STMTRS></STMTTRNRS></BANKMSGSRSV1></OFX>
        """;

    private async Task<SettlementDto> UploadAsync(string ofx)
    {
        var file = new ByteArrayContent(Encoding.Latin1.GetBytes(ofx));
        file.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");

        var response = await Client.PostAsync($"{BasePath}/settlement", new MultipartFormDataContent { { file, "file", "extrato.ofx" } });
        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"{(int)response.StatusCode}: {await response.Content.ReadAsStringAsync()}");

        return (await response.Content.ReadFromJsonAsync<SettlementDto>(Json))!;
    }
}
