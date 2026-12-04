using RepFinance.Application.Houses;

namespace RepFinance.Api.Auth;

internal static class HouseEndpoints
{
    public static IEndpointRouteBuilder MapHouseEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/houses").WithTags("Houses").RequireAuthorization();

        group.MapGet("/", async (HouseService service, CancellationToken ct) => TypedResults.Ok(await service.ListAsync(ct)))
            .WithSummary("The caller's houses (every house for a platform admin)");

        group.MapPost("/", async (CreateHouseRequest request, HouseService service, CancellationToken ct) =>
            {
                var house = await service.CreateAsync(request, ct);
                return TypedResults.Created($"/api/houses/{house.Id}", house);
            })
            .WithSummary("Creates a house; the caller becomes its treasurer");

        group.MapPut("/{houseId:guid}", async (Guid houseId, RenameHouseRequest request, HouseService service, CancellationToken ct) =>
                TypedResults.Ok(await service.RenameAsync(houseId, request, ct)))
            .WithSummary("Renames a house (treasurers and platform admins)");

        group.MapPut("/{houseId:guid}/colors", async (Guid houseId, ChangeHouseColorsRequest request, HouseService service, CancellationToken ct) =>
                TypedResults.Ok(await service.ChangeColorsAsync(houseId, request, ct)))
            .WithSummary("The house's colours (#RRGGBB), or null for RepFin's default");

        group.MapPut("/{houseId:guid}/pix", async (Guid houseId, SetPixRequest request, HouseService service, CancellationToken ct) =>
                TypedResults.Ok(await service.SetPixAsync(houseId, request, ct)))
            .WithSummary("The Pix key residents pay to, with the receiver's name and city (empty key turns it off)");

        return app;
    }
}
