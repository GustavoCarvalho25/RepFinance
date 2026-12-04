using System.Globalization;
using RepFinance.Domain.Entities;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Application.Imports;

/// <summary>
/// Understands the two tabs of the house spreadsheet that hold history:
///
///   • "4. Controle de Pagamentos Moradores": one row per person, one column per month, each one's share of the
///     month's expenses (before kitty and discounts). Column "Agosto" holds the same amounts as the rent lines of
///     the block "GASTOS agosto" in tab 1, so a column is the month itself.
///   • "1. Fluxo de Caixa": blocks that start with "GASTOS &lt;mês&gt;" listing what was spent that month
///     (negative values; "Rep" = paid from the house account, a name = paid by that person).
///   • "3. Cálculo do Aluguel": the month being closed now: rooms with their scores and capacity, who lives in each
///     room, the shared-area percentage and the kitty.
///
/// Neither tab has years, so they are worked out from the most recent column/block, which can not be in the
/// future. Pure: no database, no files, so it is tested with small fictional grids.
/// </summary>
public static class SpreadsheetHistoryParser
{
    public const string HouseName = "REP";

    private static readonly string[] MonthNames =
        ["JANEIRO", "FEVEREIRO", "MARCO", "ABRIL", "MAIO", "JUNHO", "JULHO", "AGOSTO", "SETEMBRO", "OUTUBRO", "NOVEMBRO", "DEZEMBRO"];

    private static readonly CultureInfo Brazil = CultureInfo.GetCultureInfo("pt-BR");

    public static ParsedHistory Parse(IReadOnlyList<SpreadsheetSheet> sheets, ReferenceMonth currentMonth)
    {
        var warnings = new List<string>();
        var months = new SortedDictionary<ReferenceMonth, ParsedMonth>();

        ParsedMonth MonthOf(ReferenceMonth month) =>
            months.TryGetValue(month, out var found) ? found : months[month] = new ParsedMonth(month, new List<ParsedAmount>(), new List<ParsedLine>());

        var payments = sheets.FirstOrDefault(s => s.Name.TrimStart().StartsWith('4'));
        var cashFlow = sheets.FirstOrDefault(s => s.Name.TrimStart().StartsWith('1'));
        var calculation = sheets.FirstOrDefault(s => s.Name.TrimStart().StartsWith('3'));

        (ReferenceMonth First, ReferenceMonth Last)? paymentRange = null;
        if (payments is null)
            warnings.Add("Aba \"4. Controle de Pagamentos Moradores\" não encontrada: quem pagou quanto não será importado.");
        else
            paymentRange = ParsePayments(payments, currentMonth, MonthOf, warnings);

        (ReferenceMonth First, ReferenceMonth Last)? expenseRange = null;
        if (cashFlow is null)
            warnings.Add("Aba \"1. Fluxo de Caixa\" não encontrada: as despesas não serão importadas.");
        else
            expenseRange = ParseCashFlow(cashFlow, currentMonth, months, MonthOf, warnings);

        var setup = calculation is null ? null : ParseCalculation(calculation, warnings);
        if (calculation is null)
            warnings.Add("Aba \"3. Cálculo do Aluguel\" não encontrada: quartos e moradores atuais não serão importados.");

        return new ParsedHistory(months.Values.ToList(), paymentRange, expenseRange, warnings) { Setup = setup };
    }

    // ---------- tab 3 ----------

