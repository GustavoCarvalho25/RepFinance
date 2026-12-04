using RepFinance.Application.BankStatements;
using RepFinance.Application.Dashboard;

namespace RepFinance.Api.Endpoints;

internal static class InsightsEndpoints
{
    public static IEndpointRouteBuilder MapInsightsEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/dashboard", async (DashboardService service, CancellationToken ct, int months = 12) =>
                TypedResults.Ok(await service.GetAsync(months, ct)))
            .WithTags("Dashboard")
            .WithSummary("Monthly totals, expenses by category and amount per resident (oldest month first)");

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
