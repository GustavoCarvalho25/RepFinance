using System.Globalization;
using System.Text.RegularExpressions;
using RepFinance.Application.BankStatements;

namespace RepFinance.Infrastructure.BankStatements;

/// <summary>
/// Parses OFX (Open Financial Exchange), the format Brazilian internet bankings export for accounting software.
/// Banks send the old SGML flavour (tags without closing tags) or XML; both work here because only
/// "&lt;TAG&gt;value" pairs inside each &lt;STMTTRN&gt; block are read.
/// </summary>
public static partial class OfxStatementParser
{
    [GeneratedRegex(@"<STMTTRN>(.*?)</STMTTRN>", RegexOptions.Singleline | RegexOptions.IgnoreCase)]
    private static partial Regex TransactionBlock();

    [GeneratedRegex(@"<(?<tag>[A-Z0-9.]+)>(?<value>[^<\r\n]*)", RegexOptions.IgnoreCase)]
    private static partial Regex TagValue();

    public static IReadOnlyList<BankTransaction> Parse(string ofx)
    {
        var transactions = new List<BankTransaction>();

        foreach (Match block in TransactionBlock().Matches(ofx))
        {
            var fields = TagValue().Matches(block.Groups[1].Value)
                .GroupBy(m => m.Groups["tag"].Value.ToUpperInvariant())
                .ToDictionary(g => g.Key, g => g.First().Groups["value"].Value.Trim());

            if (!fields.TryGetValue("DTPOSTED", out var posted) || posted.Length < 8 || !fields.TryGetValue("TRNAMT", out var amountText))
                continue;

            var date = DateOnly.ParseExact(posted[..8], "yyyyMMdd", CultureInfo.InvariantCulture);
            var amount = decimal.Parse(amountText.Replace(',', '.'), NumberStyles.Number | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);
            var memo = fields.GetValueOrDefault("MEMO") ?? string.Empty;
            var name = fields.GetValueOrDefault("NAME") ?? string.Empty;

            transactions.Add(new BankTransaction(
                date,
                Type: fields.GetValueOrDefault("TRNTYPE") ?? string.Empty,
                Description: string.IsNullOrWhiteSpace(memo) ? name : memo,
                Amount: amount,
                BankId: fields.GetValueOrDefault("FITID")));
        }

        return transactions;
    }
}
