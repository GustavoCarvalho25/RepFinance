using System.Globalization;
using System.Text;
using Ardalis.GuardClauses;
using RepFinance.Domain.Enums;
using RepFinance.Domain.SeedWork;

namespace RepFinance.Domain.Entities;

/// <summary>
/// "When a bank statement line contains <see cref="Pattern"/>, it is <see cref="Category"/>".
/// E.g. "CPFL" → Electricity, "SANEAMENTO" → Water, "PJBANK" → Rent.
/// Matching ignores case and accents ("Fátima" matches "FATIMA").
/// An <see cref="Ignore"/> rule hides the line instead (e.g. transfers between the house account and the
/// treasurer's personal account): it is neither an expense nor a payment.
/// </summary>
public sealed class ImportRule : Entity, IAggregateRoot
{
    public string Pattern { get; private set; }
    public ExpenseCategory Category { get; private set; }

    /// <summary>Optional friendlier description for the expense (e.g. "Luz" instead of "CPFL PAULISTA").</summary>
    public string? Description { get; private set; }

    public bool Ignore { get; private set; }

    public ImportRule(string pattern, ExpenseCategory category, string? description = null, bool ignore = false)
    {
        Pattern = null!;
        Update(pattern, category, description, ignore);
    }

    private ImportRule() => Pattern = null!;

    public void Update(string pattern, ExpenseCategory category, string? description, bool ignore = false)
    {
        Guard.Against.EnumOutOfRange(category, nameof(category));

        var normalized = Normalize(Guard.Against.NullOrWhiteSpace(pattern, nameof(pattern)));
        if (normalized.Length < 3)
            throw new ArgumentException("Pattern must have at least 3 characters.", nameof(pattern));

        Pattern = normalized;
        Category = category;
        Description = string.IsNullOrWhiteSpace(description) ? null : description.Trim();
        Ignore = ignore;
    }

    public bool Matches(string text) => Normalize(text).Contains(Pattern, StringComparison.Ordinal);

    /// <summary>Upper case, no accents, single spaces: "  Maria de Fátima " → "MARIA DE FATIMA".</summary>
    public static string Normalize(string text)
    {
        var decomposed = text.Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(decomposed.Length);

        foreach (var character in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) != UnicodeCategory.NonSpacingMark)
                builder.Append(character);
        }

        return string.Join(' ', builder.ToString()
                .Normalize(NormalizationForm.FormC)
                .ToUpperInvariant()
                .Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }
}