    private static ParsedSetup? ParseCalculation(SpreadsheetSheet sheet, List<string> warnings)
    {
        var rooms = new List<ParsedRoom>();
        var occupants = new List<ParsedOccupant>();
        decimal? sharedArea = null, kitty = null;

        for (var r = 0; r < sheet.Rows.Count; r++)
        {
            for (var c = 0; c < sheet.Rows[r].Count; c++)
            {
                var text = Normalize(sheet.Cell(r, c).Text);
                var next = Normalize(sheet.Cell(r, c + 1).Text);

                // "Quarto | Nota Média | Moradores | N°"
                if (text == "QUARTO" && next == "NOTA MEDIA" && rooms.Count == 0)
                {
                    for (var row = r + 1; row < sheet.Rows.Count && !string.IsNullOrWhiteSpace(sheet.Cell(row, c).Text); row++)
                    {
                        if (Amount(sheet.Cell(row, c + 1)) is not { } score)
                            break;
                        var capacity = (int)(Amount(sheet.Cell(row, c + 3)) ?? 1m);
                        rooms.Add(new ParsedRoom(sheet.Cell(row, c).Text.Trim(), Math.Clamp(score, 0m, 10m), Math.Max(capacity, 1)));
                    }
                }

                // "Quarto | Morador | Aluguel | Caixinha ..." (the room is written once, on its first resident)
                if (text == "QUARTO" && next == "MORADOR" && occupants.Count == 0)
                {
                    var kittyColumn = Enumerable.Range(c, 8).FirstOrDefault(k => Normalize(sheet.Cell(r, k).Text) == "CAIXINHA", -1);
                    var room = string.Empty;
                    for (var row = r + 1; row < sheet.Rows.Count && !string.IsNullOrWhiteSpace(sheet.Cell(row, c + 1).Text); row++)
                    {
                        if (!string.IsNullOrWhiteSpace(sheet.Cell(row, c).Text))
                            room = sheet.Cell(row, c).Text.Trim();
                        occupants.Add(new ParsedOccupant(sheet.Cell(row, c + 1).Text.Trim(), room));
                        if (kittyColumn >= 0 && kitty is null)
                            kitty = Amount(sheet.Cell(row, kittyColumn));
                    }
                }

                if (text.StartsWith("VALOR DAS AREAS COMPARTILHADAS", StringComparison.Ordinal) && sharedArea is null)
                    sharedArea = Percent(sheet.Cell(r, c + 1));
            }
        }

        if (rooms.Count == 0 || occupants.Count == 0)
        {
            warnings.Add("Aba 3: não encontrei a tabela de notas dos quartos ou a de quem mora em cada quarto.");
            return null;
        }

        return new ParsedSetup(rooms, occupants, sharedArea, kitty);
    }

    /// <summary>"50,00%" or 0.5 → 50.</summary>
    private static decimal? Percent(SpreadsheetCell cell)
    {
        if (cell.Number is { } number)
            return number <= 1m ? number * 100m : number;

        var value = Amount(new SpreadsheetCell(cell.Text.Replace("%", string.Empty, StringComparison.Ordinal), null));
        return value;
    }

    // ---------- tab 4 ----------

    private static (ReferenceMonth, ReferenceMonth)? ParsePayments(
        SpreadsheetSheet sheet, ReferenceMonth currentMonth, Func<ReferenceMonth, ParsedMonth> monthOf, List<string> warnings)
    {
        var headerRow = Enumerable.Range(0, sheet.Rows.Count)
            .FirstOrDefault(r => Normalize(sheet.Cell(r, 0).Text) == "MORADORES" && MonthIndex(sheet.Cell(r, 1).Text) is not null, -1);

        if (headerRow < 0)
        {
            warnings.Add("Aba 4: não encontrei a linha \"Moradores | Julho | Agosto ...\".");
            return null;
        }

        var columns = new List<(int Column, int Month)>();
        for (var c = 1; MonthIndex(sheet.Cell(headerRow, c).Text) is { } month; c++)
            columns.Add((c, month));

        var rows = Enumerable.Range(headerRow + 1, Math.Max(0, sheet.Rows.Count - headerRow - 1))
            .Where(r => !string.IsNullOrWhiteSpace(sheet.Cell(r, 0).Text))
            .ToList();

        var lastWithData = columns.FindLastIndex(col => rows.Any(r => Amount(sheet.Cell(r, col.Column)) is not null));
        if (lastWithData < 0)
        {
            warnings.Add("Aba 4: nenhum valor encontrado.");
            return null;
        }

        // Columns are consecutive months: date the last one with data, then walk back one month per column.
        var lastMonth = LatestNotAfter(columns[lastWithData].Month, currentMonth);
        var firstMonth = lastMonth.AddMonths(-lastWithData);

        for (var i = 0; i <= lastWithData; i++)
        {
            var month = firstMonth.AddMonths(i);
            if (month.Month != columns[i].Month)
                warnings.Add($"Aba 4: a coluna {i + 2} deveria ser {MonthNames[month.Month - 1].ToLowerInvariant()}; conferi pela ordem das colunas.");

            foreach (var row in rows)
            {
                if (Amount(sheet.Cell(row, columns[i].Column)) is { } amount)
                    monthOf(month).Residents.Add(new ParsedAmount(sheet.Cell(row, 0).Text.Trim(), amount));
            }
        }

        return (firstMonth, lastMonth);
    }

