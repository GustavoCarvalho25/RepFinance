using System.Globalization;
using System.Text;
using RepFinance.Application.Exports;
using RepFinance.Domain.Entities;
using RepFinance.Domain.Enums;
using RepFinance.Domain.Repositories;
using RepFinance.Domain.SeedWork;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Application.Imports;

public sealed record TemplateMonthDto(string Month, int Residents, decimal Expenses, decimal Charged, decimal Paid, bool AlreadyExists, bool WillBeOpen);

public sealed record TemplateResidentDto(string Name, bool AlreadyExists);

public sealed record TemplatePreviewDto(
    IReadOnlyList<TemplateMonthDto> Months, IReadOnlyList<TemplateResidentDto> Residents, int Rooms, IReadOnlyList<string> Warnings);

public sealed record TemplateImportResultDto(
    int ImportedMonths, IReadOnlyList<string> SkippedMonths, IReadOnlyList<string> CreatedResidents, int Rooms, IReadOnlyList<string> Warnings);

/// <summary>
/// The RepFin import template: any house fills in a plain Excel file (residents, rooms, expenses and what each one
/// was charged and paid per month) and brings its history in. Columns are found by their title, so their order does
/// not matter; the "Instruções" sheet explains each one.
/// </summary>
public sealed class TemplateImportService(
    ISpreadsheetReader reader,
    ISpreadsheetWriter writer,
    IBillingPeriodRepository billingPeriods,
    IResidentRepository residents,
    IRoomRepository rooms,
    IUnitOfWork unitOfWork)
{
    private const string ResidentsSheet = "Moradores";
    private const string RoomsSheet = "Quartos";
    private const string ExpensesSheet = "Despesas";
    private const string ChargesSheet = "Cobranças";

    /// <summary>Category names accepted in the "Categoria" column (the same the screens show).</summary>
    private static readonly Dictionary<string, ExpenseCategory> Categories = new()
    {
        ["ALUGUEL"] = ExpenseCategory.Rent,
        ["INTERNET"] = ExpenseCategory.Internet,
        ["LUZ"] = ExpenseCategory.Electricity,
        ["ENERGIA"] = ExpenseCategory.Electricity,
        ["AGUA"] = ExpenseCategory.Water,
        ["FAXINA"] = ExpenseCategory.Housekeeping,
        ["GUARDINHA"] = ExpenseCategory.Security,
        ["SEGURANCA"] = ExpenseCategory.Security,
        ["PET"] = ExpenseCategory.Pet,
        ["COMPRAS"] = ExpenseCategory.Groceries,
        ["MERCADO"] = ExpenseCategory.Groceries,
        ["ASSINATURAS"] = ExpenseCategory.Subscription,
        ["ASSINATURA"] = ExpenseCategory.Subscription,
        ["GAS"] = ExpenseCategory.Gas,
        ["MANUTENCAO"] = ExpenseCategory.Maintenance,
        ["OUTROS"] = ExpenseCategory.Other,
    };

    // ---------- the empty template ----------

    public SpreadsheetExportFile Template()
    {
        ExportCell H(string text) => ExportCell.Of(text, ExportCellStyle.Header);
        ExportCell T(string text) => ExportCell.Of(text);
        IReadOnlyList<ExportCell> Line(params string[] texts) => texts.Select(T).ToList();

        var instructions = new List<IReadOnlyList<ExportCell>>
        {
            new[] { H("Como preencher o modelo de importação do RepFin") },
            Line(""),
            Line("Preencha as abas Moradores, Quartos, Despesas e Cobranças, a partir da linha 2 (a linha 1 são os títulos)."),
            Line("A ordem das colunas pode mudar; os títulos não. Linhas vazias são ignoradas."),
            Line("Meses que já existem na casa não são importados de novo. Antes de gravar, o RepFin mostra uma prévia."),
            Line(""),
            new[] { H("Formatos") },
            Line("Mês", "2026-01 ou 01/2026"),
            Line("Valores", "1234,56 ou 1.234,56 (com ou sem R$)"),
            Line("Datas", "31/01/2026"),
            Line("Categorias", "Aluguel, Internet, Luz, Água, Faxina, Guardinha, Pet, Compras, Assinaturas, Gás, Manutenção, Outros"),
            Line(""),
            new[] { H("Moradores") },
            Line("Nome", "Obrigatório. Como a pessoa é chamada na casa (o mesmo nome nas outras abas)."),
            Line("Nome no extrato", "Opcional. Como o nome aparece no Pix do banco, para reconhecer pagamentos."),
            Line(""),
            new[] { H("Quartos (opcional)") },
            Line("Quarto, Nota, Vagas", "Só para quem divide o aluguel pela nota do quarto (0 a 10). Vagas = quantas pessoas cabem."),
            Line(""),
            new[] { H("Despesas") },
            Line("Mês", "Mês das despesas (em dezembro você fecha novembro: use 2026-11)."),
            Line("Descrição", "Ex.: Conta de luz, Aluguel, Mercado."),
            Line("Categoria", "Uma da lista acima."),
            Line("Valor", "Quanto foi gasto."),
            Line("Quem pagou", "Vazio = a conta da casa pagou. Nome de um morador = ele pagou do bolso (adiantamento)."),
            Line(""),
            new[] { H("Cobranças") },
            Line("Mês", "O mesmo mês das despesas."),
            Line("Morador", "Nome como na aba Moradores."),
            Line("Valor cobrado", "Quanto essa pessoa devia no mês."),
            Line("Valor pago", "Quanto ela pagou (vazio = não pagou)."),
            Line("Data do pagamento", "Opcional. Sem data, conta o último dia do mês."),
            Line(""),
            Line("Um mês com despesas mas sem cobranças só entra se for o último: ele fica aberto para você fechar no RepFin."),
        };

        var sheets = new List<ExportSheet>
        {
            new("Instruções", instructions, [28, 100]),
            new(ResidentsSheet, [new[] { H("Nome"), H("Nome no extrato") }], [24, 28]),
            new(RoomsSheet, [new[] { H("Quarto"), H("Nota"), H("Vagas") }], [20, 10, 10]),
            new(ExpensesSheet, [new[] { H("Mês"), H("Descrição"), H("Categoria"), H("Valor"), H("Quem pagou") }], [10, 30, 16, 14, 20]),
            new(ChargesSheet, [new[] { H("Mês"), H("Morador"), H("Valor cobrado"), H("Valor pago"), H("Data do pagamento") }], [10, 24, 16, 14, 18]),
        };

        return new SpreadsheetExportFile("repfin-modelo-de-importacao.xlsx", writer.Write(sheets));
    }

    // ---------- reading a filled template ----------

    private sealed record Row(int Line, Dictionary<string, SpreadsheetCell> Cells)
    {
        public SpreadsheetCell this[string title] => Cells.GetValueOrDefault(title, SpreadsheetCell.Empty);
    }

    private sealed record ExpenseLine(int Line, ReferenceMonth Month, string Description, ExpenseCategory Category, decimal Amount, string? PaidBy);

    private sealed record ChargeLine(int Line, ReferenceMonth Month, string Resident, decimal Charged, decimal Paid, DateOnly? PaidOn);

    private sealed record Parsed(
        List<(string Name, string? StatementName)> Residents,
        List<(string Name, decimal Score, int Capacity)> Rooms,
        List<ExpenseLine> Expenses,
        List<ChargeLine> Charges,
        List<string> Warnings)
    {
        public IEnumerable<string> AllNames =>
            Residents.Select(r => r.Name).Concat(Charges.Select(c => c.Resident)).Concat(Expenses.Where(e => e.PaidBy != null).Select(e => e.PaidBy!))
                .GroupBy(Key).Select(g => g.First());
    }

    private Parsed Parse(Stream content)
    {
        var sheets = reader.Read(content);
        var warnings = new List<string>();

        if (Sheet(sheets, ExpensesSheet) is null && Sheet(sheets, ChargesSheet) is null)
            throw new ArgumentException("Esta planilha não é o modelo do RepFin: faltam as abas Despesas e Cobranças. Baixe o modelo e preencha nele.");

        var residentRows = Rows(Sheet(sheets, ResidentsSheet));
        var residentList = residentRows
            .Select(r => (Name: r["NOME"].Text.Trim(), StatementName: NullIfEmpty(r["NOME NO EXTRATO"].Text)))
            .Where(r => r.Name.Length > 0)
            .ToList();

        var roomList = new List<(string, decimal, int)>();
        foreach (var r in Rows(Sheet(sheets, RoomsSheet)))
        {
            var name = r["QUARTO"].Text.Trim();
            if (name.Length == 0) continue;
            var score = Amount(r["NOTA"]);
            if (score is null or < 0 or > 10) { warnings.Add($"Quartos, linha {r.Line}: nota inválida (use de 0 a 10)."); continue; }
            var capacity = (int)(Amount(r["VAGAS"]) ?? 1);
            roomList.Add((name, score.Value, Math.Max(1, capacity)));
        }

        var expenses = new List<ExpenseLine>();
        foreach (var r in Rows(Sheet(sheets, ExpensesSheet)))
        {
            var description = r["DESCRICAO"].Text.Trim();
            if (description.Length == 0 && r["VALOR"].IsEmpty) continue;

            var month = Month(r["MES"]);
            var amount = Amount(r["VALOR"]);
            var categoryText = Key(r["CATEGORIA"].Text);
            if (month is null) { warnings.Add($"Despesas, linha {r.Line}: mês inválido."); continue; }
            if (amount is null or <= 0) { warnings.Add($"Despesas, linha {r.Line}: valor inválido."); continue; }
            if (!Categories.TryGetValue(categoryText, out var category))
            {
                if (categoryText.Length > 0) warnings.Add($"Despesas, linha {r.Line}: categoria \"{r["CATEGORIA"].Text}\" desconhecida, entrou como Outros.");
                category = ExpenseCategory.Other;
            }

            expenses.Add(new ExpenseLine(r.Line, month, description.Length == 0 ? "Despesa" : description, category, Math.Round(amount.Value, 2),
                NullIfEmpty(r["QUEM PAGOU"].Text)));
        }

        var charges = new List<ChargeLine>();
        foreach (var r in Rows(Sheet(sheets, ChargesSheet)))
        {
            var resident = r["MORADOR"].Text.Trim();
            if (resident.Length == 0) continue;

            var month = Month(r["MES"]);
            var charged = Amount(r["VALOR COBRADO"]);
            if (month is null) { warnings.Add($"Cobranças, linha {r.Line}: mês inválido."); continue; }
            if (charged is null) { warnings.Add($"Cobranças, linha {r.Line}: valor cobrado inválido."); continue; }

            charges.Add(new ChargeLine(r.Line, month, resident, Math.Round(charged.Value, 2), Math.Round(Amount(r["VALOR PAGO"]) ?? 0m, 2), Date(r["DATA DO PAGAMENTO"])));
        }

        foreach (var duplicated in charges.GroupBy(c => (c.Month, Key(c.Resident))).Where(g => g.Count() > 1))
            warnings.Add($"Cobranças: {duplicated.First().Resident} aparece {duplicated.Count()} vezes em {duplicated.Key.Month}; os valores foram somados.");

        return new Parsed(residentList, roomList, expenses, charges, warnings);
    }

    // ---------- preview and import ----------

    public async Task<TemplatePreviewDto> PreviewAsync(Stream content, CancellationToken cancellationToken = default)
    {
        var parsed = Parse(content);
        var known = (await residents.ListAsync(false, cancellationToken)).Select(r => Key(r.Name)).ToHashSet();
        var plan = await PlanAsync(parsed, cancellationToken);

        return new TemplatePreviewDto(
            plan.Select(m => new TemplateMonthDto(m.Month.ToString(), m.Charges.Select(c => Key(c.Resident)).Distinct().Count(),
                m.Expenses.Sum(e => e.Amount), m.Charges.Sum(c => c.Charged), m.Charges.Sum(c => c.Paid), m.Exists, m.Open)).ToList(),
            parsed.AllNames.Select(n => new TemplateResidentDto(n, known.Contains(Key(n)))).OrderBy(n => n.Name, StringComparer.CurrentCulture).ToList(),
            parsed.Rooms.Count,
            parsed.Warnings.Concat(plan.Where(m => m.Skip is not null).Select(m => m.Skip!)).ToList());
    }

    public async Task<TemplateImportResultDto> ImportAsync(Stream content, CancellationToken cancellationToken = default)
    {
        var parsed = Parse(content);
        var plan = await PlanAsync(parsed, cancellationToken);
        var warnings = new List<string>(parsed.Warnings);

        // Residents: matched by name (no accents, any case); the new ones are created
        var byName = (await residents.ListAsync(false, cancellationToken)).ToDictionary(r => Key(r.Name));
        var created = new List<string>();
        foreach (var name in parsed.AllNames)
        {
            if (byName.ContainsKey(Key(name))) continue;
            var resident = new Resident(name);
            residents.Add(resident);
            byName[Key(name)] = resident;
            created.Add(name);
        }
        foreach (var (name, statementName) in parsed.Residents.Where(r => r.StatementName is not null))
            byName[Key(name)].SetStatementName(statementName);

        // Rooms: created, or their score and capacity updated
        var existingRooms = (await rooms.ListAsync(cancellationToken)).ToDictionary(r => Key(r.Name));
        foreach (var (name, score, capacity) in parsed.Rooms)
        {
            if (existingRooms.TryGetValue(Key(name), out var room))
            {
                room.ChangeScore(new RoomScore(score));
                room.ChangeCapacity(capacity);
            }
            else
            {
                rooms.Add(new Room(name, new RoomScore(score), capacity));
            }
        }

        var imported = 0;
        foreach (var month in plan.Where(m => !m.Exists && m.Skip is null))
        {
            var lastDay = new DateOnly(month.Month.Year, month.Month.Month, 1).AddMonths(1).AddDays(-1);
            var charges = month.Charges
                .GroupBy(c => Key(c.Resident))
                .Select(g => (Resident: byName[g.Key], Charged: g.Sum(c => c.Charged), Paid: g.Sum(c => c.Paid), PaidOn: g.Max(c => c.PaidOn) ?? lastDay))
                .ToList();

            var history = new HistoricalMonth(
                month.Month,
                charges.Select(c => new HistoricalResident(c.Resident.Id, c.Resident.Name, new Money(c.Charged), Money.Zero, Money.Zero)).ToList(),
                month.Expenses.Select(e => new HistoricalExpense(e.Category, e.Description, new Money(e.Amount),
                    e.PaidBy is { } payer && byName.TryGetValue(Key(payer), out var who) ? who.Id : null)).ToList(),
                charges.Where(c => c.Paid != 0).Select(c => new HistoricalPayment(c.Resident.Id, new Money(c.Paid), c.PaidOn, "Importado do modelo")).ToList())
            {
                Settings = new BillingSettings(Percentage.FromPercent(50m), Money.Zero)
            };

            billingPeriods.Add(BillingPeriod.ImportHistory(history));
            imported++;
        }

        warnings.AddRange(plan.Where(m => m.Skip is not null).Select(m => m.Skip!));
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return new TemplateImportResultDto(
            imported,
            plan.Where(m => m.Exists).Select(m => m.Month.ToString()).ToList(),
            created,
            parsed.Rooms.Count,
            warnings);
    }

    private sealed record MonthPlan(ReferenceMonth Month, List<ExpenseLine> Expenses, List<ChargeLine> Charges, bool Exists, bool Open, string? Skip);

    /// <summary>Which months go in: new ones with charges (closed); without charges, only the latest (open).</summary>
    private async Task<List<MonthPlan>> PlanAsync(Parsed parsed, CancellationToken cancellationToken)
    {
        var existing = (await billingPeriods.ListAsync(cancellationToken)).Select(p => p.ReferenceMonth).ToHashSet();
        var months = parsed.Expenses.Select(e => e.Month).Concat(parsed.Charges.Select(c => c.Month)).Distinct().OrderBy(m => m).ToList();
        var latestWithCharges = parsed.Charges.Select(c => c.Month).DefaultIfEmpty().Max();
        var latest = months.LastOrDefault();

        return months.Select(month =>
            {
                var expenses = parsed.Expenses.Where(e => e.Month == month).ToList();
                var charges = parsed.Charges.Where(c => c.Month == month).ToList();
                var exists = existing.Contains(month);
                var open = charges.Count == 0;
                string? skip = null;
                if (!exists && open && (month != latest || (latestWithCharges is not null && month.CompareTo(latestWithCharges) < 0)))
                    skip = $"{month}: tem despesas mas nenhuma cobrança, e não é o último mês. Não foi importado.";
                return new MonthPlan(month, expenses, charges, exists, open && skip is null, skip);
            })
            .ToList();
    }

    // ---------- cell helpers ----------

    private static SpreadsheetSheet? Sheet(IReadOnlyList<SpreadsheetSheet> sheets, string name) =>
        sheets.FirstOrDefault(s => Key(s.Name) == Key(name));

    /// <summary>Rows below the title row, with each cell under its column title (no accents, upper case).</summary>
    private static List<Row> Rows(SpreadsheetSheet? sheet)
    {
        if (sheet is null || sheet.Rows.Count == 0) return [];
        var titles = sheet.Rows[0].Select(c => Key(c.Text)).ToList();
        return sheet.Rows.Skip(1)
            .Select((cells, index) => new Row(index + 2, titles
                .Select((title, column) => (title, cell: column < cells.Count ? cells[column] : SpreadsheetCell.Empty))
                .Where(x => x.title.Length > 0)
                .GroupBy(x => x.title)
                .ToDictionary(g => g.Key, g => g.First().cell)))
            .Where(r => r.Cells.Values.Any(c => !c.IsEmpty))
            .ToList();
    }

    private static string Key(string text)
    {
        var normalized = text.Trim().ToUpperInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder();
        foreach (var ch in normalized)
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark) builder.Append(ch);
        return string.Join(' ', builder.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries));
    }

    private static string? NullIfEmpty(string text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

    /// <summary>"1.234,56", "R$ 50", "50.5" or a number cell.</summary>
    private static decimal? Amount(SpreadsheetCell cell)
    {
        if (cell.Number is { } number) return number;
        var text = cell.Text.Replace("R$", "").Replace(" ", "").Trim();
        if (text.Length == 0) return null;
        if (text.Contains(',')) text = text.Replace(".", "").Replace(',', '.');
        return decimal.TryParse(text, NumberStyles.Number, CultureInfo.InvariantCulture, out var value) ? value : null;
    }

    /// <summary>"2026-01", "01/2026", or an Excel date (Excel turns 2026-01 into a date by itself).</summary>
    private static ReferenceMonth? Month(SpreadsheetCell cell)
    {
        if (cell.Number is { } serial && serial > 20000)
        {
            var date = DateTime.FromOADate((double)serial);
            return new ReferenceMonth(date.Year, date.Month);
        }

        var text = cell.Text.Trim();
        if (ReferenceMonth.TryParse(text, out var parsed)) return parsed;
        var parts = text.Split('/', '-');
        if (parts.Length == 2 && int.TryParse(parts[0], out var m) && int.TryParse(parts[1], out var y) && m is >= 1 and <= 12)
            return new ReferenceMonth(y < 100 ? 2000 + y : y, m);
        if (parts.Length == 3 && DateTime.TryParseExact(text, "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var full))
            return new ReferenceMonth(full.Year, full.Month);
        return null;
    }

    private static DateOnly? Date(SpreadsheetCell cell)
    {
        if (cell.Number is { } serial && serial > 20000) return DateOnly.FromDateTime(DateTime.FromOADate((double)serial));
        return DateOnly.TryParseExact(cell.Text.Trim(), "dd/MM/yyyy", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;
    }
}
