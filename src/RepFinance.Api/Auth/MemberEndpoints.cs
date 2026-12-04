using Microsoft.EntityFrameworkCore;
using RepFinance.Application.Common;
using RepFinance.Application.Residents;
using RepFinance.Domain.Enums;
using RepFinance.Infrastructure.Persistence;

namespace RepFinance.Api.Auth;

/// <param name="ResidentId">The resident this account signs in as, in this house (null = none yet).</param>
public sealed record HouseMemberDto(Guid UserId, string Name, string Email, string Role, Guid? ResidentId, string? ResidentName);

/// <param name="UserId">An account that is a member of the house; null takes the link away.</param>
public sealed record LinkAccountRequest(Guid? UserId);

/// <summary>
/// Who has access to the house, and which resident each account is. A treasurer links accounts to the residents
/// already registered (including themselves: a treasurer can also live in the house and use the portal).
/// </summary>
internal static class MemberEndpoints
{
    public static IEndpointRouteBuilder MapMemberEndpoints(this IEndpointRouteBuilder house)
    {
        house.MapGet("/members", async (RepFinanceDbContext db, ICurrentHouse currentHouse) =>
                TypedResults.Ok(await MembersAsync(db, currentHouse.HouseId!.Value)))
            .WithTags("Members")
            .WithSummary("The accounts with access to this house and the resident each one is");

        house.MapPut("/residents/{residentId:guid}/account", async (Guid residentId, LinkAccountRequest request, RepFinanceDbContext db, ICurrentHouse currentHouse) =>
            {
                var houseId = currentHouse.HouseId!.Value;
                var resident = await db.Residents.FirstOrDefaultAsync(r => r.Id == residentId)
                    ?? throw new NotFoundException($"Resident {residentId} was not found.");

                if (request.UserId is { } userId)
                {
                    var isMember = await db.Houses.Where(h => h.Id == houseId).SelectMany(h => h.Members).AnyAsync(m => m.UserId == userId);
                    if (!isMember)
                        throw new ForbiddenException("Essa conta não tem acesso a esta casa. Convide a pessoa primeiro.");

                    // One account is one resident per house: a previous link moves to this resident
                    foreach (var other in await db.Residents.Where(r => r.UserId == userId && r.Id != residentId).ToListAsync())
                        other.UnlinkAccount();

                    // The account that held this resident before loses it
                    if (resident.UserId is { } previous && previous != userId)
                        await DemoteToGuestAsync(db, houseId, previous);

                    resident.LinkAccount(userId);

                    // A guest becomes a resident (a treasurer stays treasurer)
                    var house = await db.Houses.FirstAsync(h => h.Id == houseId);
                    if (house.RoleOf(userId) == HouseRole.Guest)
                        house.ChangeRole(userId, HouseRole.Resident);
                }
                else
                {
                    if (resident.UserId is { } previous)
                        await DemoteToGuestAsync(db, houseId, previous);
                    resident.UnlinkAccount();
                }

                await db.SaveChangesAsync();
                return TypedResults.Ok(ResidentDto.From(resident));
            })
            .WithTags("Members")
            .WithSummary("Says which account is this resident (or removes the link)");

        return house;
    }

    /// <summary>A resident account without a resident goes back to waiting as a guest (treasurers keep their role).</summary>
    private static async Task DemoteToGuestAsync(RepFinanceDbContext db, Guid houseId, Guid userId)
    {
        var house = await db.Houses.FirstAsync(h => h.Id == houseId);
        if (house.RoleOf(userId) == HouseRole.Resident)
            house.ChangeRole(userId, HouseRole.Guest);
    }

    private static async Task<List<HouseMemberDto>> MembersAsync(RepFinanceDbContext db, Guid houseId)
    {
        var members = await db.Houses.AsNoTracking().Where(h => h.Id == houseId).SelectMany(h => h.Members).ToListAsync();
        var ids = members.Select(m => m.UserId).ToList();
        var users = await db.Users.AsNoTracking().Where(u => ids.Contains(u.Id)).ToDictionaryAsync(u => u.Id);
        var residents = await db.Residents.AsNoTracking().Where(r => r.UserId != null).ToListAsync(); // this house only (filter)

        return members
            .Select(m =>
            {
                var resident = residents.FirstOrDefault(r => r.UserId == m.UserId);
                var user = users.GetValueOrDefault(m.UserId);
                return new HouseMemberDto(m.UserId, user?.DisplayName ?? "?", user?.Email ?? "", m.Role.ToString(), resident?.Id, resident?.Name);
            })
            .OrderBy(m => m.Name, StringComparer.CurrentCulture)
            .ToList();
    }
}
