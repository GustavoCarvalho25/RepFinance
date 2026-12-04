using RepFinance.Application.Residents;

namespace RepFinance.Api.Endpoints;

internal static class ResidentEndpoints
{
    public static IEndpointRouteBuilder MapResidentEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/residents").WithTags("Residents");

        group.MapGet("/", async (ResidentService service, CancellationToken ct, bool onlyActive = false) =>
                TypedResults.Ok(await service.ListAsync(onlyActive, ct)))
            .WithSummary("Lists residents");

        group.MapGet("/{id:guid}", async (Guid id, ResidentService service, CancellationToken ct) =>
                TypedResults.Ok(await service.GetAsync(id, ct)))
            .WithSummary("Gets a resident");

        group.MapPost("/", async (CreateResidentRequest request, ResidentService service, CancellationToken ct) =>
            {
                var resident = await service.CreateAsync(request, ct);
                return TypedResults.Created($"/api/residents/{resident.Id}", resident);
            })
            .WithSummary("Registers a new resident");

        group.MapPut("/{id:guid}", async (Guid id, UpdateResidentRequest request, ResidentService service, CancellationToken ct) =>
                TypedResults.Ok(await service.UpdateAsync(id, request, ct)))
            .WithSummary("Renames a resident and sets how their name shows up in the bank statement");

        group.MapPost("/{id:guid}/deactivate", async (Guid id, ResidentService service, CancellationToken ct) =>
                TypedResults.Ok(await service.DeactivateAsync(id, ct)))
            .WithSummary("Marks a resident as moved out (history is kept)");

        group.MapPost("/{id:guid}/reactivate", async (Guid id, ResidentService service, CancellationToken ct) =>
                TypedResults.Ok(await service.ReactivateAsync(id, ct)))
            .WithSummary("Marks a former resident as active again");

        return app;
    }
}
