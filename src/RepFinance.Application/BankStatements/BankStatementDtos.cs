namespace RepFinance.Application.BankStatements;

public sealed record BankStatementDto(string Format, IReadOnlyList<BankStatementLineDto> Lines);

/// <param name="Reference">Stable id of the line. Send it back as externalReference when importing it.</param>
/// <param name="Direction">"Debit" (money out: candidate expense), "Credit" (money in: e.g. a resident paying) or "Yield".</param>
/// <param name="Amount">Always positive; see Direction.</param>
/// <param name="SuggestedCategory">From the first import rule that matches; null when none does.</param>
/// <param name="AlreadyImported">True when this exact line was already used in some month
/// (imported as an expense, or as proof of a payment or of a paid bill).</param>
/// <param name="Ignored">An "ignore" import rule matched it (e.g. a transfer to your personal account).</param>
public sealed record BankStatementLineDto(
    string Reference,
    DateOnly Date,
    string Type,
    string Description,
    decimal Amount,
    string Direction,
    string? SuggestedCategory,
    string SuggestedDescription,
    bool AlreadyImported,
    bool Ignored);