    // ---------- tab 1 ----------

    private static (ReferenceMonth, ReferenceMonth)? ParseCashFlow(
        SpreadsheetSheet sheet,
        ReferenceMonth currentMonth,
        IReadOnlyDictionary<ReferenceMonth, ParsedMonth> paidByMonth,
        Func<ReferenceMonth, ParsedMonth> monthOf,
        List<string> warnings)
    {
        // Header "Data | Quem | O que | Valor" tells where each column is
        int header = -1, dateCol = -1, whoCol = -1, whatCol = -1, valueCol = -1;
        for (var r = 0; r < sheet.Rows.Count && header < 0; r++)
        {
            for (var c = 0; c < sheet.Rows[r].Count; c++)
            {
                var text = Normalize(sheet.Cell(r, c).Text);
                if (text == "QUEM" && Normalize(sheet.Cell(r, c + 1).Text) == "O QUE" && Normalize(sheet.Cell(r, c + 2).Text) == "VALOR")
                {
                    (header, dateCol, whoCol, whatCol, valueCol) = (r, c - 1, c, c + 1, c + 2);
                    break;
                }
            }
        }

        if (header < 0)
        {
            warnings.Add("Aba 1: não encontrei o cabeçalho \"Data | Quem | O que | Valor\".");
            return null;
        }

        var blocks = new List<(int Month, string Label, List<ParsedLine> Lines)>();
        for (var r = header + 1; r < sheet.Rows.Count; r++)
        {
            var marker = Normalize(sheet.Cell(r, dateCol).Text);
            if (marker.StartsWith("GASTOS ", StringComparison.Ordinal) && MonthIndex(marker[7..]) is { } month)
            {
                blocks.Add((month, sheet.Cell(r, dateCol).Text.Trim(), new List<ParsedLine>()));
                continue;
            }

            if (blocks.Count == 0)
                continue; // lines before the first "GASTOS" block (opening balance, examples)

            var who = sheet.Cell(r, whoCol).Text.Trim();
            var what = sheet.Cell(r, whatCol).Text.Trim();
            if (who.Length == 0 || Amount(sheet.Cell(r, valueCol)) is not { } value || value == 0m)
                continue;

            blocks[^1].Lines.Add(new ParsedLine(who, what.Length == 0 ? "Sem descrição" : what, value));
        }

        if (blocks.Count == 0)
        {
            warnings.Add("Aba 1: nenhum bloco \"GASTOS <mês>\" encontrado.");
            return null;
        }

        var dated = DateBlocks(blocks.Select(b => (b.Month, b.Lines)).ToList(), currentMonth, paidByMonth);

        for (var i = 0; i < blocks.Count; i++)
        {
            if (dated[i].Month != blocks[i].Month)
                warnings.Add($"Aba 1: o bloco \"{blocks[i].Label}\" (o {i + 1}º) entrou como {dated[i]}, porque os aluguéis pagos nele batem com esse mês da aba 4.");

            foreach (var line in blocks[i].Lines.Where(l => l.Amount < 0m))
                monthOf(dated[i]).Expenses.Add(line with { Amount = -line.Amount });

            // Positive lines are each one's rent (tab 4 has the same values) and fines ("Multa"), which tab 4 does not have.
            foreach (var line in blocks[i].Lines.Where(l => l.Amount > 0m && Normalize(l.What).Contains("MULTA", StringComparison.Ordinal)))
                monthOf(dated[i]).Fines.Add(line);
        }

        return (dated.Min()!, dated.Max()!);
    }

