namespace RepFinance.Infrastructure.BankStatements;

/// <summary>
/// A word on a PDF page with its position, measured from the TOP-left corner of the page
/// (PDF coordinates start at the bottom-left, so the reader converts them).
/// </summary>
public sealed record StatementWord(int Page, string Text, double Left, double Top);
