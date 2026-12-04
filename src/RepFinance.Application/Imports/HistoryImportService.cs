using RepFinance.Domain.Entities;
using RepFinance.Domain.Enums;
using RepFinance.Domain.Exceptions;
using RepFinance.Domain.Repositories;
using RepFinance.Domain.SeedWork;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Application.Imports;

/// <summary>
/// Brings the spreadsheet history into the system in two steps: preview (nothing saved, shows names and
/// categories to check) and import (one transaction). Months that already exist here are never touched.
/// Names of people are only data from the file and from the person's choices; nothing is hard-coded.
/// </summary>
public sealed class HistoryImportService(
    ISpreadsheetReader reader,
    IBillingPeriodRepository billingPeriods,
    IResidentRepository residents,
    IImportRuleRepository importRules,
    IRoomRepository rooms,
    IUnitOfWork unitOfWork,
    TimeProvider timeProvider)
{
    public async Task<HistoryImportPreviewDto> PreviewAsync(string fileName, Stream content, CancellationToken cancellationToken = default)
    {
        var history = Read(fileName, content);
        var existing = (await billingPeriods.ListAsync(cancellationToken)).Select(p => p.ReferenceMonth).ToHashSet();
        var knownResidents = await residents.ListAsync(onlyActive: false, cancellationToken);
        var rules = await RulesAsync(cancellationToken);

        var months = history.Months
            .Select(m => new ImportMonthDto(
                m.Month.ToString(),
                m.Residents.Count,
                m.Residents.Sum(r => r.Amount),
                m.Expenses.Count,
                m.Expenses.Sum(e => e.Amount),
                existing.Contains(m.Month) ? "Exists" : m.Residents.Count > 0 ? "Closed" : "Open"))
            .ToList();

        var names = NamesIn(history)
            .Select(n =>
            {
                var match = FindResident(knownResidents, n.Name);
                var action = Normalize(n.Name) == SpreadsheetHistoryParser.HouseName ? "House" : match is null ? "New" : "Resident";
                var rentMonths = history.Months
                    .Where(m => m.Residents.Any(r => Normalize(r.Name) == Normalize(n.Name)))
                    .Select(m => m.Month.ToString())
                    .ToList();
                return new ImportNameDto(n.Name, n.Months.Count, n.Months.Min()?.ToString(), n.Months.Max()?.ToString(), action, match?.Id, rentMonths);
            })
            .OrderBy(n => n.SuggestedAction == "House" ? 0 : 1)
            .ThenBy(n => n.FirstMonth)
            .ToList();

        var descriptions = history.Months
            .SelectMany(m => m.Expenses)
            .GroupBy(e => Normalize(e.What))
            .Select(g => new ImportDescriptionDto(g.First().What, g.Count(), g.Sum(e => e.Amount), Categorize(g.First().What, rules).ToString()))
            .OrderByDescending(d => d.Count)
            .ToList();

        var knownRooms = await rooms.ListAsync(cancellationToken);
        var setup = history.Setup;
        var roomDtos = (setup?.Rooms ?? Array.Empty<ParsedRoom>())
            .Select(r => new ImportRoomDto(
                r.Name,
                r.Score,
                Math.Max(r.Capacity, setup!.Occupants.Count(o => Normalize(o.Room) == Normalize(r.Name))),
                setup.Occupants.Where(o => Normalize(o.Room) == Normalize(r.Name)).Select(o => o.Name).ToList(),
                knownRooms.Any(k => Normalize(k.Name) == Normalize(r.Name))))
            .ToList();

        // The open month that receives tab 3 shows how many residents it will have
        var currentMonth = history.Months.Where(m => m.Residents.Count == 0).Select(m => m.Month.ToString()).LastOrDefault();
        if (setup is not null && currentMonth is not null)
            months = months.Select(m => m.ReferenceMonth == currentMonth && m.Outcome == "Open" ? m with { ResidentCount = setup.Occupants.Count } : m).ToList();

        return new HistoryImportPreviewDto(
            history.PaymentsRange?.First.ToString(), history.PaymentsRange?.Last.ToString(),
            history.ExpensesRange?.First.ToString(), history.ExpensesRange?.Last.ToString(),
            months, names, descriptions, history.Warnings)
        {
            Rooms = roomDtos,
            SharedAreaPercent = setup?.SharedAreaPercent,
            KittyPerResident = setup?.Kitty,
            KittyFrom = history.ExpensesRange?.First.ToString(),
            FineCount = history.Months.Sum(m => m.Fines.Count)
        };
    }

    public async Task<HistoryImportResultDto> ImportAsync(
        string fileName, Stream content, HistoryImportRequest request, CancellationToken cancellationToken = default)
    {
        var history = Read(fileName, content);
        var warnings = history.Warnings.ToList();
        var existing = (await billingPeriods.ListAsync(cancellationToken)).Select(p => p.ReferenceMonth).ToHashSet();
        var knownResidents = (await residents.ListAsync(onlyActive: false, cancellationToken)).ToList();
        var rules = await RulesAsync(cancellationToken);

        var mappings = (request.Names ?? Array.Empty<ImportNameMapping>()).ToDictionary(m => Normalize(m.Name), m => m);
        var categories = (request.Categories ?? Array.Empty<ImportCategoryMapping>()).ToDictionary(c => Normalize(c.Description), c => c.Category);

        // ---- who is who ----
        var created = new List<Resident>();
        var people = new Dictionary<string, Resident?>(); // normalized spreadsheet name → resident (null = the house)

        foreach (var (name, _) in NamesIn(history))
        {
            var key = Normalize(name);
            var mapping = mappings.GetValueOrDefault(key);
            var action = mapping?.Action ?? (key == SpreadsheetHistoryParser.HouseName ? "House" : FindResident(knownResidents, name) is null ? "New" : "Resident");

            people[key] = action switch
            {
                "House" => null,
                "Resident" => (mapping?.ResidentId is { } id ? knownResidents.FirstOrDefault(r => r.Id == id) : FindResident(knownResidents, name))
                    ?? throw new DomainException($"Resident chosen for \"{name}\" was not found."),
                "New" => FindOrCreate(mapping?.NewName ?? name),
                _ => throw new ArgumentException($"Unknown action \"{action}\" for \"{name}\".", nameof(request))
            };
        }

        Resident FindOrCreate(string newName)
        {
            var target = Normalize(newName);
            var resident = knownResidents.FirstOrDefault(r => Normalize(r.Name) == target);
            if (resident is not null)
                return resident;

            resident = new Resident(newName.Trim());
            knownResidents.Add(resident);
            created.Add(resident);
            residents.Add(resident);
            return resident;
        }

        // ---- rooms and the month being closed now (tab 3) ----
        var setup = history.Setup;
        var roomsByName = new Dictionary<string, Room>();
        if (setup is not null)
        {
            var knownRooms = (await rooms.ListAsync(cancellationToken)).ToList();
            foreach (var parsed in setup.Rooms)
            {
                var occupantCount = setup.Occupants.Count(o => Normalize(o.Room) == Normalize(parsed.Name));
                var capacity = Math.Max(parsed.Capacity, occupantCount);
                var room = knownRooms.FirstOrDefault(r => Normalize(r.Name) == Normalize(parsed.Name));
                if (room is null)
                {
                    room = new Room(parsed.Name, new RoomScore(parsed.Score), capacity);
                    rooms.Add(room);
                }
                else
                {
                    room.ChangeScore(new RoomScore(parsed.Score));
                    if (room.Capacity < capacity)
                        room.ChangeCapacity(capacity);
                }
                roomsByName[Normalize(parsed.Name)] = room;
            }
        }

        // ---- months ----
        var skipped = new List<string>();
        int closedCount = 0, openCount = 0;
        var openMonths = history.Months.Where(m => m.Residents.Count == 0).Select(m => m.Month).ToList();

        // Tab 4 has only each one's share; what they transferred also had the kitty (and fines).
        var kitty = request.KittyPerResident ?? setup?.Kitty ?? 0m;
        var kittyFrom = ReferenceMonth.TryParse(request.KittyFrom, out var chosenFrom) ? chosenFrom : history.ExpensesRange?.First;
        var currentMonth = openMonths.Count > 0 ? openMonths.Max() : null; // tab 3 is the month being closed now

        foreach (var month in history.Months)
        {
            if (existing.Contains(month.Month))
            {
                skipped.Add(month.Month.ToString());
                continue;
            }

            var closed = month.Residents.Count > 0;
            var amounts = new Dictionary<Guid, (string Name, decimal Share)>();

            foreach (var line in month.Residents)
            {
                if (people.GetValueOrDefault(Normalize(line.Name)) is not { } resident)
                    continue; // mapped to the house: not a resident

                if (amounts.TryGetValue(resident.Id, out var already))
                    warnings.Add($"{month.Month}: {resident.Name} aparece duas vezes na aba 4; os valores foram somados.");

                amounts[resident.Id] = (resident.Name, already.Share + line.Amount);
            }

            var expenses = month.Expenses.Select(line =>
            {
                var payer = people.GetValueOrDefault(Normalize(line.Who));
                var category = categories.TryGetValue(Normalize(line.What), out var chosen) ? chosen : Categorize(line.What, rules);
                return (Line: line, Payer: payer, Category: category);
            }).ToList();

            if (!closed)
            {
                billingPeriods.Add(ImportOpenMonth(month, expenses, month.Month == currentMonth ? setup : null));
                openCount++;
                continue;
            }

            // In the spreadsheet a resident's share is before discounts; what they bought for the house is
            // discounted from what they transfer. Keeping it as a reimbursement makes the cash flow match.
            var paidOn = new DateOnly(month.Month.Year, month.Month.Month, 1).AddMonths(2).AddDays(-1); // paid during the next month
            var bought = expenses
                .Where(e => e.Payer is not null && amounts.ContainsKey(e.Payer.Id))
                .GroupBy(e => e.Payer!.Id)
                .ToDictionary(g => g.Key, g => g.Sum(e => e.Line.Amount));

            var fines = month.Fines
                .Select(f => (Resident: people.GetValueOrDefault(Normalize(f.Who)), f.Amount))
                .Where(f => f.Resident is not null && amounts.ContainsKey(f.Resident.Id))
                .GroupBy(f => f.Resident!.Id)
                .ToDictionary(g => g.Key, g => g.Sum(f => f.Amount));

            var monthKitty = kittyFrom is not null && month.Month.CompareTo(kittyFrom) >= 0 ? kitty : 0m;

            var residentsOfMonth = amounts
                .Select(a => new HistoricalResident(
                    a.Key,
                    a.Value.Name,
                    new Money(a.Value.Share),
                    new Money(bought.GetValueOrDefault(a.Key)),
                    new Money(monthKitty),
                    new Money(fines.GetValueOrDefault(a.Key))))
                .ToList();

            var historical = new HistoricalMonth(
                month.Month,
                residentsOfMonth,
                expenses.Select(e => new HistoricalExpense(e.Category, e.Line.What, new Money(e.Line.Amount), e.Payer?.Id)).ToList(),
                residentsOfMonth.Where(r => r.AmountDue.Amount != 0m)
                    .Select(r => new HistoricalPayment(r.ResidentId, r.AmountDue, paidOn, "Importado da planilha"))
                    .ToList())
            {
                Settings = new BillingSettings(
                    Percentage.FromPercent(setup?.SharedAreaPercent ?? BillingSettings.Default.SharedAreaShare.Fraction * 100m),
                    new Money(monthKitty))
            };

            billingPeriods.Add(BillingPeriod.ImportHistory(historical));
            closedCount++;
        }

        BillingPeriod ImportOpenMonth(ParsedMonth month, List<(ParsedLine Line, Resident? Payer, ExpenseCategory Category)> expenses, ParsedSetup? current)
        {
            var period = BillingPeriod.ImportHistory(new HistoricalMonth(month.Month, [], [], []));

            if (current is not null)
            {
                if (current.SharedAreaPercent is { } percent)
                    period.ChangeSettings(new BillingSettings(Percentage.FromPercent(percent), new Money(current.Kitty ?? BillingSettings.Default.KittyPerResident.Amount)));

                foreach (var occupant in current.Occupants)
                {
                    if (people.GetValueOrDefault(Normalize(occupant.Name)) is not { } resident)
                        continue;
                    if (!roomsByName.TryGetValue(Normalize(occupant.Room), out var room))
                    {
                        warnings.Add($"Aba 3: o quarto \"{occupant.Room}\" de {occupant.Name} não está na tabela de notas.");
                        continue;
                    }
                    if (period.Occupancies.Any(o => o.ResidentId == resident.Id))
                        continue;

                    resident.Reactivate();
                    period.AssignResident(resident, room);
                }
            }

            foreach (var (line, payer, category) in expenses)
            {
                var livesHere = payer is not null && period.Occupancies.Any(o => o.ResidentId == payer.Id);
                var description = payer is not null && !livesHere ? $"{line.What} ({line.Who})" : line.What;
                period.AddExpense(category, description, new Money(line.Amount), livesHere ? payer!.Id : null);
            }

            return period;
        }

        // Who is not in the current month (tab 3), or else in the latest imported month, has moved out
        var currentNames = setup?.Occupants.Select(o => o.Name)
            ?? history.Months.LastOrDefault(m => m.Residents.Count > 0)?.Residents.Select(r => r.Name)
            ?? Enumerable.Empty<string>();
        var current = currentNames.Select(n => people.GetValueOrDefault(Normalize(n))?.Id).ToHashSet();
        foreach (var resident in created.Where(r => !current.Contains(r.Id)))
            resident.Deactivate();

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new HistoryImportResultDto(closedCount, openCount, skipped, created.Select(r => r.Name).ToList(), warnings);
    }

    // ---------- helpers ----------

    private ParsedHistory Read(string fileName, Stream content)
    {
        if (!fileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
            throw new ArgumentException("Envie a planilha em .xlsx (no Google Sheets: Arquivo → Fazer download → Microsoft Excel).", nameof(fileName));

        IReadOnlyList<SpreadsheetSheet> sheets;
        try
        {
            sheets = reader.Read(content);
        }
        catch (Exception exception) when (exception is not ArgumentException)
        {
            throw new DomainException("Não consegui ler o arquivo como planilha .xlsx.", exception);
        }

        var today = timeProvider.GetLocalNow();
        var history = SpreadsheetHistoryParser.Parse(sheets, new ReferenceMonth(today.Year, today.Month));

        if (history.Months.Count == 0)
            throw new DomainException("Nenhum mês encontrado na planilha. Confira se as abas 1 e 4 estão no arquivo.");

        return history;
    }

    private async Task<List<ImportRule>> RulesAsync(CancellationToken cancellationToken) =>
        (await importRules.ListAsync(cancellationToken)).Where(r => !r.Ignore).OrderByDescending(r => r.Pattern.Length).ToList();

    private static List<(string Name, List<ReferenceMonth> Months)> NamesIn(ParsedHistory history)
    {
        var names = new Dictionary<string, (string Name, HashSet<ReferenceMonth> Months)>();

        void Add(string name, ReferenceMonth month)
        {
            var key = Normalize(name);
            if (!names.TryGetValue(key, out var entry))
                names[key] = entry = (name.Trim(), new HashSet<ReferenceMonth>());
            entry.Months.Add(month);
        }

        foreach (var month in history.Months)
        {
            foreach (var resident in month.Residents) Add(resident.Name, month.Month);
            foreach (var expense in month.Expenses) Add(expense.Who, month.Month);
        }

        // Residents of the month being closed now (tab 3) belong to the latest month
        var latest = history.Months.Count > 0 ? history.Months[^1].Month : null;
        if (latest is not null)
        {
            foreach (var occupant in history.Setup?.Occupants ?? Array.Empty<ParsedOccupant>())
                Add(occupant.Name, latest);
        }

        return names.Values.Select(n => (n.Name, n.Months.OrderBy(m => m).ToList())).ToList();
    }

    private static Resident? FindResident(IEnumerable<Resident> known, string name)
    {
        var key = Normalize(name);
        return known.FirstOrDefault(r => Normalize(r.Name) == key || (r.StatementName is { } s && Normalize(s) == key));
    }

    /// <summary>Import rules first (the person's own, e.g. a housekeeper's name → Housekeeping), then common words.</summary>
    internal static ExpenseCategory Categorize(string description, IReadOnlyList<ImportRule> rules)
    {
        if (rules.FirstOrDefault(r => r.Matches(description)) is { } rule)
            return rule.Category;

        var text = Normalize(description);
        foreach (var (words, category) in Keywords)
        {
            if (words.Any(w => text.Contains(w, StringComparison.Ordinal)))
                return category;
        }

        return ExpenseCategory.Other;
    }

    private static readonly (string[] Words, ExpenseCategory Category)[] Keywords =
    [
        (["ALUGUEL"], ExpenseCategory.Rent),
        (["LUZ", "ENERGIA"], ExpenseCategory.Electricity),
        (["AGUA", "SANEAMENTO"], ExpenseCategory.Water),
        (["INTERNET", "VIVO", "WIFI", "ROTEADOR"], ExpenseCategory.Internet),
        (["GAS"], ExpenseCategory.Gas),
        (["FAXINA", "DIARISTA", "LIMPEZA"], ExpenseCategory.Housekeeping),
        (["GUARDA", "SEGURANCA"], ExpenseCategory.Security),
        (["RACAO", "VETERINARI", "PET"], ExpenseCategory.Pet),
        (["GAMEPASS", "NETFLIX", "SPOTIFY", "ASSINATURA", "STREAMING"], ExpenseCategory.Subscription),
        (["COMPRA", "MERCADO", "FEIRA", "PADARIA"], ExpenseCategory.Groceries),
        (["CONSERTO", "MANUTENCAO", "LAMPADA", "RESISTENCIA", "DISJUNTOR", "CADEADO", "VIDRACEIRO", "ENCANADOR", "TORNEIRA", "CABO"], ExpenseCategory.Maintenance),
    ];

    private static string Normalize(string text) => ImportRule.Normalize(text);
}
