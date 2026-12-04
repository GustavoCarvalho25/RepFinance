using System.Text;
using RepFinance.Infrastructure.BankStatements;

namespace RepFinance.Integration.Tests.BankStatements;

public class OfxStatementTests
{
    /// <summary>Old SGML flavour (no closing tags on fields), the way Brazilian banks export it.</summary>
    public const string SampleOfx = """
        OFXHEADER:100
        DATA:OFXSGML
        VERSION:102
        SECURITY:NONE
        ENCODING:USASCII
        CHARSET:1252
        COMPRESSION:NONE
        OLDFILEUID:NONE
        NEWFILEUID:NONE

        <OFX>
        <BANKMSGSRSV1><STMTTRNRS><STMTRS>
        <CURDEF>BRL
        <BANKTRANLIST>
        <DTSTART>20261101
        <DTEND>20261130
        <STMTTRN>
        <TRNTYPE>DEBIT
        <DTPOSTED>20261117100000[-03:EST]
        <TRNAMT>-651.68
        <FITID>20261117001
        <MEMO>PAGAMENTO DE PIX QR CODE CPFL PAULISTA
        </STMTTRN>
        <STMTTRN>
        <TRNTYPE>DEBIT
        <DTPOSTED>20261117
        <TRNAMT>-519.02
        <FITID>20261117002
        <MEMO>PAGAMENTO DE BOLETO COMPANHIA SANEAMENTO
        </STMTTRN>
        <STMTTRN>
        <TRNTYPE>CREDIT
        <DTPOSTED>20261110
        <TRNAMT>545.09
        <FITID>20261110003
        <NAME>PIX RECEBIDO CICLANO
        </STMTTRN>
        </BANKTRANLIST>
        </STMTRS></STMTTRNRS></BANKMSGSRSV1>
        </OFX>
        """;

    [Fact]
    public void Parse_ShouldReadEveryTransaction()
    {
        var transactions = OfxStatementParser.Parse(SampleOfx);

        transactions.Should().HaveCount(3);
        transactions[0].Date.Should().Be(new DateOnly(2026, 11, 17));
        transactions[0].Amount.Should().Be(-651.68m);
        transactions[0].Description.Should().Be("PAGAMENTO DE PIX QR CODE CPFL PAULISTA");
        transactions[0].BankId.Should().Be("20261117001");
        transactions[2].Description.Should().Be("PIX RECEBIDO CICLANO"); // falls back to NAME when there is no MEMO
        transactions[2].IsDebit.Should().BeFalse();
    }

    [Fact]
    public void Read_ShouldDecodeWindows1252Accents()
    {
        var ofx = SampleOfx.Replace("COMPANHIA SANEAMENTO", "ÁGUA E ESGOTO");
        using var stream = new MemoryStream(Encoding.Latin1.GetBytes(ofx));

        var transactions = new OfxStatementReader().Read(stream);

        transactions[1].Description.Should().Contain("ÁGUA E ESGOTO");
    }
}
