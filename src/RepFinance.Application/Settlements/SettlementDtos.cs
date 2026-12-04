using RepFinance.Application.BankStatements;

namespace RepFinance.Application.Settlements;

/// <summary>
/// "Conferência" of a published month: who paid, which bills were paid, and (after a statement upload)
/// suggestions taken from the bank statement. Suggestions are never saved automatically.
/// </summary>
/// <param name="UnmatchedLines">Statement lines that are not a payment, a paid bill, already used or ignored:
/// e.g. something you paid and forgot to post in the group (add it to the open month).</param>
public sealed record SettlementDto(
    string ReferenceMonth,
    string Status,
    bool IsSettled,
    IReadOnlyList<ResidentSettlementDto> Residents,
    IReadOnlyList<BillSettlementDto> Bills,
    IReadOnlyList<BankStatementLineDto> UnmatchedLines,
    int IgnoredLineCount);

/// <param name="AmountDue">Negative = the house pays them back.</param>
/// <param name="Balance">What is still missing. Zero = settled.</param>
public sealed record ResidentSettlementDto(
    Guid ResidentId,
    string ResidentName,
    decimal AmountDue,
    decimal Paid,
    decimal Balance,
    IReadOnlyList<PaymentDto> Payments,
    StatementMatchDto? Suggestion);

public sealed record PaymentDto(Guid Id, decimal Amount, DateOnly PaidOn, string? ExternalReference, string? Note);

public sealed record BillSettlementDto(
    Guid ExpenseId,
    string Description,
    string Category,
    decimal Amount,
    DateOnly? PaidOn,
    bool PaidFromPersonalAccount,
    StatementMatchDto? Suggestion);

/// <param name="MatchedBy">"Name" (amount and name/description match) or "Amount" (only one line with that amount).</param>
public sealed record StatementMatchDto(string Reference, DateOnly Date, string Description, decimal Amount, string MatchedBy);

// Requests

/// <param name="Amount">Positive = the resident paid; negative = the house refunded them.</param>
public sealed record RecordPaymentRequest(Guid ResidentId, decimal Amount, DateOnly PaidOn, string? ExternalReference = null, string? Note = null);

/// <param name="PaidFromPersonalAccount">Paid from your personal account (it will not show up in the house statement).</param>
public sealed record MarkBillPaidRequest(DateOnly PaidOn, string? PaymentReference = null, bool PaidFromPersonalAccount = false);

public sealed record BillPaidRequest(Guid ExpenseId, DateOnly PaidOn, string? PaymentReference = null, bool PaidFromPersonalAccount = false);

/// <summary>"Confirmar tudo": applies the accepted suggestions in one go (one transaction).</summary>
public sealed record ApplySettlementRequest(IReadOnlyList<RecordPaymentRequest> Payments, IReadOnlyList<BillPaidRequest> PaidBills);
