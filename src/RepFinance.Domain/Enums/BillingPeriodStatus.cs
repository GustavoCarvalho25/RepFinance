namespace RepFinance.Domain.Enums;

public enum BillingPeriodStatus
{
    /// <summary>Expenses, occupancies and adjustments can still change.</summary>
    Open = 1,

    /// <summary>Statements were frozen and sent to the WhatsApp group. Waiting for payments.</summary>
    Published = 2,

    /// <summary>All payments were confirmed. Nothing changes anymore.</summary>
    Closed = 3
}
