namespace RepFinance.Domain.Enums;

/// <summary>Where an expense came from. Shown in the closing table so you know what to double-check.</summary>
public enum ExpenseSource
{
    /// <summary>Typed by hand.</summary>
    Manual = 1,

    /// <summary>Created from a recurring expense when the month was opened (amount can be edited).</summary>
    Recurring = 2,

    /// <summary>Imported from the bank statement (Itaú PDF or OFX).</summary>
    BankStatement = 3,

    /// <summary>Sent by the resident who paid it, in the resident portal (an advance of their rent).</summary>
    Resident = 4
}
