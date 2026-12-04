namespace RepFinance.Application.BankStatements;

/// <summary>Reads one bank statement format. Implementations live in Infrastructure (PDF and OFX libraries).</summary>
public interface IBankStatementReader
{
    /// <summary>Human name of the format, e.g. "Itaú (PDF)".</summary>
    string FormatName { get; }

    bool CanRead(string fileName);

    IReadOnlyList<BankTransaction> Read(Stream content);
}
