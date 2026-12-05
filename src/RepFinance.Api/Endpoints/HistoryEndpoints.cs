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
        app.MapGet("/residents/history", async (ResidentHistoryService service, CancellationToken ct) =>
                TypedResults.Ok(await service.GetAsync(ct)))
            .WithTags("Residents")
            .WithSummary("First and last month of each resident and what they paid in each month");

        var cashFlow = app.MapGroup("/cash-flow").WithTags("Cash flow");

        cashFlow.MapGet("/", async (CashFlowService service, CancellationToken ct) =>
                TypedResults.Ok(await service.GetAsync(ct)))
            .WithSummary("Money in and out of the house account, month by month");

        cashFlow.MapGet("/{month}", async (string month, CashFlowService service, CancellationToken ct) =>
                TypedResults.Ok(await service.GetMonthAsync(month, ct)))
            .WithSummary("Every line that moved (or did not move) money in a month");

        // The RepFin template: any house fills in a plain Excel file with its history
        var template = app.MapGroup("/imports/template").WithTags("Import").DisableAntiforgery();

        template.MapGet("/", (TemplateImportService service) =>
            {
                var file = service.Template();
                return TypedResults.File(file.Content, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", file.FileName);
            })
            .WithSummary("The empty import template, with instructions (.xlsx)");

        template.MapPost("/preview", async (IFormFile file, TemplateImportService service, CancellationToken ct) =>
            {
                await using var stream = file.OpenReadStream();
                return TypedResults.Ok(await service.PreviewAsync(stream, ct));
            })
            .WithSummary("Reads a filled template and shows what would be imported (nothing is saved)");

        template.MapPost("/", async (IFormFile file, TemplateImportService service, CancellationToken ct) =>
            {
                await using var stream = file.OpenReadStream();
                return TypedResults.Ok(await service.ImportAsync(stream, ct));
            })
            .WithSummary("Imports the months of a filled template that do not exist yet");

        // The old VaiDaNada spreadsheet: only for the house the platform admin turned it on for
        var imports = app.MapGroup("/imports/spreadsheet").WithTags("Import").DisableAntiforgery()
            .AddEndpointFilter(async (context, next) =>
            {
                var services = context.HttpContext.RequestServices;
                var houseId = services.GetRequiredService<RepFinance.Application.Common.ICurrentHouse>().HouseId;
                var house = houseId is { } id ? await services.GetRequiredService<RepFinance.Domain.Repositories.IHouseRepository>().GetByIdAsync(id) : null;
                return house is { LegacySpreadsheetImport: true }
                    ? await next(context)
                    : Results.Problem(statusCode: StatusCodes.Status403Forbidden, detail: "Esta casa importa pelo modelo do RepFin.");
            });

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
