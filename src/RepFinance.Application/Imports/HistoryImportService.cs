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

        return new HistoryImportPreviewDto(
            history.PaymentsRange?.First.ToString(), history.PaymentsRange?.Last.ToString(),
            history.ExpensesRange?.First.ToString(), history.ExpensesRange?.Last.ToString(),
            months, names, descriptions, history.Warnings);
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

        // ---- months ----
        var skipped = new List<string>();
        int closedCount = 0, openCount = 0;

        foreach (var month in history.Months)
        {
            if (existing.Contains(month.Month))
            {
                skipped.Add(month.Month.ToString());
                continue;
            }

            var closed = month.Residents.Count > 0;
            var amounts = new Dictionary<Guid, (string Name, decimal Amount)>();

            foreach (var line in month.Residents)
            {
                if (people.GetValueOrDefault(Normalize(line.Name)) is not { } resident)
                    continue; // mapped to the house: not a resident

                if (amounts.TryGetValue(resident.Id, out var already))
                    warnings.Add($"{month.Month}: {resident.Name} aparece duas vezes na aba 4; os valores foram somados.");

                amounts[resident.Id] = (resident.Name, already.Amount + line.Amount);
            }

            var paidOn = new DateOnly(month.Month.Year, month.Month.Month, 1).AddMonths(2).AddDays(-1); // paid during the next month

            var expenses = month.Expenses.Select(line =>
            {
                var payer = people.GetValueOrDefault(Normalize(line.Who));
                var description = !closed && payer is not null ? $"{line.What} ({line.Who})" : line.What;
                var category = categories.TryGetValue(Normalize(line.What), out var chosen) ? chosen : Categorize(line.What, rules);
                return new HistoricalExpense(category, description, new Money(line.Amount), payer?.Id);
            }).ToList();

            var historical = new HistoricalMonth(
                month.Month,
                amounts.Select(a => new HistoricalResident(a.Key, a.Value.Name, new Money(a.Value.Amount))).ToList(),
                expenses,
                amounts.Where(a => a.Value.Amount != 0m)
                    .Select(a => new HistoricalPayment(a.Key, new Money(a.Value.Amount), paidOn, "Importado da planilha"))
                    .ToList());

            billingPeriods.Add(BillingPeriod.ImportHistory(historical));
            if (closed) closedCount++; else openCount++;
        }

        // New residents who are not in the latest imported month have moved out already
        var latest = history.Months.LastOrDefault(m => m.Residents.Count > 0);
        var current = latest?.Residents.Select(r => people.GetValueOrDefault(Normalize(r.Name))?.Id).ToHashSet() ?? new HashSet<Guid?>();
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
