using RepFinance.Application.Imports;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Api.Tests.Application;

/// <summary>Fictional grids with the same shape as the house spreadsheet (never real names or values).</summary>
public class SpreadsheetHistoryParserTests
{
    private static readonly ReferenceMonth December2026 = new(2026, 12);

    [Fact]
    public void Tab4_ColumnsBecomeTheMonthBefore_AndYearsComeFromTheLatestColumn()
    {
        // Arrange: columns Novembro(2025) … Setembro(2026); the latest with data is Setembro
        var history = SpreadsheetHistoryParser.Parse([FakeSheets.Payments()], December2026);

        // Assert: paid in Setembro/2026 = expenses of Agosto/2026
        history.PaymentsRange!.Value.Last.Should().Be(new ReferenceMonth(2026, 8));
        history.PaymentsRange!.Value.First.Should().Be(new ReferenceMonth(2025, 10));

        var august = history.Months.Single(m => m.Month == new ReferenceMonth(2026, 8));
        august.Residents.Should().BeEquivalentTo([new ParsedAmount("Ana", 510.10m), new ParsedAmount("Beto", 480.20m), new ParsedAmount("Caio", 470.30m)]);

        // "-" and empty cells mean the person did not live there that month
        history.Months.Single(m => m.Month == new ReferenceMonth(2025, 10)).Residents.Select(r => r.Name).Should().BeEquivalentTo(["Ana", "Beto"]);
    }

    [Fact]
    public void Tab1_BlocksAreDatedByThePaidAmounts_EvenWithAWrongLabel()
    {
        // Arrange: the block labelled "GASTOS abril" holds the rent paid for August (typo in the label)
        var history = SpreadsheetHistoryParser.Parse([FakeSheets.Payments(), FakeSheets.CashFlow()], December2026);

        // Assert
        var august = history.Months.Single(m => m.Month == new ReferenceMonth(2026, 8));
        august.Expenses.Should().BeEquivalentTo([new ParsedLine("Rep", "Luz", 300m), new ParsedLine("Beto", "Compras", 25.50m)]);
        history.Warnings.Should().Contain(w => w.Contains("GASTOS abril"));

        // The latest block has no payments yet: it follows the block before it
        var september = history.Months.Single(m => m.Month == new ReferenceMonth(2026, 9));
        september.Residents.Should().BeEmpty();
        september.Expenses.Should().ContainSingle(e => e.What == "Agua" && e.Amount == 200m);
    }

    [Theory]
    [InlineData("R$ 1.203,72", 1203.72)]
    [InlineData("-R$ 50,00", -50)]
    [InlineData("R$459,18", 459.18)]
    public void Amount_ShouldReadBrazilianCurrencyText(string text, decimal expected) =>
        SpreadsheetHistoryParser.Parse(
                [new SpreadsheetSheet("4. Pagamentos", [
                    Row("Moradores", "Agosto"),
                    Row("Ana", text)])],
                December2026)
            .Months.Single().Residents.Single().Amount.Should().Be(expected);

    private static IReadOnlyList<SpreadsheetCell> Row(params string[] cells) => cells.Select(c => new SpreadsheetCell(c, null)).ToList();
}

/// <summary>Builds the two tabs used by the parser and API tests.</summary>
internal static class FakeSheets
{
    public static SpreadsheetSheet Payments() => new("4. Controle de Pagamentos Moradores",
    [
        Text("", "Aluguel"),
        Text("Moradores", "Novembro", "Dezembro", "Janeiro", "Fevereiro", "Março", "Abril", "Maio", "Junho", "Julho", "Agosto", "Setembro", "Outubro", "Moradores"),
        Mixed("Ana", 400m, 401m, 402m, 403m, 404m, 405m, 406m, 407m, 408m, 409m, 510.10m),
        Mixed("Beto", 300m, 301m, 302m, 303m, 304m, 305m, 306m, 307m, 308m, 309m, 480.20m),
        Mixed("Caio", "-", "", 202m, 203m, 204m, 205m, 206m, 207m, 208m, 209m, 470.30m),
    ]);

    public static SpreadsheetSheet CashFlow() => new("1. Fluxo de Caixa",
    [
        Text("VAI DA NADA"),
        Text("", "Data", "Quem", "O que", "Valor", "Reembolso", "Caixa"),
        Mixed("", "01/07/2026", "Rep", "Saldo", 100m),
        Text("", "GASTOS Julho"),
        Mixed("", "", "Rep", "Luz", -280m),
        Mixed("", "", "Ana", "Aluguel", 409m),
        Mixed("", "", "Beto", "Aluguel", 309m),
        Mixed("", "", "Caio", "Aluguel", 209m),
        Text("", "GASTOS abril"),
        Mixed("", "", "Rep", "Luz", -300m),
        Mixed("", "", "Beto", "Compras", -25.50m),
        Mixed("", "", "Ana", "Aluguel", 510.10m),
        Mixed("", "", "Beto", "Aluguel", 480.20m),
        Mixed("", "", "Caio", "Aluguel", 470.30m),
        Text("", "GASTOS Setembro"),
        Mixed("", "", "Rep", "Agua", -200m),
    ]);

    private static IReadOnlyList<SpreadsheetCell> Text(params string[] cells) => cells.Select(c => new SpreadsheetCell(c, null)).ToList();

    private static IReadOnlyList<SpreadsheetCell> Mixed(params object[] cells) =>
        cells.Select(c => c is decimal d ? new SpreadsheetCell(d.ToString(System.Globalization.CultureInfo.InvariantCulture), d) : new SpreadsheetCell((string)c, null)).ToList();
}
