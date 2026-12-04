using System.Globalization;
using RepFinance.Domain.Entities;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Application.Imports;

/// <summary>
/// Reads the house spreadsheet. Each tab has one job, and the history comes from the one that has it complete:
///
///   • "2. Contas do Mês" — the history: one row per month since 2021 with the total of each kind of bill,
///     "Gasto Total", "Arrecadado" (what the residents paid) and "Lucro". A row without "Arrecadado" is the month
///     still being closed.
///   • "4. Controle de Pagamentos Moradores" — who lived there each month and their share (one column per month).
///   • "3. Cálculo do Aluguel" — the month being closed now: rooms with scores and capacity, who lives in each room,
///     shared-area percentage and kitty.
///   • "1. Fluxo de Caixa" — a working area for the closing. Only its last block ("GASTOS &lt;mês&gt;") is used: the
///     itemized expenses of the month being closed, with who paid each one.
///
/// The tabs have no years in the month names, so they are worked out from the order of the rows (or the year written
/// at the start of each year in tab 2). Pure: no database, no files, so it is tested with small fictional grids.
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

        SpreadsheetSheet? Tab(char number) => sheets.FirstOrDefault(s => s.Name.TrimStart().StartsWith(number));

        var bills = Tab('2');
        if (bills is null)
            warnings.Add("Aba \"2. Contas do Mês\" não encontrada: os meses e as despesas não serão importados.");
        else
            ParseBills(bills, currentMonth, MonthOf, warnings);

        var payments = Tab('4');
        (ReferenceMonth First, ReferenceMonth Last)? paymentRange = null;
        if (payments is null)
            warnings.Add("Aba \"4. Controle de Pagamentos Moradores\" não encontrada: quem morava em cada mês não será importado.");
        else
            paymentRange = ParsePayments(payments, currentMonth, MonthOf, warnings);

        var calculation = Tab('3');
        if (calculation is null)
            warnings.Add("Aba \"3. Cálculo do Aluguel\" não encontrada: quartos e moradores atuais não serão importados.");

        var cashFlow = Tab('1');

        var all = months.Values.ToList();
        return new ParsedHistory(
            all,
            paymentRange,
            all.Count == 0 ? null : (all[0].Month, all[^1].Month),
            warnings)
        {
            Setup = calculation is null ? null : ParseCalculation(calculation, warnings),
            CurrentBlock = cashFlow is null ? null : ParseLastBlock(cashFlow)
        };
    }

    // ---------- tab 2 ----------

    private static void ParseBills(
        SpreadsheetSheet sheet, ReferenceMonth currentMonth, Func<ReferenceMonth, ParsedMonth> monthOf, List<string> warnings)
    {
        // Header: "Compras | NET + TV | Luz | ... | Gasto Total | Arrecadado | Lucro"
        int header = -1, totalCol = -1, collectedCol = -1;
        for (var r = 0; r < sheet.Rows.Count && header < 0; r++)
        {
            for (var c = 0; c < sheet.Rows[r].Count; c++)
            {
                if (Normalize(sheet.Cell(r, c).Text) == "GASTO TOTAL" && Normalize(sheet.Cell(r, c + 1).Text) == "ARRECADADO")
                {
                    (header, totalCol, collectedCol) = (r, c, c + 1);
                    break;
                }
            }
        }

        if (header < 0)
        {
            warnings.Add("Aba 2: não encontrei o cabeçalho \"... | Gasto Total | Arrecadado\".");
            return;
        }

        var firstBillCol = Enumerable.Range(0, totalCol).First(c => !string.IsNullOrWhiteSpace(sheet.Cell(header, c).Text));
        var labelCol = Math.Max(0, firstBillCol - 1);
        var yearCol = labelCol - 1;
        var billCols = Enumerable.Range(firstBillCol, totalCol - firstBillCol)
            .Where(c => !string.IsNullOrWhiteSpace(sheet.Cell(header, c).Text))
            .ToList();

        var rows = new List<(int Row, int Month, int? Year, string Label)>();
        int? pendingYear = null; // a year written on a row that is not a month (e.g. "2021 | Casa antiga") applies to the next month
        for (var r = header + 1; r < sheet.Rows.Count; r++)
        {
            int? year = yearCol >= 0 && Amount(sheet.Cell(r, yearCol)) is { } y && y is >= 2000 and <= 2100 ? (int)y : null;
            var label = sheet.Cell(r, labelCol).Text.Trim();
            if (label.Length == 0)
                continue;

            var name = label.Split('/', ' ')[0];
            if (MonthIndex(name) is not { } month)
            {
                pendingYear = year ?? pendingYear;
                if (Amount(sheet.Cell(r, totalCol)) is not null)
                    warnings.Add($"Aba 2: a linha \"{label}\" não é um mês e ficou de fora.");
                continue;
            }

            rows.Add((r, month, year ?? pendingYear, label));
            pendingYear = null;
        }

        if (rows.Count == 0)
        {
            warnings.Add("Aba 2: nenhum mês encontrado.");
            return;
        }

        // Rows are consecutive months. The year comes from column A when written, otherwise from the row before.
        var dated = new ReferenceMonth[rows.Count];
        var lastKnown = rows.FindIndex(x => x.Year is not null);
        if (lastKnown < 0)
        {
            dated[^1] = new ReferenceMonth(rows[^1].Month <= currentMonth.Month ? currentMonth.Year : currentMonth.Year - 1, rows[^1].Month);
            for (var i = rows.Count - 2; i >= 0; i--)
                dated[i] = new ReferenceMonth(rows[i].Month < dated[i + 1].Month ? dated[i + 1].Year : dated[i + 1].Year - 1, rows[i].Month);
        }
        else
        {
            for (var i = 0; i < rows.Count; i++)
            {
                if (rows[i].Year is { } year)
                    dated[i] = new ReferenceMonth(year, rows[i].Month);
                else if (i == 0)
                    dated[i] = new ReferenceMonth(rows[lastKnown].Year!.Value, rows[i].Month);
                else
                    dated[i] = new ReferenceMonth(rows[i].Month > dated[i - 1].Month ? dated[i - 1].Year : dated[i - 1].Year + 1, rows[i].Month);
            }
        }

        for (var i = 0; i < rows.Count; i++)
        {
            var month = monthOf(dated[i]);
            month.Label = rows[i].Label;
            month.Collected = Amount(sheet.Cell(rows[i].Row, collectedCol));

            foreach (var col in billCols)
            {
                if (Amount(sheet.Cell(rows[i].Row, col)) is { } value && value > 0m)
                    month.Expenses.Add(new ParsedLine(HouseName, sheet.Cell(header, col).Text.Trim(), value));
            }
        }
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

    // ---------- tab 1 ----------

    /// <summary>The itemized expenses of the last "GASTOS &lt;mês&gt;" block (negative values), with who paid each one.</summary>
    private static ParsedBlock? ParseLastBlock(SpreadsheetSheet sheet)
    {
        int header = -1, dateCol = -1, whoCol = -1, whatCol = -1, valueCol = -1;
        for (var r = 0; r < sheet.Rows.Count && header < 0; r++)
        {
            for (var c = 0; c < sheet.Rows[r].Count; c++)
            {
                if (Normalize(sheet.Cell(r, c).Text) == "QUEM" && Normalize(sheet.Cell(r, c + 1).Text) == "O QUE" && Normalize(sheet.Cell(r, c + 2).Text) == "VALOR")
                {
                    (header, dateCol, whoCol, whatCol, valueCol) = (r, c - 1, c, c + 1, c + 2);
                    break;
                }
            }
        }

        if (header < 0)
            return null;

        ParsedBlock? last = null;
        for (var r = header + 1; r < sheet.Rows.Count; r++)
        {
            var marker = Normalize(sheet.Cell(r, dateCol).Text);
            if (marker.StartsWith("GASTOS ", StringComparison.Ordinal))
            {
                last = new ParsedBlock(sheet.Cell(r, dateCol).Text.Trim(), new List<ParsedLine>());
                continue;
            }

            var who = sheet.Cell(r, whoCol).Text.Trim();
            var what = sheet.Cell(r, whatCol).Text.Trim();
            if (last is null || who.Length == 0 || Amount(sheet.Cell(r, valueCol)) is not { } value || value >= 0m)
                continue;

            last.Lines.Add(new ParsedLine(who, what.Length == 0 ? "Sem descrição" : what, -value));
        }

        return last;
    }

    // ---------- helpers ----------

    private static ReferenceMonth LatestNotAfter(int month, ReferenceMonth current) =>
        new(month <= current.Month ? current.Year : current.Year - 1, month);

    private static int? MonthIndex(string text)
    {
        var index = Array.IndexOf(MonthNames, Normalize(text));
        return index < 0 ? null : index + 1;
    }

    /// <summary>"50,00%" or 0.5 → 50.</summary>
    private static decimal? Percent(SpreadsheetCell cell) =>
        cell.Number is { } number
            ? number <= 1m ? number * 100m : number
            : Amount(new SpreadsheetCell(cell.Text.Replace("%", string.Empty, StringComparison.Ordinal), null));

    /// <summary>Numbers come as numbers; text like "R$ 1.203,72", "-R$ 50,00", "$88,90" or "R$459,18" is parsed too. "-" means nothing.</summary>
    internal static decimal? Amount(SpreadsheetCell cell)
    {
        if (cell.Number is { } number)
            return Math.Round(number, 2);

        var text = cell.Text.Replace("R$", string.Empty, StringComparison.Ordinal).Replace("$", string.Empty, StringComparison.Ordinal)
            .Replace(" ", string.Empty).Replace(" ", string.Empty);
        if (text.Length == 0 || text == "-")
            return null;

        return decimal.TryParse(text, NumberStyles.Number | NumberStyles.AllowLeadingSign, Brazil, out var value)
            ? Math.Round(value, 2)
            : null;
    }

    internal static string Normalize(string text) => ImportRule.Normalize(text ?? string.Empty);
}

