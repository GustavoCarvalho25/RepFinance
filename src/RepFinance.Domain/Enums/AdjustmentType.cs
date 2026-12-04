namespace RepFinance.Domain.Enums;

public enum AdjustmentType
{
    /// <summary>Increases what the resident pays (e.g. late payment).</summary>
    Fine = 1,

    /// <summary>Decreases what the resident pays for a reason that is not an expense (e.g. an agreed exception).</summary>
    Discount = 2
}
