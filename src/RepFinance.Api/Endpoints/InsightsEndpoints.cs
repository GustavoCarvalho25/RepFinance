using RepFinance.Application.BankStatements;
using RepFinance.Application.Dashboard;
using RepFinance.Application.Expenses;
using RepFinance.Application.Exports;

namespace RepFinance.Api.Endpoints;

internal static class InsightsEndpoints
{
    public static IEndpointRouteBuilder MapInsightsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/dashboard", async (DashboardService service, CancellationToken ct, int months = 12) =>
                TypedResults.Ok(await service.GetAsync(months, ct)))
            .WithTags("Dashboard")
            .WithSummary("Monthly totals, expenses by category and amount per resident (oldest month first; months=0 for all)");

        app.MapGet("/api/exports/spreadsheet", async (string from, string to, SpreadsheetExportService service, CancellationToken ct) =>
            {
                var file = await service.ExportAsync(from, to, ct);
                return TypedResults.File(file.Content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", file.FileName);
            })
            .WithTags("Exports")
            .WithSummary("Months laid out like tabs 1, 2 and 4 of the old spreadsheet, to copy and paste there (.xlsx)");

        app.MapGet("/api/expenses/descriptions", async (ExpenseCatalogService service, CancellationToken ct) =>
                TypedResults.Ok(await service.ListAsync(ct)))
            .WithTags("Expenses")
            .WithSummary("Every distinct expense (description + category) across all months");

        app.MapPut("/api/expenses/category", async (RecategorizeRequest request, ExpenseCatalogService service, CancellationToken ct) =>
                TypedResults.Ok(await service.RecategorizeAsync(request, ct)))
            .WithTags("Expenses")
            .WithSummary("Moves every expense with a description from one category to another, in every month");

        app.MapPost("/api/bank-statements", async (IFormFile file, BankStatementService service, CancellationToken ct) =>
            {
                await using var stream = file.OpenReadStream();
                return TypedResults.Ok(await service.ReadAsync(file.FileName, stream, ct));
            })
            .WithTags("Bank statements")
            .WithSummary("Reads an Itaú PDF or OFX statement and suggests a category for each line (nothing is saved)")
            // Forms are protected against CSRF by default; this API is called by our own frontend with JSON/fetch
            // and will use token authentication, so the antiforgery check is not needed here.
            .DisableAntiforgery();

        return app;
    }
}
