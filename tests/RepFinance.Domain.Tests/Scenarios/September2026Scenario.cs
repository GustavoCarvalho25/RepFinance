using RepFinance.Domain.Entities;
using RepFinance.Domain.Enums;
using RepFinance.Domain.Services;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Domain.Tests.Scenarios;

/// <summary>
/// The real numbers from the spreadsheet tab "3. Cálculo do Aluguel" for September/2026.
/// Used as a characterization test: the new system must reproduce what the house already agreed on.
/// </summary>
public sealed class September2026Scenario
{
    public static readonly Money Rent = new(3203.72m);

    // Compras 819,25 + Internet 120 + Luz 651,68 + Água 519,02 + Fátima 600 + Guardinha 50 + Gamepass 76,90 + Outros 434,59
    public static readonly Money SharedExpenses = new(3271.44m);

    public Room Suite { get; } = new("Suíte", new RoomScore(59m / 6m), capacity: 2);           // 9,8333…
    public Room FrontLarge { get; } = new("Quarto Frente Maior", new RoomScore(47m / 6m), 2); // 7,8333…
    public Room FrontSmall { get; } = new("Quarto Frente Menor", new RoomScore(6.5m), 2);
    public Room BackLarge { get; } = new("Quarto Fundo Maior", new RoomScore(8.95m), 3);
    public Room BackSmall { get; } = new("Quarto Fundo Menor", new RoomScore(7m), 2);
    public Room SmallRoom { get; } = new("Quartozinha", new RoomScore(2m), 1);
    public Room Fodaragem { get; } = new("Fodaragem", RoomScore.Zero, 2);

    public Resident Oscar { get; } = new("Oscar");
    public Resident Boli { get; } = new("Boli");
    public Resident Tonny { get; } = new("Tonny");
    public Resident Buzz { get; } = new("Buzz");
    public Resident Tyrone { get; } = new("Tyrone");
    public Resident Tirica { get; } = new("Tiriça");
    public Resident Tete { get; } = new("Tete");
    public Resident Prima { get; } = new("Prima");
    public Resident Chedder { get; } = new("Chedder");
    public Resident Graja { get; } = new("Graja");
    public Resident Noiva { get; } = new("Noiva");
    public Resident Xinxila { get; } = new("Xinxila");
    public Resident Dj { get; } = new("DJ");
    public Resident Madruga { get; } = new("Madruga");

    public IEnumerable<(Resident Resident, Room Room)> Assignments =>
    [
        (Oscar, Suite), (Boli, Suite),
        (Tonny, FrontLarge), (Buzz, FrontLarge),
        (Tyrone, FrontSmall), (Tirica, FrontSmall),
        (Tete, BackLarge), (Prima, BackLarge), (Chedder, BackLarge),
        (Graja, BackSmall), (Noiva, BackSmall),
        (Xinxila, SmallRoom),
        (Dj, Fodaragem), (Madruga, Fodaragem)
    ];

    public Resident FindResident(string name) =>
        Assignments.Select(a => a.Resident).Single(r => r.Name == name);

    /// <summary>
    /// Input with the discounts exactly as typed in the spreadsheet's "Descontos" column
    /// (Tiriça R$ 20,00 and Noiva R$ 29,84, which miss part of what they paid; see BillingPeriodTests).
    /// </summary>
    public RentCalculationInput CalculationInputAsInSpreadsheet()
    {
        var occupancies = Assignments
            .Select(a => new Occupancy(a.Resident.Id, a.Resident.Name, a.Room.Id, a.Room.Name, a.Room.Score))
            .ToList();

        var adjustments = new List<Adjustment>
        {
            Fine(Buzz), Fine(Prima), Fine(Chedder),
            Discount(Tonny, 235.10m), Discount(Buzz, 76.90m), Discount(Tirica, 20.00m),
            Discount(Chedder, 7.44m), Discount(Noiva, 29.84m), Discount(Dj, 51.69m), Discount(Madruga, 62.90m)
        };

        return new RentCalculationInput(
            Rent,
            SharedExpenses,
            occupancies,
            BillingSettings.Default,
            adjustments,
            new Dictionary<Guid, Money>());
    }

    /// <summary>
    /// The same month built the new way: every expense itemized (from the "1. Fluxo de Caixa" tab),
    /// with who paid it. Reimbursements are then calculated by the system instead of typed by hand.
    /// Assumption: the Game Pass paid by "Gus" in the cash flow is Buzz's (he got the R$ 76,90 discount).
    /// </summary>
    public BillingPeriod BillingPeriodWithItemizedExpenses()
    {
        var period = new BillingPeriod(new ReferenceMonth(2026, 9), BillingSettings.Default);

        foreach (var (resident, room) in Assignments)
            period.AssignResident(resident, room);

        // Paid from the house account
        period.AddExpense(ExpenseCategory.Rent, "Aluguel", new Money(3203.72m));
        period.AddExpense(ExpenseCategory.Housekeeping, "Fátima", new Money(600m));
        period.AddExpense(ExpenseCategory.Security, "Guardinha", new Money(50m));
        period.AddExpense(ExpenseCategory.Water, "Água", new Money(519.02m));
        period.AddExpense(ExpenseCategory.Electricity, "Luz", new Money(651.68m));
        period.AddExpense(ExpenseCategory.Internet, "Vivo", new Money(120m));
        period.AddExpense(ExpenseCategory.Groceries, "Compras", new Money(687.89m));
        period.AddExpense(ExpenseCategory.Gas, "Gás", new Money(120m));

        // Paid by residents
        period.AddExpense(ExpenseCategory.Subscription, "Gamepass", new Money(76.90m), Buzz.Id);
        period.AddExpense(ExpenseCategory.Groceries, "Compras", new Money(18.98m), Tirica.Id);
        period.AddExpense(ExpenseCategory.Groceries, "Compras", new Money(29.84m), Noiva.Id);
        period.AddExpense(ExpenseCategory.Groceries, "Compras", new Money(35.10m), Tonny.Id);
        period.AddExpense(ExpenseCategory.Groceries, "Compras", new Money(20.00m), Tirica.Id);
        period.AddExpense(ExpenseCategory.Groceries, "Compras", new Money(7.44m), Chedder.Id);
        period.AddExpense(ExpenseCategory.Maintenance, "Vidraceiro", new Money(200m), Tonny.Id);
        period.AddExpense(ExpenseCategory.Groceries, "Uber Compras", new Money(20.00m), Noiva.Id);
        period.AddExpense(ExpenseCategory.Maintenance, "Cadeado e vedante", new Money(51.69m), Dj.Id);
        period.AddExpense(ExpenseCategory.Maintenance, "Cabo internet", new Money(62.90m), Madruga.Id);

        period.AddAdjustment(Buzz.Id, AdjustmentType.Fine, new Money(10m), "Multa");
        period.AddAdjustment(Prima.Id, AdjustmentType.Fine, new Money(10m), "Multa");
        period.AddAdjustment(Chedder.Id, AdjustmentType.Fine, new Money(10m), "Multa");

        return period;
    }

    private static Adjustment Fine(Resident resident) =>
        new(resident.Id, AdjustmentType.Fine, new Money(10m), "Multa");

    private static Adjustment Discount(Resident resident, decimal amount) =>
        new(resident.Id, AdjustmentType.Discount, new Money(amount), "Desconto lançado na planilha");
}