/// <param name="MonthsRange">First and last month found (tab 2, plus tab 4 months tab 2 does not have).</param>
public sealed record ParsedHistory(
    IReadOnlyList<ParsedMonth> Months,
    (ReferenceMonth First, ReferenceMonth Last)? PaymentsRange,
    (ReferenceMonth First, ReferenceMonth Last)? MonthsRange,
    IReadOnlyList<string> Warnings)
{
    /// <summary>Rooms and residents of the month being closed now (tab 3). Null when the tab is missing.</summary>
    public ParsedSetup? Setup { get; init; }

    /// <summary>Last block of tab 1: itemized expenses of the month being closed.</summary>
    public ParsedBlock? CurrentBlock { get; init; }
}

/// <summary>One month (named after its expenses).</summary>
/// <param name="Residents">Each one's share (tab 4).</param>
/// <param name="Expenses">Total of each kind of bill (tab 2), all paid from the house account.</param>
public sealed record ParsedMonth(ReferenceMonth Month, List<ParsedAmount> Residents, List<ParsedLine> Expenses)
{
    /// <summary>"Arrecadado" of tab 2: what the residents paid in total. Null = the month is still being closed.</summary>
    public decimal? Collected { get; set; }

    /// <summary>The row label in tab 2 (e.g. "Julho/Casa Nova").</summary>
    public string? Label { get; set; }

    public decimal TotalExpenses => Expenses.Sum(e => e.Amount);
}

/// <param name="Name">As written in the spreadsheet (nicknames vary: they are mapped to residents on import).</param>
public sealed record ParsedAmount(string Name, decimal Amount);

/// <param name="Amount">Positive.</param>
public sealed record ParsedLine(string Who, string What, decimal Amount);

public sealed record ParsedBlock(string Label, List<ParsedLine> Lines)
{
    public decimal Total => Lines.Sum(l => l.Amount);
}

/// <param name="SharedAreaPercent">E.g. 50 (percent). Null when not found.</param>
public sealed record ParsedSetup(
    IReadOnlyList<ParsedRoom> Rooms,
    IReadOnlyList<ParsedOccupant> Occupants,
    decimal? SharedAreaPercent,
    decimal? Kitty);

public sealed record ParsedRoom(string Name, decimal Score, int Capacity);

public sealed record ParsedOccupant(string Name, string Room);
