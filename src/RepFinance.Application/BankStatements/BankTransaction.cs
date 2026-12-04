namespace RepFinance.Application.BankStatements;

/// <summary>
/// One line of a bank statement, already parsed. <see cref="Amount"/> is negative for money leaving the account.
/// </summary>
/// <param name="Type">What the bank calls it: "PIX ENVIADO", "PAGAMENTO DE BOLETO"…</param>
/// <param name="Description">Who/what: "CPFL PAULISTA", "COMPANHIA SANEAMENTO DE BAURU"…</param>
/// <param name="BankId">Id given by the bank (OFX FITID). Null when the format has none (Itaú PDF).</param>
public sealed record BankTransaction(DateOnly Date, string Type, string Description, decimal Amount, string? BankId = null)
{
    public bool IsDebit => Amount < 0m;

    /// <summary>Automatic investment yield ("RENDIMENTOS"): neither an expense nor a resident payment.</summary>
    public bool IsYield => Type.Contains("RENDIMENTO", StringComparison.OrdinalIgnoreCase);

    public string FullText => $"{Type} {Description}".Trim();
}
