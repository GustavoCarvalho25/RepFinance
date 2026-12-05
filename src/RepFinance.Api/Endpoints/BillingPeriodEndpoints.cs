using RepFinance.Application.BillingPeriods;

namespace RepFinance.Api.Endpoints;

/// <summary>
/// Months are identified by "yyyy-MM" in the URL (/api/billing-periods/2026-09) instead of a Guid:
/// readable, and there is only one billing period per month.
/// </summary>
internal static class BillingPeriodEndpoints
{
    public static IEndpointRouteBuilder MapBillingPeriodEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/billing-periods").WithTags("Billing periods");

        group.MapGet("/", async (BillingPeriodService service, CancellationToken ct) =>
                TypedResults.Ok(await service.ListAsync(ct)))
            .WithSummary("Lists billing periods, most recent first");

        group.MapGet("/{month}", async (string month, BillingPeriodService service, CancellationToken ct) =>
                TypedResults.Ok(await service.GetAsync(month, ct)))
            .WithSummary("Gets a billing period with expenses, occupancies, adjustments and statements");

        group.MapPost("/", async (OpenBillingPeriodRequest request, BillingPeriodService service, CancellationToken ct) =>
            {
                var period = await service.OpenAsync(request, ct);
                return TypedResults.Created($"billing-periods/{period.ReferenceMonth}", period);
            })
            .WithSummary("Opens a new month (copies settings and occupancies from the previous one)");

        // Occupancies
        group.MapDelete("/{month}", async (string month, BillingPeriodService service, CancellationToken ct) =>
            {
                await service.DeleteAsync(month, ct);
                return TypedResults.NoContent();
            })
            .WithSummary("Deletes an open month (nothing published or paid yet)");

        group.MapPost("/{month}/recurring-expenses", async (string month, BillingPeriodService service, CancellationToken ct) =>
                TypedResults.Ok(await service.BringRecurringExpensesAsync(month, ct)))
            .WithSummary("Brings the recurring bills registered after the month was opened");

        group.MapPost("/{month}/occupancies", async (string month, AssignResidentRequest request, BillingPeriodService service, CancellationToken ct) =>
                TypedResults.Ok(await service.AssignResidentAsync(month, request, ct)))
            .WithSummary("Puts a resident in a room for this month");

        group.MapPut("/{month}/occupancies/{residentId:guid}/split", async (string month, Guid residentId, OccupancySplitRequest request, BillingPeriodService service, CancellationToken ct) =>
                TypedResults.Ok(await service.SetOccupancySplitAsync(month, residentId, request, ct)))
            .WithSummary("A resident's fixed rent and/or weight for this month");

        group.MapDelete("/{month}/occupancies/{residentId:guid}", async (string month, Guid residentId, BillingPeriodService service, CancellationToken ct) =>
                TypedResults.Ok(await service.UnassignResidentAsync(month, residentId, ct)))
            .WithSummary("Removes a resident from this month");

        // Expenses
        group.MapPost("/{month}/expenses", async (string month, AddExpenseRequest request, BillingPeriodService service, CancellationToken ct) =>
                TypedResults.Ok(await service.AddExpenseAsync(month, request, ct)))
            .WithSummary("Adds an expense (set paidByResidentId when a resident paid it, to reimburse them)");

        group.MapPost("/{month}/expenses/batch", async (string month, List<AddExpenseRequest> requests, BillingPeriodService service, CancellationToken ct) =>
                TypedResults.Ok(await service.AddExpensesAsync(month, requests, ct)))
            .WithSummary("Adds several expenses at once (e.g. the lines selected from the bank statement)");

        group.MapPut("/{month}/expenses/{expenseId:guid}", async (string month, Guid expenseId, UpdateExpenseRequest request, BillingPeriodService service, CancellationToken ct) =>
                TypedResults.Ok(await service.UpdateExpenseAsync(month, expenseId, request, ct)))
            .WithSummary("Edits an expense of an open month (category, description, amount, who paid)");

        group.MapDelete("/{month}/expenses/{expenseId:guid}", async (string month, Guid expenseId, BillingPeriodService service, CancellationToken ct) =>
                TypedResults.Ok(await service.RemoveExpenseAsync(month, expenseId, ct)))
            .WithSummary("Removes an expense");

        // Pending bills (recurring expenses without default amount, e.g. electricity)
        group.MapPost("/{month}/pending-expenses/{recurringExpenseId:guid}", async (string month, Guid recurringExpenseId, FillPendingExpenseRequest request, BillingPeriodService service, CancellationToken ct) =>
                TypedResults.Ok(await service.FillPendingExpenseAsync(month, recurringExpenseId, request, ct)))
            .WithSummary("Fills a pending bill with this month's amount (the modal in the closing table)");

        group.MapDelete("/{month}/pending-expenses/{recurringExpenseId:guid}", async (string month, Guid recurringExpenseId, BillingPeriodService service, CancellationToken ct) =>
                TypedResults.Ok(await service.DismissPendingExpenseAsync(month, recurringExpenseId, ct)))
            .WithSummary("The bill did not come this month: stop waiting for it");

        // Adjustments
        group.MapPost("/{month}/adjustments", async (string month, AddAdjustmentRequest request, BillingPeriodService service, CancellationToken ct) =>
                TypedResults.Ok(await service.AddAdjustmentAsync(month, request, ct)))
            .WithSummary("Adds a fine or a discount to a resident");

        group.MapDelete("/{month}/adjustments/{adjustmentId:guid}", async (string month, Guid adjustmentId, BillingPeriodService service, CancellationToken ct) =>
                TypedResults.Ok(await service.RemoveAdjustmentAsync(month, adjustmentId, ct)))
            .WithSummary("Removes a fine or discount");

        group.MapPut("/{month}/settings", async (string month, UpdateSettingsRequest request, BillingPeriodService service, CancellationToken ct) =>
                TypedResults.Ok(await service.UpdateSettingsAsync(month, request, ct)))
            .WithSummary("Changes the split rules of an open month (shared area % and kitty)");

        // Closing the month
        group.MapGet("/{month}/preview", async (string month, BillingPeriodService service, CancellationToken ct) =>
                TypedResults.Ok(await service.PreviewAsync(month, ct)))
            .WithSummary("Calculates what each resident would pay, without saving");

        group.MapPost("/{month}/publish", async (string month, BillingPeriodService service, CancellationToken ct) =>
                TypedResults.Ok(await service.PublishAsync(month, ct)))
            .WithSummary("Freezes the statements of the month");

        group.MapPost("/{month}/reopen", async (string month, BillingPeriodService service, CancellationToken ct) =>
                TypedResults.Ok(await service.ReopenAsync(month, ct)))
            .WithSummary("Reopens a published month to fix a mistake");

        group.MapGet("/{month}/whatsapp-message", async (string month, BillingPeriodService service, CancellationToken ct, string? link = null) =>
                TypedResults.Text(await service.GetWhatsAppMessageAsync(month, link, ct)))
            .WithSummary("Text ready to paste in the WhatsApp group");

        return app;
    }
}
