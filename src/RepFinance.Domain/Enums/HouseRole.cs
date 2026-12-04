namespace RepFinance.Domain.Enums;

/// <summary>What a person can do inside one house. The same person can have different roles in different houses.</summary>
public enum HouseRole
{
    /// <summary>"Financeiro": closes the month, checks payments, configures the house.</summary>
    Treasurer = 1,
    /// <summary>Lives in the house and sees their own bill (portal, a later stage).</summary>
    Resident = 2
}
