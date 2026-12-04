using System.Globalization;
using System.Text.RegularExpressions;
using RepFinance.Application.BankStatements;

namespace RepFinance.Infrastructure.BankStatements;

/// <summary>
/// Rebuilds the "Lançamentos" table of the Itaú statement PDF from word positions.
///
/// The table has 5 columns: Data | Lançamentos | Descrição | Valor (R$) | Saldo (R$).
/// Long texts wrap onto the next visual line (e.g. "PAGAMENTO DE PIX QR" / "CODE"), so a row is:
///   one line that has a date in the first column + the following lines without a date.
/// Rows that only carry a balance (date + saldo, no value) are skipped.
///
/// Column boundaries come from the header row itself, so small layout shifts do not break it.
/// Kept free of PdfPig types so it can be unit-tested with plain words.
/// </summary>
public static partial class ItauStatementLayoutParser
{
    private const double SameLineTolerance = 3.0;
    private static readonly CultureInfo Brazil = CultureInfo.GetCultureInfo("pt-BR");

    [GeneratedRegex(@"^\d{2}/\d{2}/\d{4}$")]
    private static partial Regex DatePattern();

    [GeneratedRegex(@"^-?\d{1,3}(\.\d{3})*,\d{2}$")]
    private static partial Regex AmountPattern();

    public static IReadOnlyList<BankTransaction> Parse(IEnumerable<StatementWord> words)
    {
        var rows = new List<Row>();
        Row? current = null;

        foreach (var pageWords in words.GroupBy(w => w.Page).OrderBy(g => g.Key))
        {
            var lines = GroupIntoLines(pageWords);
            var headerIndex = lines.FindIndex(IsHeader);
            if (headerIndex < 0)
                continue; // e.g. the last page with only legal text

            var columns = Columns.From(lines[headerIndex]);
            var reachedEnd = false;

            foreach (var line in lines.Skip(headerIndex + 1))
            {
                if (IsEndOfTable(line, columns))
                {
                    reachedEnd = true;
                    break;
                }

                var date = line.FirstOrDefault(w => w.Left < columns.TypeStart && DatePattern().IsMatch(w.Text));
                if (date is not null)
                {
                    current = new Row(DateOnly.ParseExact(date.Text, "dd/MM/yyyy", Brazil));
                    rows.Add(current);
                }

                current?.Add(line, columns);
            }

            if (reachedEnd)
                break;
        }

        return rows
            .Where(row => row.Amount is not null && row.Type.Count > 0)
            .Select(row => new BankTransaction(
                row.Date,
                string.Join(' ', row.Type),
                string.Join(' ', row.Description),
                decimal.Parse(row.Amount!, NumberStyles.Number | NumberStyles.AllowLeadingSign, Brazil)))
            .ToList();
    }

    internal static bool IsAmount(string text) => AmountPattern().IsMatch(text);

    private static List<List<StatementWord>> GroupIntoLines(IEnumerable<StatementWord> words)
    {
        var lines = new List<List<StatementWord>>();

        foreach (var word in words.OrderBy(w => w.Top).ThenBy(w => w.Left))
        {
            // Pieces of the same row can be ±1pt apart (e.g. the value is printed slightly higher than the date)
            if (lines.Count > 0 && Math.Abs(word.Top - lines[^1][0].Top) <= SameLineTolerance)
                lines[^1].Add(word);
            else
                lines.Add([word]);
        }

        // Words were added ordered by height first; inside a line only the horizontal order matters.
        // In a real PDF "PIX" and "ENVIADO" can differ by a fraction of a point, which put them in reverse order.
        return lines.Select(line => line.OrderBy(w => w.Left).ToList()).ToList();
    }

    private static bool IsHeader(List<StatementWord> line) =>
        line.Any(w => w.Text == "Data")
        && line.Any(w => w.Text.StartsWith("Descri", StringComparison.OrdinalIgnoreCase))
        && line.Any(w => w.Text == "Saldo");

    // "Posição consolidada" starts the summary below the table
    private static bool IsEndOfTable(List<StatementWord> line, Columns columns) =>
        line.Any(w => w.Left < columns.TypeStart && w.Text.StartsWith("Posi", StringComparison.OrdinalIgnoreCase));

    private sealed record Columns(double TypeStart, double DescriptionStart, double AmountStart, double BalanceStart)
    {
        public static Columns From(List<StatementWord> header)
        {
            double LeftOf(Func<string, bool> predicate) => header.First(w => predicate(w.Text)).Left;

            var type = LeftOf(t => t.StartsWith("Lan", StringComparison.OrdinalIgnoreCase));
            var description = LeftOf(t => t.StartsWith("Descri", StringComparison.OrdinalIgnoreCase));
            var value = LeftOf(t => t.StartsWith("Valor", StringComparison.OrdinalIgnoreCase));
            var balance = LeftOf(t => t == "Saldo");

            // Values are right-aligned, so they may start a little before the "Valor" header.
            return new Columns(
                TypeStart: type - 5,
                DescriptionStart: description - 5,
                AmountStart: (description + value) / 2,
                BalanceStart: balance - 5);
        }
    }

    private sealed class Row(DateOnly date)
    {
        public DateOnly Date { get; } = date;
        public List<string> Type { get; } = [];
        public List<string> Description { get; } = [];
        public string? Amount { get; private set; }

        public void Add(IEnumerable<StatementWord> line, Columns columns)
        {
            foreach (var word in line)
            {
                if (word.Left < columns.TypeStart || word.Left >= columns.BalanceStart)
                    continue; // date or running balance

                if (word.Left >= columns.AmountStart && IsAmount(word.Text))
                    Amount ??= word.Text;
                else if (word.Left >= columns.DescriptionStart)
                    Description.Add(word.Text);
                else
                    Type.Add(word.Text);
            }
        }
    }
}
