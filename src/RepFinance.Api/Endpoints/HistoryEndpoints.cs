using System.Text.Json;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Mvc;
using RepFinance.Application.CashFlow;
using RepFinance.Application.Imports;
using RepFinance.Application.Residents;

namespace RepFinance.Api.Endpoints;

/// <summary>Stay of each resident, cash flow and the import of the old spreadsheet.</summary>
internal static class HistoryEndpoints
{
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { Converters = { new JsonStringEnumConverter() } };

    public static IEndpointRouteBuilder MapHistoryEndpoints(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/residents/history", async (ResidentHistoryService service, CancellationToken ct) =>
                TypedResults.Ok(await service.GetAsync(ct)))
            .WithTags("Residents")
            .WithSummary("First and last month of each resident and what they paid in each month");

        var cashFlow = app.MapGroup("/api/cash-flow").WithTags("Cash flow");

        cashFlow.MapGet("/", async (CashFlowService service, CancellationToken ct) =>
                TypedResults.Ok(await service.GetAsync(ct)))
            .WithSummary("Money in and out of the house account, month by month");

        cashFlow.MapGet("/{month}", async (string month, CashFlowService service, CancellationToken ct) =>
                TypedResults.Ok(await service.GetMonthAsync(month, ct)))
            .WithSummary("Every line that moved (or did not move) money in a month");

        var imports = app.MapGroup("/api/imports/spreadsheet").WithTags("Import").DisableAntiforgery();

        imports.MapPost("/preview", async (IFormFile file, HistoryImportService service, CancellationToken ct) =>
            {
                await using var stream = file.OpenReadStream();
                return TypedResults.Ok(await service.PreviewAsync(file.FileName, stream, ct));
            })
            .WithSummary("Reads the old spreadsheet (.xlsx) and shows what would be imported (nothing is saved)");

        imports.MapPost("/", async (IFormFile file, [FromForm] string? request, HistoryImportService service, CancellationToken ct) =>
            {
                var options = string.IsNullOrWhiteSpace(request)
                    ? new HistoryImportRequest()
                    : JsonSerializer.Deserialize<HistoryImportRequest>(request, Json) ?? new HistoryImportRequest();

                await using var stream = file.OpenReadStream();
                return TypedResults.Ok(await service.ImportAsync(file.FileName, stream, options, ct));
            })
            .WithSummary("Imports the months that do not exist yet (form fields: file, request = JSON with name and category choices)");

        return app;
    }
}
