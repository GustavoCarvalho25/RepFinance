using RepFinance.Application.ImportRules;
using RepFinance.Application.RecurringExpenses;

namespace RepFinance.Api.Endpoints;

/// <summary>Configuration screens: recurring expenses ("contas fixas") and statement import rules.</summary>
internal static class SettingsEndpoints
{
    public static IEndpointRouteBuilder MapSettingsEndpoints(this IEndpointRouteBuilder app)
    {
        var recurring = app.MapGroup("/api/recurring-expenses").WithTags("Recurring expenses");

        recurring.MapGet("/", async (RecurringExpenseService service, CancellationToken ct) =>
                TypedResults.Ok(await service.ListAsync(ct)))
            .WithSummary("Lists recurring expenses (added automatically when a month is opened)");

        recurring.MapPost("/", async (SaveRecurringExpenseRequest request, RecurringExpenseService service, CancellationToken ct) =>
            {
                var expense = await service.CreateAsync(request, ct);
                return TypedResults.Created($"/api/recurring-expenses/{expense.Id}", expense);
            })
            .WithSummary("Creates a recurring expense");

        recurring.MapPut("/{id:guid}", async (Guid id, SaveRecurringExpenseRequest request, RecurringExpenseService service, CancellationToken ct) =>
                TypedResults.Ok(await service.UpdateAsync(id, request, ct)))
            .WithSummary("Updates a recurring expense (months already opened keep their own values)");

        recurring.MapDelete("/{id:guid}", async (Guid id, RecurringExpenseService service, CancellationToken ct) =>
            {
                await service.DeleteAsync(id, ct);
                return TypedResults.NoContent();
            })
            .WithSummary("Deletes a recurring expense");

        var rules = app.MapGroup("/api/import-rules").WithTags("Import rules");

        rules.MapGet("/", async (ImportRuleService service, CancellationToken ct) =>
                TypedResults.Ok(await service.ListAsync(ct)))
            .WithSummary("Lists the rules that categorize bank statement lines");

        rules.MapPost("/", async (SaveImportRuleRequest request, ImportRuleService service, CancellationToken ct) =>
            {
                var rule = await service.CreateAsync(request, ct);
                return TypedResults.Created($"/api/import-rules/{rule.Id}", rule);
            })
            .WithSummary("Creates a rule: lines containing the pattern get the category");

        rules.MapPut("/{id:guid}", async (Guid id, SaveImportRuleRequest request, ImportRuleService service, CancellationToken ct) =>
                TypedResults.Ok(await service.UpdateAsync(id, request, ct)))
            .WithSummary("Updates a rule");

        rules.MapDelete("/{id:guid}", async (Guid id, ImportRuleService service, CancellationToken ct) =>
            {
                await service.DeleteAsync(id, ct);
                return TypedResults.NoContent();
            })
            .WithSummary("Deletes a rule");

        return app;
    }
}
