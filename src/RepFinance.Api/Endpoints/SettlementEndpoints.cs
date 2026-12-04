using RepFinance.Application.Settlements;

namespace RepFinance.Api.Endpoints;

/// <summary>"Conferência": confirms a published month with the next bank statement and closes it.</summary>
internal static class SettlementEndpoints
{
    public static IEndpointRouteBuilder MapSettlementEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/billing-periods/{month}").WithTags("Settlement");

        group.MapGet("/settlement", async (string month, SettlementService service, CancellationToken ct) =>
                TypedResults.Ok(await service.GetAsync(month, ct)))
            .WithSummary("Who paid, which bills were paid and whether the month can be closed");

        group.MapPost("/settlement", async (string month, IFormFile file, SettlementService service, CancellationToken ct) =>
            {
                await using var stream = file.OpenReadStream();
                return TypedResults.Ok(await service.ReconcileAsync(month, file.FileName, stream, ct));
            })
            .WithSummary("Reads the bank statement and suggests payments and paid bills (nothing is saved)")
            .DisableAntiforgery(); // same reason as /api/bank-statements

        group.MapPost("/settlement/apply", async (string month, ApplySettlementRequest request, SettlementService service, CancellationToken ct) =>
                TypedResults.Ok(await service.ApplyAsync(month, request, ct)))
            .WithSummary("Confirms the accepted suggestions at once");

        group.MapPost("/payments", async (string month, RecordPaymentRequest request, SettlementService service, CancellationToken ct) =>
                TypedResults.Ok(await service.RecordPaymentAsync(month, request, ct)))
            .WithSummary("Records a payment by hand (negative amount = refund from the house)");

        group.MapDelete("/payments/{paymentId:guid}", async (string month, Guid paymentId, SettlementService service, CancellationToken ct) =>
                TypedResults.Ok(await service.RemovePaymentAsync(month, paymentId, ct)))
            .WithSummary("Removes a payment recorded by mistake");

        group.MapPost("/expenses/{expenseId:guid}/paid", async (string month, Guid expenseId, MarkBillPaidRequest request, SettlementService service, CancellationToken ct) =>
                TypedResults.Ok(await service.MarkBillPaidAsync(month, expenseId, request, ct)))
            .WithSummary("Marks a bill as paid (from the statement or from your personal account)");

        group.MapDelete("/expenses/{expenseId:guid}/paid", async (string month, Guid expenseId, SettlementService service, CancellationToken ct) =>
                TypedResults.Ok(await service.MarkBillUnpaidAsync(month, expenseId, ct)))
            .WithSummary("Undoes \"paid\" on a bill");

        group.MapPost("/close", async (string month, SettlementService service, CancellationToken ct) =>
                TypedResults.Ok(await service.CloseAsync(month, ct)))
            .WithSummary("Closes the month when everyone paid and every bill was paid (reopen undoes it)");

        return app;
    }
}
