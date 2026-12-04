using RepFinance.Api.Auth;
using RepFinance.Application.Portal;
using RepFinance.Application.Purchases;

namespace RepFinance.Api.Endpoints;

internal static class PortalEndpoints
{
    public static IEndpointRouteBuilder MapPortalEndpoints(this IEndpointRouteBuilder app)
    {
        // Resident portal: residents of the house (and treasurers who also live there)
        var portal = app.MapGroup("/portal").WithTags("Resident portal").WithMetadata(new ResidentAllowedMetadata());

        portal.MapGet("/", async (PortalService service, CancellationToken ct) => TypedResults.Ok(await service.GetAsync(ct)))
            .WithSummary("The caller's bill, history and purchases");

        portal.MapPost("/purchases", async (SubmitPurchaseRequest request, PortalService portalService, ResidentPurchaseService service, CancellationToken ct) =>
            {
                var me = await portalService.MeAsync(ct);
                return TypedResults.Ok(await service.SubmitAsync(me.Id, request, ct));
            })
            .WithSummary("Sends something the caller bought for the house (an advance of their rent)");

        portal.MapDelete("/purchases/{purchaseId:guid}", async (Guid purchaseId, PortalService portalService, ResidentPurchaseService service, CancellationToken ct) =>
            {
                var me = await portalService.MeAsync(ct);
                return TypedResults.Ok(await service.RemoveAsync(purchaseId, new RemovePurchaseRequest("Cancelada pelo morador"), me.Id, ct));
            })
            .WithSummary("Cancels one of the caller's purchases (while its month is open)");

        // Treasurer: every purchase residents sent, and taking one out
        var purchases = app.MapGroup("/purchases").WithTags("Resident purchases");

        purchases.MapGet("/", async (ResidentPurchaseService service, CancellationToken ct) => TypedResults.Ok(await service.ListAsync(null, ct)))
            .WithSummary("Every purchase residents sent, newest first");

        purchases.MapPost("/{purchaseId:guid}/remove", async (Guid purchaseId, RemovePurchaseRequest request, ResidentPurchaseService service, CancellationToken ct) =>
                TypedResults.Ok(await service.RemoveAsync(purchaseId, request, null, ct)))
            .WithSummary("Takes a purchase out (kept as removed, with the reason)");

        purchases.MapPost("/{purchaseId:guid}/include", async (Guid purchaseId, string month, ResidentPurchaseService service, CancellationToken ct) =>
                TypedResults.Ok(await service.IncludeAsync(purchaseId, month, ct)))
            .WithSummary("Puts a waiting or removed purchase into the expenses of an open month");

        return app;
    }
}
