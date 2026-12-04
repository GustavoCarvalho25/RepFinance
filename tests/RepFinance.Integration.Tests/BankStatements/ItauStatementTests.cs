using RepFinance.Application.BankStatements;
using RepFinance.Infrastructure.BankStatements;

namespace RepFinance.Integration.Tests.BankStatements;

public class ItauStatementTests
{
    [Fact]
    public void Parse_ShouldRebuildRowsFromWordPositions()
    {
        // Act
        var transactions = ItauStatementLayoutParser.Parse(FakeItauStatement.Words());

        // Assert
        AssertFakeStatement(transactions);
    }

    [Fact]
    public void Read_RealPdfFile_ShouldGiveTheSameResult()
    {
        // Arrange: an actual PDF, so PdfPig's coordinates (origin at the bottom) are exercised too
        using var pdf = new MemoryStream(FakeItauStatement.BuildPdf());

        // Act
        var transactions = new ItauPdfStatementReader().Read(pdf);

        // Assert
        AssertFakeStatement(transactions);
    }

    [Fact]
    public void Read_ShouldOnlyAcceptPdfFiles()
    {
        var reader = new ItauPdfStatementReader();

        reader.CanRead("extrato.PDF").Should().BeTrue();
        reader.CanRead("extrato.ofx").Should().BeFalse();
    }

    private static void AssertFakeStatement(IReadOnlyList<BankTransaction> transactions)
    {
        transactions.Should().HaveCount(7);

        transactions[0].Should().Be(new BankTransaction(new DateOnly(2026, 12, 1), "PIX ENVIADO", "FULANO DE TAL SOBRENOME", -600.00m));
        transactions[1].Type.Should().Be("PAGAMENTO DE PIX QR CODE");     // wrapped type
        transactions[1].Amount.Should().Be(-377.67m);                     // value printed 1pt above the date
        transactions[2].Description.Should().Be("COMPANHIA SANEAMENTO DE CIDADE");
        transactions[3].IsDebit.Should().BeFalse();                       // PIX RECEBIDO = money in
        transactions[4].IsYield.Should().BeTrue();
        transactions[6].Should().Be(new BankTransaction(new DateOnly(2026, 11, 2), "PAGAMENTO DE BOLETO", "IMOBILIARIA EXEMPLO", -3203.72m));

        transactions.Should().NotContain(t => t.Type.Contains("NAO E LANCAMENTO")); // after "Posicao consolidada"
    }
}
