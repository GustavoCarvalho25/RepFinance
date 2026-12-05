using RepFinance.Application.Common;
using RepFinance.Domain.Entities;
using RepFinance.Domain.Enums;
using RepFinance.Domain.Exceptions;
using RepFinance.Domain.Repositories;
using RepFinance.Domain.SeedWork;
using RepFinance.Domain.ValueObjects;

namespace RepFinance.Application.BillingPeriods;

/// <summary>
/// Every use case has the same shape: load the aggregate → call ONE domain method → save → return a DTO.
/// The rules live in BillingPeriod; this class only coordinates.
/// </summary>
public sealed class BillingPeriodService(
    IBillingPeriodRepository billingPeriods,
    IResidentRepository residents,
    IRoomRepository rooms,
    IRecurringExpenseRepository recurringExpenses,
    IResidentPurchaseRepository purchases,
    IHouseRepository houses,
    IUnitOfWork unitOfWork,
    ICurrentUser currentUser,
    ICurrentHouse currentHouse,
    TimeProvider timeProvider)
{
    public async Task<IReadOnlyList<BillingPeriodSummaryDto>> ListAsync(CancellationToken cancellationToken = default) =>
        (await billingPeriods.ListAsync(cancellationToken)).Select(BillingPeriodMapper.ToSummary).ToList();

    public async Task<BillingPeriodDto> GetAsync(string month, CancellationToken cancellationToken = default) =>
        BillingPeriodMapper.ToDto(await FindAsync(month, cancellationToken));

    /// <summary>"Abrir o novo aluguel": creates the month, copying settings and occupancies from the previous one.</summary>
    public async Task<BillingPeriodDto> OpenAsync(OpenBillingPeriodRequest request, CancellationToken cancellationToken = default)
    {
        var referenceMonth = ReferenceMonth.Parse(request.ReferenceMonth);

        if (await billingPeriods.ExistsAsync(referenceMonth, cancellationToken))
            throw new DomainException($"Billing period {referenceMonth} already exists.");

        var previous = (await billingPeriods.ListAsync(cancellationToken))
            .FirstOrDefault(p => p.ReferenceMonth.CompareTo(referenceMonth) < 0);

        var period = new BillingPeriod(referenceMonth, previous?.Settings ?? BillingSettings.Default);

        if (request.CopyOccupanciesFromPrevious && previous is not null)
            await CopyOccupanciesAsync(previous, period, cancellationToken);

        if (request.IncludeRecurringExpenses)
        {
            foreach (var recurring in await recurringExpenses.ListAsync(onlyActive: true, cancellationToken))
            {
                if (recurring.DefaultAmount is { } amount)
                    period.AddExpense(recurring.Category, recurring.Description, amount, source: ExpenseSource.Recurring, recurringExpenseId: recurring.Id);
                else
                    period.ExpectExpense(recurring); // no default (e.g. electricity): shows as pending
            }
        }

        // Purchases residents sent after the previous month was published come in now
        await Purchases.ResidentPurchaseService.IncludePendingAsync(purchases, period, cancellationToken);

        billingPeriods.Add(period);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return BillingPeriodMapper.ToDto(period);
    }

    /// <summary>Soft delete: the month disappears from the house's screens; a platform admin can bring it back.</summary>
    public async Task DeleteAsync(string month, CancellationToken cancellationToken = default)
    {
        var period = await FindAsync(month, cancellationToken);
        period.Delete(currentUser.UserId ?? Guid.Empty, timeProvider.GetUtcNow());
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    /// <summary>Brings the recurring bills registered after the month was opened.</summary>
    public async Task<BillingPeriodDto> BringRecurringExpensesAsync(string month, CancellationToken cancellationToken = default)
    {
        var period = await FindAsync(month, cancellationToken);
        foreach (var recurring in await recurringExpenses.ListAsync(onlyActive: true, cancellationToken))
            period.BringRecurringExpense(recurring);

        return await SaveAsync(period, cancellationToken);
    }

    public async Task<BillingPeriodDto> AssignResidentAsync(string month, AssignResidentRequest request, CancellationToken cancellationToken = default)
    {
        var period = await FindAsync(month, cancellationToken);
        var resident = await residents.GetByIdAsync(request.ResidentId, cancellationToken)
            ?? throw new NotFoundException($"Resident {request.ResidentId} was not found.");
        var room = await rooms.GetByIdAsync(request.RoomId, cancellationToken)
            ?? throw new NotFoundException($"Room {request.RoomId} was not found.");

        period.AssignResident(resident, room);
        await Purchases.ResidentPurchaseService.IncludePendingAsync(purchases, period, cancellationToken);
        return await SaveAsync(period, cancellationToken);
    }

    public Task<BillingPeriodDto> UnassignResidentAsync(string month, Guid residentId, CancellationToken cancellationToken = default) =>
        ChangeAsync(month, period => period.UnassignResident(residentId), cancellationToken);

    public Task<BillingPeriodDto> AddExpenseAsync(string month, AddExpenseRequest request, CancellationToken cancellationToken = default) =>
        ChangeAsync(month, period => AddExpense(period, request), cancellationToken);

    /// <summary>Imports several lines at once (e.g. the ones selected from the bank statement). All or nothing.</summary>
    public Task<BillingPeriodDto> AddExpensesAsync(string month, IReadOnlyList<AddExpenseRequest> requests, CancellationToken cancellationToken = default)
    {
        if (requests.Count == 0)
            throw new ArgumentException("Select at least one expense to import.", nameof(requests));

        return ChangeAsync(
            month,
            period =>
            {
                foreach (var request in requests)
                    AddExpense(period, request);
            },
            cancellationToken);
    }

    public Task<BillingPeriodDto> UpdateExpenseAsync(string month, Guid expenseId, UpdateExpenseRequest request, CancellationToken cancellationToken = default) =>
        ChangeAsync(
            month,
            period => period.UpdateExpense(expenseId, request.Category, request.Description, new Money(request.Amount), request.PaidByResidentId),
            cancellationToken);

    public async Task<BillingPeriodDto> FillPendingExpenseAsync(
        string month, Guid recurringExpenseId, FillPendingExpenseRequest request, CancellationToken cancellationToken = default)
    {
        var period = await FindAsync(month, cancellationToken);
        var amount = new Money(request.Amount);
        period.FillPendingExpense(recurringExpenseId, amount, request.PaidByResidentId);

        if (request.SaveAsDefault)
        {
            var recurring = await recurringExpenses.GetByIdAsync(recurringExpenseId, cancellationToken)
                ?? throw new NotFoundException($"Recurring expense {recurringExpenseId} was not found.");
            recurring.Update(recurring.Description, recurring.Category, amount);
        }

        // One SaveChanges = one transaction: the month and the recurring expense change together or not at all.
        return await SaveAsync(period, cancellationToken);
    }

    public Task<BillingPeriodDto> DismissPendingExpenseAsync(string month, Guid recurringExpenseId, CancellationToken cancellationToken = default) =>
        ChangeAsync(month, period => period.DismissExpectedExpense(recurringExpenseId), cancellationToken);

    private static void AddExpense(BillingPeriod period, AddExpenseRequest request)
    {
        if (request.RecurringExpenseId is { } recurringExpenseId)
        {
            period.FillPendingExpense(recurringExpenseId, new Money(request.Amount), request.PaidByResidentId, request.ExternalReference);
            return;
        }

        var source = request.ExternalReference is null ? ExpenseSource.Manual : ExpenseSource.BankStatement;
        period.AddExpense(request.Category, request.Description, new Money(request.Amount), request.PaidByResidentId, source, request.ExternalReference);
    }

    public async Task<BillingPeriodDto> RemoveExpenseAsync(string month, Guid expenseId, CancellationToken cancellationToken = default)
    {
        var period = await FindAsync(month, cancellationToken);
        period.RemoveExpense(expenseId);

        // A purchase sent by a resident follows its expense (kept as removed, never deleted)
        if (await purchases.FindByExpenseAsync(expenseId, cancellationToken) is { } purchase)
            purchase.ExpenseWasRemoved(currentUser.UserId ?? Guid.Empty, timeProvider.GetUtcNow());

        return await SaveAsync(period, cancellationToken);
    }

    public Task<BillingPeriodDto> AddAdjustmentAsync(string month, AddAdjustmentRequest request, CancellationToken cancellationToken = default) =>
        ChangeAsync(
            month,
            period => period.AddAdjustment(request.ResidentId, request.Type, new Money(request.Amount), request.Reason),
            cancellationToken);

    public Task<BillingPeriodDto> RemoveAdjustmentAsync(string month, Guid adjustmentId, CancellationToken cancellationToken = default) =>
        ChangeAsync(month, period => period.RemoveAdjustment(adjustmentId), cancellationToken);

    public async Task<IReadOnlyList<StatementDto>> PreviewAsync(string month, CancellationToken cancellationToken = default)
    {
        var period = await FindAsync(month, cancellationToken);

        return period.PreviewStatements()
            .OrderBy(s => s.ResidentName, StringComparer.Ordinal)
            .Select(BillingPeriodMapper.ToDto)
            .ToList();
    }

    public Task<BillingPeriodDto> UpdateSettingsAsync(string month, UpdateSettingsRequest request, CancellationToken cancellationToken = default) =>
        ChangeAsync(
            month,
            period => period.ChangeSettings(new BillingSettings(
                Percentage.FromPercent(request.SharedAreaPercent),
                new Money(request.KittyPerResident),
                request.RentRule ?? period.Settings.RentRule,
                request.BillsRule ?? period.Settings.BillsRule)),
            cancellationToken);

    public Task<BillingPeriodDto> SetOccupancySplitAsync(string month, Guid residentId, OccupancySplitRequest request, CancellationToken cancellationToken = default) =>
        ChangeAsync(
            month,
            period => period.SetOccupancySplit(residentId, request.FixedAmount is { } amount ? new Money(amount) : null, request.Weight),
            cancellationToken);

    public Task<BillingPeriodDto> PublishAsync(string month, CancellationToken cancellationToken = default) =>
        ChangeAsync(month, period => period.Publish(timeProvider.GetUtcNow()), cancellationToken);

    public Task<BillingPeriodDto> ReopenAsync(string month, CancellationToken cancellationToken = default) =>
        ChangeAsync(month, period => period.Reopen(), cancellationToken);

    public async Task<string> GetWhatsAppMessageAsync(string month, string? appUrl = null, CancellationToken cancellationToken = default)
    {
        var period = await FindAsync(month, cancellationToken);

        if (period.Status == BillingPeriodStatus.Open)
            throw new DomainException($"Publish {period.ReferenceMonth} before sending the message to the group.");

        var house = currentHouse.HouseId is { } id ? await houses.GetByIdAsync(id, cancellationToken) : null;
        var link = Uri.TryCreate(appUrl, UriKind.Absolute, out var uri) && (uri.Scheme == Uri.UriSchemeHttps || uri.Scheme == Uri.UriSchemeHttp)
            ? uri.ToString()
            : null;

        return WhatsAppMessageFormatter.Format(period.ReferenceMonth, period.TotalExpenses, period.Statements, house is { PixKey: not null }, link);
    }

    private async Task CopyOccupanciesAsync(BillingPeriod previous, BillingPeriod period, CancellationToken cancellationToken)
    {
        foreach (var occupancy in previous.Occupancies)
        {
            var resident = await residents.GetByIdAsync(occupancy.ResidentId, cancellationToken);
            var room = await rooms.GetByIdAsync(occupancy.RoomId, cancellationToken);

            // People who moved out (inactive) are not carried over. The room's CURRENT score is used.
            if (resident is { IsActive: true } && room is not null)
                period.AssignResident(resident, room, occupancy.FixedAmount, occupancy.Weight);
        }
    }

    private async Task<BillingPeriodDto> ChangeAsync(string month, Action<BillingPeriod> change, CancellationToken cancellationToken)
    {
        var period = await FindAsync(month, cancellationToken);
        change(period);
        return await SaveAsync(period, cancellationToken);
    }

    private async Task<BillingPeriodDto> SaveAsync(BillingPeriod period, CancellationToken cancellationToken)
    {
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return BillingPeriodMapper.ToDto(period);
    }

    private async Task<BillingPeriod> FindAsync(string month, CancellationToken cancellationToken)
    {
        var referenceMonth = ReferenceMonth.Parse(month);

        return await billingPeriods.GetByReferenceMonthAsync(referenceMonth, cancellationToken)
            ?? throw new NotFoundException($"Billing period {referenceMonth} was not found.");
    }
}
