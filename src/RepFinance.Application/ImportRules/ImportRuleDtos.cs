using RepFinance.Domain.Entities;
using RepFinance.Domain.Enums;

namespace RepFinance.Application.ImportRules;

public sealed record ImportRuleDto(Guid Id, string Pattern, string Category, string? Description)
{
    public static ImportRuleDto From(ImportRule rule) => new(rule.Id, rule.Pattern, rule.Category.ToString(), rule.Description);
}

/// <param name="Pattern">Text searched in the statement line, e.g. "CPFL" or "SANEAMENTO".</param>
/// <param name="Description">Optional description used for the expense, e.g. "Luz".</param>
public sealed record SaveImportRuleRequest(string Pattern, ExpenseCategory Category, string? Description = null);
