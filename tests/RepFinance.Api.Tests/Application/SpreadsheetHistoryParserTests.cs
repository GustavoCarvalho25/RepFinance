using RepFinance.Application.Imports;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Api.Tests.Application;

/// <summary>Fictional grids with the same shape as the house spreadsheet (never real names or values).</summary>
public class SpreadsheetHistoryParserTests
{
    private static readonly ReferenceMonth December2026 = new(2026, 12);

    [Fact]
    public void Tab2_IsTheHistory_OneMonthPerRow_WithTotalsAndWhatWasCollected()
    {
        var history = SpreadsheetHistoryParser.Parse([FakeSheets.Bills()], December2026);

        history.Months.Select(m => m.Month).Should().Equal(Enumerable.Range(0, 11).Select(i => new ReferenceMonth(2025, 11).AddMonths(i)));

        var november = history.Months[0];
        november.Label.Should().Be("Novembro/Casa Nova"); // the year 2025 was written on the row before ("Casa antiga")
        november.Collected.Should().Be(FakeSheets.Collected(0));
        november.Expenses.Should().Contain(new ParsedLine("REP", "Luz", 200m));

        history.Months[^1].Collected.Should().BeNull(); // September: still being closed
        history.Warnings.Should().Contain(w => w.Contains("Casa antiga"));
    }

    [Fact]
    public void Tab4_ColumnIsTheMonthItself_AndYearsComeFromTheLatestColumnWithData()
    {
        var history = SpreadsheetHistoryParser.Parse([FakeSheets.Payments()], December2026);

        history.PaymentsRange!.Value.First.Should().Be(new ReferenceMonth(2025, 11));
        history.PaymentsRange!.Value.Last.Should().Be(new ReferenceMonth(2026, 8));

        var august = history.Months.Single(m => m.Month == new ReferenceMonth(2026, 8));
        august.Residents.Should().BeEquivalentTo([new ParsedAmount("Ana", 510.10m), new ParsedAmount("Beto", 480.20m), new ParsedAmount("Caio", 470.30m)]);

        // "-" and empty cells mean the person did not live there that month
        history.Months.Single(m => m.Month == new ReferenceMonth(2025, 11)).Residents.Select(r => r.Name).Should().BeEquivalentTo(["Ana", "Beto"]);
    }

    [Fact]
    public void Tab1_OnlyTheLastBlockIsUsed_TheItemizedExpensesOfTheMonthBeingClosed()
    {
        var block = SpreadsheetHistoryParser.Parse([FakeSheets.CashFlow()], December2026).CurrentBlock!;

        block.Label.Should().Be("GASTOS Setembro");
        block.Lines.Should().BeEquivalentTo([new ParsedLine("Rep", "Luz", 200m), new ParsedLine("Rep", "Aluguel", 1000m), new ParsedLine("Ana", "Compras", 25m)]);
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
    [InlineData("$88,90", 88.90)]
    public void Amount_ShouldReadBrazilianCurrencyText(string text, decimal expected) =>
        SpreadsheetHistoryParser.Parse(
                [new SpreadsheetSheet("4. Pagamentos", [
                    Row("Moradores", "Agosto"),
                    Row("Ana", text)])],
                December2026)
            .Months.Single().Residents.Single().Amount.Should().Be(expected);

    private static IReadOnlyList<SpreadsheetCell> Row(params string[] cells) => cells.Select(c => new SpreadsheetCell(c, null)).ToList();
}

/// <summary>The four tabs, fictional, with the shape of the real sheet. November/2025 to September/2026 (open).</summary>
internal static class FakeSheets
{
    private static readonly string[] MonthLabels =
        ["Novembro/Casa Nova", "dezembro", "Janeiro", "fevereiro", "Março", "Abril", "maio", "Junho", "julho", "Agosto", "Setembro"];

    /// <summary>Each one's share in month index 0 (Nov/2025) … 9 (Aug/2026), as in tab 4. Null = did not live there.</summary>
    public static decimal?[] Shares(int month) => month == 9
        ? [510.10m, 480.20m, 470.30m]
        : [400m + month, 300m + month, month >= 2 ? 200m + month : null];

    public static decimal Spent(int month) => Shares(month).Sum(s => s ?? 0m);

    /// <summary>"Arrecadado": the shares plus R$ 10 of kitty per resident.</summary>
    public static decimal Collected(int month) => Spent(month) + (10m * Shares(month).Count(s => s is not null));

    public static SpreadsheetSheet Bills()
    {
        var rows = new List<IReadOnlyList<SpreadsheetCell>>
        {
            Text("", "TABELA DE GASTOS"),
            Text("", "", "Compras", "Luz", "Fatima", "Aluguel", "Gasto Total", "Arrecadado", "Lucro"),
            Mixed("2025", "Casa antiga", 10m, "", "", 90m, 100m, 100m, 0m),
        };

        for (var month = 0; month < 10; month++)
        {
            var spent = Spent(month);
            rows.Add(Mixed(month == 2 ? "2026" : "", MonthLabels[month], 100m, 200m, 50m, spent - 350m, spent, Collected(month), Collected(month) - spent));
        }

        rows.Add(Mixed("", "Setembro", 25m, 200m, "", 1000m, 1225m, "", -1225m));
        return new SpreadsheetSheet("2. Contas do Mês", rows);
    }

    public static SpreadsheetSheet Payments()
    {
        var header = new List<string> { "Moradores", "Novembro", "Dezembro", "Janeiro", "Fevereiro", "Março", "Abril", "Maio", "Junho", "Julho", "Agosto", "Setembro", "Moradores" };
        string[] names = ["Ana", "Beto", "Caio"];
        var rows = new List<IReadOnlyList<SpreadsheetCell>> { Text("", "Aluguel"), Text(header.ToArray()) };
        for (var person = 0; person < names.Length; person++)
        {
            var cells = new List<object> { names[person] };
            for (var month = 0; month < 10; month++)
                cells.Add(Shares(month)[person] is { } share ? (object)share : (month == 0 ? "-" : ""));
            cells.Add(""); // September: not filled yet
            cells.Add(names[person]);
            rows.Add(Mixed(cells.ToArray()));
        }
        return new SpreadsheetSheet("4. Controle de Pagamentos Moradores", rows);
    }

    /// <summary>Tab 1: old blocks (with wrong labels, ignored) and the last block, the month being closed.</summary>
    public static SpreadsheetSheet CashFlow() => new("1. Fluxo de Caixa",
    [
        Text("VAI DA NADA"),
        Text("", "Data", "Quem", "O que", "Valor", "Reembolso", "Caixa"),
        Text("", "GASTOS abril"),
        Mixed("", "", "Rep", "Luz", -300m),
        Mixed("", "", "Ana", "Aluguel", 510.10m),
        Text("", "GASTOS Setembro"),
        Mixed("", "", "Rep", "Luz", -200m),
        Mixed("", "", "Rep", "Aluguel", -1000m),
        Mixed("", "", "Ana", "Compras", -25m),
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
