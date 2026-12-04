using RepFinance.Application.Imports;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Api.Tests.Application;

/// <summary>Fictional grids with the same shape as the house spreadsheet (never real names or values).</summary>
public class SpreadsheetHistoryParserTests
{
    private static readonly ReferenceMonth December2026 = new(2026, 12);

    [Fact]
    public void Tab4_ColumnIsTheMonthItself_AndYearsComeFromTheLatestColumnWithData()
    {
        // Arrange: columns Novembro(2025) … Outubro(2026); like the real sheet, the latest column with data is Agosto
        var history = SpreadsheetHistoryParser.Parse([FakeSheets.Payments()], December2026);

        // Assert
        history.PaymentsRange!.Value.First.Should().Be(new ReferenceMonth(2025, 11));
        history.PaymentsRange!.Value.Last.Should().Be(new ReferenceMonth(2026, 8));

        var august = history.Months.Single(m => m.Month == new ReferenceMonth(2026, 8));
        august.Residents.Should().BeEquivalentTo([new ParsedAmount("Ana", 510.10m), new ParsedAmount("Beto", 480.20m), new ParsedAmount("Caio", 470.30m)]);

        // "-" and empty cells mean the person did not live there that month
        history.Months.Single(m => m.Month == new ReferenceMonth(2025, 11)).Residents.Select(r => r.Name).Should().BeEquivalentTo(["Ana", "Beto"]);
    }

    [Fact]
    public void Tab1_BlocksAreDatedByThePaidAmounts_EvenWithAWrongLabel()
    {
        // Arrange: the block labelled "GASTOS abril" holds the rent of August (typo in the label)
        var history = SpreadsheetHistoryParser.Parse([FakeSheets.Payments(), FakeSheets.CashFlow()], December2026);

        // Assert
        var august = history.Months.Single(m => m.Month == new ReferenceMonth(2026, 8));
        august.Expenses.Should().BeEquivalentTo([new ParsedLine("Rep", "Luz", 300m), new ParsedLine("Beto", "Compras", 25.50m)]);
        history.Warnings.Should().Contain(w => w.Contains("GASTOS abril"));
        august.Fines.Should().ContainSingle().Which.Should().Be(new ParsedLine("Ana", "Multa", 5m));

        // The latest block has no payments yet: it follows the block before it and stays open
        var september = history.Months.Single(m => m.Month == new ReferenceMonth(2026, 9));
        september.Residents.Should().BeEmpty();
        september.Expenses.Should().ContainSingle(e => e.What == "Agua" && e.Amount == 200m);
    }

    [Fact]
    public void Tab3_GivesRoomsScoresWhoLivesWhereAndTheRules()
    {
        var setup = SpreadsheetHistoryParser.Parse([FakeSheets.Calculation()], December2026).Setup!;

        setup.Rooms.Should().BeEquivalentTo([new ParsedRoom("Suíte", 9.5m, 2), new ParsedRoom("Quartinho", 6.75m, 1)]);
        setup.Occupants.Should().BeEquivalentTo([new ParsedOccupant("Ana", "Suíte"), new ParsedOccupant("Beto", "Suíte"), new ParsedOccupant("Caio", "Quartinho")]);
        setup.SharedAreaPercent.Should().Be(50m);
        setup.Kitty.Should().Be(10m);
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
        Mixed("Ana", 400m, 401m, 402m, 403m, 404m, 405m, 406m, 407m, 408m, 510.10m, "", "", "Ana"),
        Mixed("Beto", 300m, 301m, 302m, 303m, 304m, 305m, 306m, 307m, 308m, 480.20m, "", "", "Beto"),
        Mixed("Caio", "-", "", 202m, 203m, 204m, 205m, 206m, 207m, 208m, 470.30m, "", "", "Caio"),
    ]);

    public static SpreadsheetSheet CashFlow() => new("1. Fluxo de Caixa",
    [
        Text("VAI DA NADA"),
        Text("", "Data", "Quem", "O que", "Valor", "Reembolso", "Caixa"),
        Mixed("", "01/07/2026", "Rep", "Saldo", 100m),
        Text("", "GASTOS Julho"),
        Mixed("", "", "Rep", "Luz", -280m),
        Mixed("", "", "Ana", "Aluguel", 408m),
        Mixed("", "", "Beto", "Aluguel", 308m),
        Mixed("", "", "Caio", "Aluguel", 208m),
        Text("", "GASTOS abril"),
        Mixed("", "", "Rep", "Luz", -300m),
        Mixed("", "", "Beto", "Compras", -25.50m),
        Mixed("", "", "Ana", "Aluguel", 510.10m),
        Mixed("", "", "Beto", "Aluguel", 480.20m),
        Mixed("", "", "Caio", "Aluguel", 470.30m),
        Mixed("", "", "Ana", "Multa", 5m),
        Text("", "GASTOS Setembro"),
        Mixed("", "", "Rep", "Agua", -200m),
        Mixed("", "", "Ana", "Compras", -15m),
    ]);

    /// <summary>Tab 3: the room table (left) and who lives in each room (right), as in the real sheet.</summary>
    public static SpreadsheetSheet Calculation() => new("3. Cálculo do Aluguel",
    [
        Text("", "Notas dos Quartos"),
        Text("", "", "", "", "", "", "", "Quarto", "Morador", "Aluguel", "Caixinha"),
        Mixed("", "Quarto", "Nota Média", "Moradores", "N°", "", "", "Suíte", "Ana", 500m, 10m),
        Mixed("", "Suíte", 9.5m, "Ana e Beto", 2m, "", "", "", "Beto", 480m, 10m),
        Mixed("", "Quartinho", "6,75", "Caio", 1m, "", "", "Quartinho", "Caio", 300m, 10m),
        Mixed("", "", 16.25m, "", 3m),
        Text("", "Valor das áreas compartilhadas", "50,00%"),
    ]);

    private static IReadOnlyList<SpreadsheetCell> Text(params string[] cells) => cells.Select(c => new SpreadsheetCell(c, null)).ToList();

    private static IReadOnlyList<SpreadsheetCell> Mixed(params object[] cells) =>
        cells.Select(c => c is decimal d ? new SpreadsheetCell(d.ToString(System.Globalization.CultureInfo.InvariantCulture), d) : new SpreadsheetCell((string)c, null)).ToList();
}
