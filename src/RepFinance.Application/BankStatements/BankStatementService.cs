using System.Security.Cryptography;
using System.Text;
using RepFinance.Domain.Entities;
using RepFinance.Domain.Exceptions;
using RepFinance.Domain.Repositories;

namespace RepFinance.Application.BankStatements;

/// <summary>
/// Reads an uploaded bank statement and returns its lines with a suggested category for each.
/// Nothing is saved here: the person reviews the lines and imports the ones they want
/// (POST /billing-periods/{month}/expenses/batch).
/// </summary>
public sealed class BankStatementService(
    IEnumerable<IBankStatementReader> readers,
    IImportRuleRepository importRules,
    IBillingPeriodRepository billingPeriods)
{
    public async Task<BankStatementDto> ReadAsync(string fileName, Stream content, CancellationToken cancellationToken = default)
    {
        var (format, lines) = await ReadLinesAsync(fileName, content, cancellationToken);
        return new BankStatementDto(format, lines.Select(l => l.Line).ToList());
    }

    /// <summary>Same as <see cref="ReadAsync"/>, keeping the full text of each line (used to find residents' names).</summary>
    internal async Task<(string Format, IReadOnlyList<ReadLine> Lines)> ReadLinesAsync(
        string fileName, Stream content, CancellationToken cancellationToken)
    {
        var reader = readers.FirstOrDefault(r => r.CanRead(fileName))
            ?? throw new ArgumentException("Unsupported file. Send the Itaú statement PDF or an OFX file.", nameof(fileName));

        IReadOnlyList<BankTransaction> transactions;
        try
        {
            transactions = reader.Read(content);
        }
        catch (Exception exception) when (exception is not ArgumentException)
        {
            throw new DomainException($"Could not read the file as {reader.FormatName}. Is it the right statement?", exception);
        }

        if (transactions.Count == 0)
            throw new DomainException($"No transactions were found in the file ({reader.FormatName}).");

        // Longest pattern first: "SANEAMENTO DE BAURU" wins over "BAURU"
        var rules = (await importRules.ListAsync(cancellationToken)).OrderByDescending(r => r.Pattern.Length).ToList();
        var references = BuildReferences(transactions);
        var imported = await billingPeriods.GetImportedReferencesAsync(references, cancellationToken);

        var lines = transactions
            .Select((transaction, index) => new ReadLine(ToLine(transaction, references[index], rules, imported), transaction.FullText))
            .OrderByDescending(line => line.Line.Date)
            .ToList();

        return (reader.FormatName, lines);
    }

    internal sealed record ReadLine(BankStatementLineDto Line, string FullText);

    private static BankStatementLineDto ToLine(
        BankTransaction transaction, string reference, IReadOnlyList<ImportRule> rules, IReadOnlySet<string> imported)
    {
        var rule = rules.FirstOrDefault(r => r.Matches(transaction.FullText));
        var direction = transaction.IsYield ? "Yield" : transaction.IsDebit ? "Debit" : "Credit";

        return new BankStatementLineDto(
            Reference: reference,
            Date: transaction.Date,
            Type: transaction.Type,
            Description: transaction.Description,
            Amount: Math.Abs(transaction.Amount),
            Direction: direction,
            SuggestedCategory: rule is { Ignore: false } ? rule.Category.ToString() : null,
            SuggestedDescription: rule?.Description ?? ToTitleCase(transaction.Description),
            AlreadyImported: imported.Contains(reference),
            Ignored: rule?.Ignore ?? false);
    }

    /// <summary>
    /// OFX lines have a bank id (FITID). PDF lines do not, so the reference is a hash of date + amount + text.
    /// Two identical lines on the same day (e.g. two R$ 50 Pix to the same person) get #1, #2 appended
    /// before hashing, so both can be imported.
    /// </summary>
    private static List<string> BuildReferences(IReadOnlyList<BankTransaction> transactions)
    {
        var occurrences = new Dictionary<string, int>();
        var references = new List<string>(transactions.Count);

        foreach (var transaction in transactions)
        {
            if (!string.IsNullOrWhiteSpace(transaction.BankId))
            {
                references.Add($"ofx:{transaction.BankId}");
                continue;
            }

            var key = $"{transaction.Date:yyyyMMdd}|{transaction.Amount:0.00}|{ImportRule.Normalize(transaction.FullText)}";
            var occurrence = occurrences[key] = occurrences.GetValueOrDefault(key) + 1;

            var hash = SHA256.HashData(Encoding.UTF8.GetBytes($"{key}#{occurrence}"));
            references.Add($"pdf:{Convert.ToHexString(hash)[..40]}");
        }

        return references;
    }

    private static string ToTitleCase(string text) =>
        System.Globalization.CultureInfo.GetCultureInfo("pt-BR").TextInfo.ToTitleCase(text.ToLowerInvariant());
}
