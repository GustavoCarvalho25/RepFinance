using RepFinance.Domain.Entities;
using RepFinance.Domain.Enums;

namespace RepFinance.Application.ImportRules;

public sealed record ImportRuleDto(Guid Id, string Pattern, string Category, string? Description, bool Ignore)
{
    public static ImportRuleDto From(ImportRule rule) =>
        new(rule.Id, rule.Pattern, rule.Category.ToString(), rule.Description, rule.Ignore);
}

/// <param name="Pattern">Text searched in the statement line, e.g. "CPFL" or "SANEAMENTO".</param>
/// <param name="Description">Optional description used for the expense, e.g. "Luz".</param>
/// <param name="Ignore">Hide matching lines: transfers to/from your personal account are neither expenses nor payments.</param>
public sealed record SaveImportRuleRequest(
    string Pattern,
    ExpenseCategory Category = ExpenseCategory.Other,
    string? Description = null,
    bool Ignore = false);
