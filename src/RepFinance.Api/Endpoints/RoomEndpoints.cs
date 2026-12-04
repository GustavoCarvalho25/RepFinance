using RepFinance.Application.Rooms;

namespace RepFinance.Api.Endpoints;

internal static class RoomEndpoints
{
    public static IEndpointRouteBuilder MapRoomEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/rooms").WithTags("Rooms");

        group.MapGet("/", async (RoomService service, CancellationToken ct) =>
                TypedResults.Ok(await service.ListAsync(ct)))
            .WithSummary("Lists rooms");

        group.MapGet("/{id:guid}", async (Guid id, RoomService service, CancellationToken ct) =>
                TypedResults.Ok(await service.GetAsync(id, ct)))
            .WithSummary("Gets a room");

        group.MapPost("/", async (CreateRoomRequest request, RoomService service, CancellationToken ct) =>
            {
                var room = await service.CreateAsync(request, ct);
                return TypedResults.Created($"/api/rooms/{room.Id}", room);
            })
            .WithSummary("Registers a room with its score (0 to 10) and capacity");

        group.MapPut("/{id:guid}", async (Guid id, UpdateRoomRequest request, RoomService service, CancellationToken ct) =>
                TypedResults.Ok(await service.UpdateAsync(id, request, ct)))
            .WithSummary("Updates name, score and capacity (affects only billing periods opened afterwards)");

        return app;
    }
}