    /// <summary>
    /// Gives each block its month. Labels have typos (in 2026 "ABRIL" and "Maio" are really February and March), so
    /// the main clue is the money: the rent lines of a block are what each resident paid for that month, which tab 4
    /// also has (sometimes R$ 10 apart, when the kitty went into one tab and not the other).
    ///
    /// Blocks are in chronological order, so months must strictly increase along them. Among all such assignments,
    /// the one with the most matches wins (dynamic programming, like aligning two sequences). Small bonuses keep
    /// blocks without matches right after the previous one and break ties in favour of the label.
    /// </summary>
    private static ReferenceMonth[] DateBlocks(
        List<(int Month, List<ParsedLine> Lines)> blocks,
        ReferenceMonth currentMonth,
        IReadOnlyDictionary<ReferenceMonth, ParsedMonth> paidByMonth)
    {
        var withPayments = paidByMonth.Values.Where(m => m.Residents.Count > 0).ToList();
        if (withPayments.Count == 0)
            return Enumerable.Range(0, blocks.Count).Select(i => FromLabel(blocks, i, currentMonth)).ToArray();

        var first = withPayments.Min(m => m.Month)!;
        var labelFirst = FromLabel(blocks, 0, currentMonth);
        var start = labelFirst.CompareTo(first) < 0 ? labelFirst : first;
        var months = new List<ReferenceMonth>();
        for (var month = start; month.CompareTo(currentMonth) <= 0; month = month.AddMonths(1))
            months.Add(month);

        const double Consecutive = 0.5, LabelMatch = 0.25;
        int blockCount = blocks.Count, monthCount = months.Count;
        var best = new double[blockCount, monthCount];
        var from = new int[blockCount, monthCount];

        for (var i = 0; i < blockCount; i++)
        {
            for (var j = 0; j < monthCount; j++)
            {
                best[i, j] = double.NegativeInfinity;
                if (j < i) continue; // not enough earlier months for the earlier blocks

                var gain = Score(blocks[i].Lines, paidByMonth.GetValueOrDefault(months[j]))
                    + (months[j].Month == blocks[i].Month ? LabelMatch : 0);

                if (i == 0)
                {
                    best[i, j] = gain;
                    from[i, j] = -1;
                    continue;
                }

                for (var k = i - 1; k < j; k++)
                {
                    if (double.IsNegativeInfinity(best[i - 1, k])) continue;
                    var total = best[i - 1, k] + gain + (k == j - 1 ? Consecutive : 0);
                    if (total > best[i, j])
                    {
                        best[i, j] = total;
                        from[i, j] = k;
                    }
                }
            }
        }

        // The last block: best total; on ties, the earliest month (a block without payments sits right after the previous one)
        var last = Enumerable.Range(0, monthCount).Aggregate((x, y) => best[blockCount - 1, y] > best[blockCount - 1, x] ? y : x);
        var dated = new ReferenceMonth[blockCount];
        for (int i = blockCount - 1, j = last; i >= 0; j = from[i, j], i--)
            dated[i] = months[j];

        return dated;
    }

    /// <summary>
    /// How well a block's rent lines fit a month of tab 4: same person (by name) with the same amount counts 1, at most
    /// R$ 10 apart counts 0.6 (neighbouring months are often close, so exact wins); an exactly equal amount under another
    /// name (a different nickname) counts 0.5.
    /// </summary>
    private static double Score(List<ParsedLine> lines, ParsedMonth? month)
    {
        if (month is null || month.Residents.Count == 0)
            return 0;

        var rent = lines.Where(l => l.Amount > 0m && !Normalize(l.What).Contains("MULTA", StringComparison.Ordinal)).ToList();
        var remaining = month.Residents.ToList();
        double score = 0;

        foreach (var line in rent.ToList())
        {
            var same = remaining
                .Where(r => Normalize(r.Name) == Normalize(line.Who) && Math.Abs(r.Amount - line.Amount) <= 10m)
                .OrderBy(r => Math.Abs(r.Amount - line.Amount))
                .FirstOrDefault();
            if (same is null) continue;
            score += same.Amount == line.Amount ? 1 : 0.6;
            remaining.Remove(same);
            rent.Remove(line);
        }

        foreach (var line in rent)
        {
            var equal = remaining.FirstOrDefault(r => r.Amount == line.Amount);
            if (equal is null) continue;
            score += 0.5;
            remaining.Remove(equal);
        }

        return score;
    }

