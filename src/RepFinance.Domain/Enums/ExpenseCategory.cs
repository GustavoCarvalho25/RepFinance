namespace RepFinance.Domain.Enums;

public enum ExpenseCategory
{
    /// <summary>The landlord's rent ("Aluguel"). Split by room score, not equally.</summary>
    Rent = 1,
    Internet = 2,
    Electricity = 3,
    Water = 4,
    /// <summary>Housekeeper ("Fátima").</summary>
    Housekeeping = 5,
    /// <summary>Street security ("Guardinha").</summary>
    Security = 6,
    /// <summary>The house dog ("Danada"): food, vet, etc.</summary>
    Pet = 7,
    /// <summary>Shared groceries and cleaning supplies ("Compras").</summary>
    Groceries = 8,
    /// <summary>Shared subscriptions (Game Pass, streaming...).</summary>
    Subscription = 9,
    Gas = 10,
    Maintenance = 11,
    Other = 99
}
