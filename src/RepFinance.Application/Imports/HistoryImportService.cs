using RepFinance.Domain.Entities;
using RepFinance.Domain.Enums;
using RepFinance.Domain.Exceptions;
using RepFinance.Domain.Repositories;
using RepFinance.Domain.SeedWork;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Application.Imports;

/// <summary>
/// Brings the spreadsheet into the system in two steps: preview (nothing saved, shows names and categories to check)
/// and import (one transaction). Months that already exist here are never touched.
///
/// Each past month becomes a closed month that adds up exactly like tab 2: its expenses are the totals of each kind
/// of bill ("Gasto Total"), and what the residents paid adds up to "Arrecadado". Each one's part comes from tab 4;
/// the difference to "Arrecadado" (mostly the kitty) is split equally. The month being closed now comes open, with
/// its itemized expenses (last block of tab 1) and the rooms and residents of tab 3, ready to publish.
///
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
        var warnings = history.Warnings.ToList();
        var existing = (await billingPeriods.ListAsync(cancellationToken)).Select(p => p.ReferenceMonth).ToHashSet();
        var knownResidents = await residents.ListAsync(onlyActive: false, cancellationToken);
        var knownRooms = await rooms.ListAsync(cancellationToken);
        var rules = await RulesAsync(cancellationToken);
        var current = CurrentMonth(history);
        var setup = history.Setup;

        var months = history.Months
            .Select(m => new ImportMonthDto(
                m.Month.ToString(),
                m == current && setup is not null ? setup.Occupants.Count : m.Residents.Count,
                m.Collected ?? 0m,
                m == current ? ExpensesOfCurrent(m, history, warnings).Count : m.Expenses.Count,
                m.TotalExpenses,
                existing.Contains(m.Month) ? "Exists" : m.Collected is null ? "Open" : "Closed"))
            .ToList();

        var names = NamesIn(history, current)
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
            .SelectMany(m => m == current ? ExpensesOfCurrent(m, history, new List<string>()) : m.Expenses)
            .GroupBy(e => Normalize(e.What))
            .Select(g => new ImportDescriptionDto(g.First().What, g.Count(), g.Sum(e => e.Amount), Categorize(g.First().What, rules).ToString()))
            .OrderByDescending(d => d.Count)
            .ToList();

        var roomDtos = (setup?.Rooms ?? Array.Empty<ParsedRoom>())
            .Select(r => new ImportRoomDto(
                r.Name,
                r.Score,
                Math.Max(r.Capacity, setup!.Occupants.Count(o => Normalize(o.Room) == Normalize(r.Name))),
                setup.Occupants.Where(o => Normalize(o.Room) == Normalize(r.Name)).Select(o => o.Name).ToList(),
                knownRooms.Any(k => Normalize(k.Name) == Normalize(r.Name))))
            .ToList();

        return new HistoryImportPreviewDto(
            history.PaymentsRange?.First.ToString(), history.PaymentsRange?.Last.ToString(),
            history.MonthsRange?.First.ToString(), history.MonthsRange?.Last.ToString(),
            months, names, descriptions, warnings)
        {
            Rooms = roomDtos,
            SharedAreaPercent = setup?.SharedAreaPercent,
            KittyPerResident = setup?.Kitty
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
        var current = CurrentMonth(history);
        var setup = history.Setup;

        var mappings = (request.Names ?? Array.Empty<ImportNameMapping>()).ToDictionary(m => Normalize(m.Name), m => m);
        var categories = (request.Categories ?? Array.Empty<ImportCategoryMapping>()).ToDictionary(c => Normalize(c.Description), c => c.Category);
        ExpenseCategory CategoryOf(string what) => categories.TryGetValue(Normalize(what), out var chosen) ? chosen : Categorize(what, rules);

        // ---- who is who ----
        var created = new List<Resident>();
        var people = new Dictionary<string, Resident?>(); // normalized spreadsheet name → resident (null = the house)

        foreach (var (name, _) in NamesIn(history, current))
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

        // ---- rooms (tab 3) ----
        var roomsByName = new Dictionary<string, Room>();
        if (setup is not null)
        {
            var knownRooms = (await rooms.ListAsync(cancellationToken)).ToList();
            foreach (var parsed in setup.Rooms)
            {
                var capacity = Math.Max(parsed.Capacity, setup.Occupants.Count(o => Normalize(o.Room) == Normalize(parsed.Name)));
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
        Dictionary<Guid, (string Name, decimal Share)>? previous = null;

        foreach (var month in history.Months)
        {
            var shares = SharesOf(month);
            if (month.Collected is not null && shares.Count > 0)
                previous = shares;

            if (existing.Contains(month.Month))
            {
                skipped.Add(month.Month.ToString());
                continue;
            }

            if (month.Collected is not { } collected)
            {
                billingPeriods.Add(ImportOpenMonth(month));
                openCount++;
                continue;
            }

            if (shares.Count == 0)
            {
                if (previous is null)
                {
                    warnings.Add($"{month.Month}: sem moradores na aba 4 nem mês anterior para comparar; ficou de fora.");
                    continue;
                }

                // Tab 4 has no column for this month: same people as the month before, in the same proportions
                warnings.Add($"{month.Month}: a aba 4 não tem valores; o arrecadado foi dividido como no mês anterior.");
                var weight = previous.Values.Sum(v => v.Share);
                shares = previous.ToDictionary(p => p.Key, p => (p.Value.Name, Math.Round(collected * p.Value.Share / weight, 2)));
            }

            billingPeriods.Add(BillingPeriod.ImportHistory(ClosedMonth(month, collected, shares)));
            closedCount++;
        }

        Dictionary<Guid, (string Name, decimal Share)> SharesOf(ParsedMonth month)
        {
            var result = new Dictionary<Guid, (string Name, decimal Share)>();
            foreach (var line in month.Residents)
            {
                if (people.GetValueOrDefault(Normalize(line.Name)) is not { } resident)
                    continue;

                if (result.TryGetValue(resident.Id, out var already))
                    warnings.Add($"{month.Month}: {resident.Name} aparece duas vezes na aba 4; os valores foram somados.");

                result[resident.Id] = (resident.Name, already.Share + line.Amount);
            }
            return result;
        }

        HistoricalMonth ClosedMonth(ParsedMonth month, decimal collected, Dictionary<Guid, (string Name, decimal Share)> shares)
        {
            // What was collected beyond the shares (the kitty, mostly) is split equally; below them, it is a discount
            var extras = SplitEqually(collected - shares.Values.Sum(s => s.Share), shares.Count);
            var paidOn = new DateOnly(month.Month.Year, month.Month.Month, 1).AddMonths(2).AddDays(-1); // paid during the next month

            var monthResidents = shares.Select((s, i) => new HistoricalResident(
                    s.Key,
                    s.Value.Name,
                    new Money(s.Value.Share),
                    new Money(Math.Max(extras[i], 0m)),
                    new Money(Math.Max(-extras[i], 0m))))
                .ToList();

            var kitty = shares.Count == 0 ? 0m : Math.Max(0m, Math.Round(extras.Average(), 2));

            return new HistoricalMonth(
                month.Month,
                monthResidents,
                month.Expenses.Select(e => new HistoricalExpense(CategoryOf(e.What), e.What, new Money(e.Amount), null)).ToList(),
                monthResidents.Where(p => p.AmountDue.Amount != 0m)
                    .Select(p => new HistoricalPayment(p.ResidentId, p.AmountDue, paidOn, "Importado da planilha"))
                    .ToList())
            {
                Settings = new BillingSettings(
                    Percentage.FromPercent(setup?.SharedAreaPercent ?? BillingSettings.Default.SharedAreaShare.Fraction * 100m),
                    new Money(kitty))
            };
        }

        BillingPeriod ImportOpenMonth(ParsedMonth month)
        {
            var period = BillingPeriod.ImportHistory(new HistoricalMonth(month.Month, [], [], []));
            var isCurrent = month == current && setup is not null;

            if (isCurrent)
            {
                if (setup!.SharedAreaPercent is { } percent)
                    period.ChangeSettings(new BillingSettings(Percentage.FromPercent(percent), new Money(setup.Kitty ?? BillingSettings.Default.KittyPerResident.Amount)));

                foreach (var occupant in setup.Occupants)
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

            var lines = month == current ? ExpensesOfCurrent(month, history, warnings) : month.Expenses;
            foreach (var line in lines)
            {
                var payer = people.GetValueOrDefault(Normalize(line.Who));
                var livesHere = payer is not null && period.Occupancies.Any(o => o.ResidentId == payer.Id);
                var description = payer is not null && !livesHere ? $"{line.What} ({line.Who})" : line.What;
                period.AddExpense(CategoryOf(line.What), description, new Money(line.Amount), livesHere ? payer!.Id : null);
            }

            return period;
        }

        // Who is not in the current month (tab 3), or else in the latest closed month, has moved out
        var currentNames = setup?.Occupants.Select(o => o.Name)
            ?? history.Months.LastOrDefault(m => m.Residents.Count > 0)?.Residents.Select(r => r.Name)
            ?? Enumerable.Empty<string>();
        var living = currentNames.Select(n => people.GetValueOrDefault(Normalize(n))?.Id).ToHashSet();
        foreach (var resident in created.Where(r => !living.Contains(r.Id)))
            resident.Deactivate();

        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new HistoryImportResultDto(closedCount, openCount, skipped, created.Select(r => r.Name).ToList(), warnings);
    }

    // ---------- helpers ----------

    /// <summary>The month being closed now: the last month of tab 2 without "Arrecadado".</summary>
    private static ParsedMonth? CurrentMonth(ParsedHistory history) =>
        history.Months.LastOrDefault() is { Collected: null } last ? last : null;

    /// <summary>
    /// Itemized expenses of the month being closed (last block of tab 1, with who paid each one) when they add up to
    /// the month's total in tab 2; otherwise the totals of tab 2.
    /// </summary>
    private static IReadOnlyList<ParsedLine> ExpensesOfCurrent(ParsedMonth month, ParsedHistory history, List<string> warnings)
    {
        var block = history.CurrentBlock;
        if (block is not null && block.Lines.Count > 0 && Math.Abs(block.Total - month.TotalExpenses) <= 1m)
            return block.Lines;

        if (block is not null)
            warnings.Add($"Aba 1: o último bloco (\"{block.Label}\", {block.Total:N2}) não soma o gasto de {month.Month} na aba 2 ({month.TotalExpenses:N2}); usei os totais da aba 2.");

        return month.Expenses;
    }

    /// <summary>Splits an amount in cents as equally as possible (the first ones get the leftover cents).</summary>
    private static decimal[] SplitEqually(decimal amount, int parts)
    {
        if (parts == 0)
            return [];

        var cents = (long)Math.Round(amount * 100m);
        var each = cents / parts;
        var left = cents % parts;
        return Enumerable.Range(0, parts).Select(i => (each + (i < Math.Abs(left) ? Math.Sign(left) : 0)) / 100m).ToArray();
    }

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
            throw new DomainException("Nenhum mês encontrado na planilha. Confira se a aba \"2. Contas do Mês\" está no arquivo.");

        return history;
    }

    private async Task<List<ImportRule>> RulesAsync(CancellationToken cancellationToken) =>
        (await importRules.ListAsync(cancellationToken)).Where(r => !r.Ignore).OrderByDescending(r => r.Pattern.Length).ToList();

    /// <summary>People in tab 4, in tab 3 and among the payers of the current month (tab 1).</summary>
    private static List<(string Name, List<ReferenceMonth> Months)> NamesIn(ParsedHistory history, ParsedMonth? current)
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
        }

        if (current is not null)
        {
            foreach (var occupant in history.Setup?.Occupants ?? Array.Empty<ParsedOccupant>())
                Add(occupant.Name, current.Month);
            foreach (var line in ExpensesOfCurrent(current, history, new List<string>()))
                Add(line.Who, current.Month);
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

        var text = $" {Normalize(description)} ";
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
        (["INTERNET", "VIVO", "WIFI", "ROTEADOR", " NET ", " TV "], ExpenseCategory.Internet),
        (["GAS"], ExpenseCategory.Gas),
        (["FAXINA", "DIARISTA", "LIMPEZA"], ExpenseCategory.Housekeeping),
        (["GUARDA", "SEGURANCA"], ExpenseCategory.Security),
        (["RACAO", "VETERINARI", "PET", "CACHORR", "BANHO E TOSA"], ExpenseCategory.Pet),
        (["GAMEPASS", "NETFLIX", "SPOTIFY", "ASSINATURA", "STREAMING"], ExpenseCategory.Subscription),
        (["COMPRA", "MERCADO", "FEIRA", "PADARIA"], ExpenseCategory.Groceries),
        (["CONSERTO", "MANUTENCAO", "LAMPADA", "RESISTENCIA", "DISJUNTOR", "CADEADO", "VIDRACEIRO", "ENCANADOR", "TORNEIRA", "CABO"], ExpenseCategory.Maintenance),
    ];

    private static string Normalize(string text) => ImportRule.Normalize(text);
}
