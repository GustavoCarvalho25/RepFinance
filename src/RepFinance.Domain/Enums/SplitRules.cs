namespace RepFinance.Domain.Enums;

/// <summary>How the rent is divided among the residents of a month.</summary>
public enum RentSplitRule
{
    /// <summary>Part equal for everyone (common areas), the rest by the score of the room. The república's rule.</summary>
    RoomScore = 1,
    /// <summary>The same for everyone.</summary>
    Equal = 2,
    /// <summary>Each resident has a fixed amount (a house rented by the room). The rent expense does not matter.</summary>
    Fixed = 3,
    /// <summary>Each resident has a weight (e.g. 30 for the biggest room); the rent is split proportionally.</summary>
    Weight = 4
}

/// <summary>How the other bills (electricity, internet, groceries…) are divided.</summary>
public enum BillsSplitRule
{
    Equal = 1,
    /// <summary>By the same weights as the rent.</summary>
    Weight = 2,
    /// <summary>Already included in the rent: nobody pays them separately (the house covers them).</summary>
    Included = 3
}