    /// <summary>Dating by labels only (no tab 4 to compare with): walk back from the newest block.</summary>
    private static ReferenceMonth FromLabel(List<(int Month, List<ParsedLine> Lines)> blocks, int index, ReferenceMonth currentMonth)
    {
        var month = LatestNotAfter(blocks[^1].Month, currentMonth);
        for (var j = blocks.Count - 2; j >= index; j--)
            month = new ReferenceMonth(blocks[j].Month < month.Month ? month.Year : month.Year - 1, blocks[j].Month);
        return month;
    }

    // ---------- helpers ----------

    private static ReferenceMonth LatestNotAfter(int month, ReferenceMonth current) =>
        new(month <= current.Month ? current.Year : current.Year - 1, month);

    private static int? MonthIndex(string text)
    {
        var index = Array.IndexOf(MonthNames, Normalize(text));
        return index < 0 ? null : index + 1;
    }

    /// <summary>Numbers come as numbers; text like "R$ 1.203,72", "-R$ 50,00" or "R$459,18" is parsed too. "-" means nothing.</summary>
    internal static decimal? Amount(SpreadsheetCell cell)
    {
        if (cell.Number is { } number)
            return Math.Round(number, 2);

        var text = cell.Text.Replace("R$", string.Empty, StringComparison.Ordinal).Replace(" ", string.Empty).Replace(" ", string.Empty);
        if (text.Length == 0 || text == "-")
            return null;

        return decimal.TryParse(text, NumberStyles.Number | NumberStyles.AllowLeadingSign, Brazil, out var value)
            ? Math.Round(value, 2)
            : null;
    }

    internal static string Normalize(string text) => ImportRule.Normalize(text ?? string.Empty);
}

public sealed record ParsedHistory(
    IReadOnlyList<ParsedMonth> Months,
    (ReferenceMonth First, ReferenceMonth Last)? PaymentsRange,
    (ReferenceMonth First, ReferenceMonth Last)? ExpensesRange,
    IReadOnlyList<string> Warnings)
{
    /// <summary>Rooms and residents of the month being closed now (tab 3). Null when the tab is missing.</summary>
    public ParsedSetup? Setup { get; init; }
}

/// <param name="SharedAreaPercent">E.g. 50 (percent). Null when not found.</param>
public sealed record ParsedSetup(
    IReadOnlyList<ParsedRoom> Rooms,
    IReadOnlyList<ParsedOccupant> Occupants,
    decimal? SharedAreaPercent,
    decimal? Kitty);

public sealed record ParsedRoom(string Name, decimal Score, int Capacity);

public sealed record ParsedOccupant(string Name, string Room);

/// <summary>One month in system terms (named after its expenses).</summary>
/// <param name="Residents">Each one's share of the expenses (tab 4): before kitty, fines and discounts.</param>
public sealed record ParsedMonth(ReferenceMonth Month, List<ParsedAmount> Residents, List<ParsedLine> Expenses)
{
    /// <summary>"Multa" lines of tab 1 (positive): charged on top of the share.</summary>
    public List<ParsedLine> Fines { get; } = new();
}

/// <param name="Name">As written in the spreadsheet (nicknames vary: they are mapped to residents on import).</param>
public sealed record ParsedAmount(string Name, decimal Amount);

/// <param name="Amount">Positive (already turned from the spreadsheet's negative value).</param>
public sealed record ParsedLine(string Who, string What, decimal Amount);
