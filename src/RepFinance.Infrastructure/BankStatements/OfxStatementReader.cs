using System.Text;
using RepFinance.Application.BankStatements;

namespace RepFinance.Infrastructure.BankStatements;

internal sealed class OfxStatementReader : IBankStatementReader
{
    public string FormatName => "OFX";

    public bool CanRead(string fileName) => fileName.EndsWith(".ofx", StringComparison.OrdinalIgnoreCase);

    public IReadOnlyList<BankTransaction> Read(Stream content)
    {
        using var buffer = new MemoryStream();
        content.CopyTo(buffer);
        var bytes = buffer.ToArray();

        // Brazilian banks usually declare CHARSET:1252 in the header; accents break if read as UTF-8.
        var header = Encoding.ASCII.GetString(bytes, 0, Math.Min(bytes.Length, 400));
        var encoding = header.Contains("CHARSET:1252", StringComparison.OrdinalIgnoreCase) || header.Contains("CHARSET:ISO", StringComparison.OrdinalIgnoreCase)
            ? Encoding.Latin1
            : Encoding.UTF8;

        return OfxStatementParser.Parse(encoding.GetString(bytes));
    }
}
