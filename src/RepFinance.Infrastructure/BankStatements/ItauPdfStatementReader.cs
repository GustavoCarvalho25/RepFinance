using RepFinance.Application.BankStatements;
using UglyToad.PdfPig;

namespace RepFinance.Infrastructure.BankStatements;

/// <summary>Extracts the words of the PDF exported by the Itaú app/website and hands them to the layout parser.</summary>
internal sealed class ItauPdfStatementReader : IBankStatementReader
{
    public string FormatName => "Itaú (PDF)";

    public bool CanRead(string fileName) => fileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase);

    public IReadOnlyList<BankTransaction> Read(Stream content)
    {
        using var buffer = new MemoryStream();
        content.CopyTo(buffer);

        using var document = PdfDocument.Open(buffer.ToArray());

        var words = document.GetPages()
            .SelectMany(page => page.GetWords().Select(word => new StatementWord(
                page.Number,
                word.Text,
                word.BoundingBox.Left,
                page.Height - word.BoundingBox.Top))) // PDF y grows upwards; the parser wants distance from the top
            .ToList();

        return ItauStatementLayoutParser.Parse(words);
    }
}
