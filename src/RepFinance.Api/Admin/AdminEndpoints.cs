using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RepFinance.Application.Common;
using RepFinance.Domain.Entities;
using RepFinance.Domain.Enums;
using RepFinance.Infrastructure.Identity;
using RepFinance.Infrastructure.Persistence;

namespace RepFinance.Api.Admin;

public sealed record AdminMembershipDto(Guid HouseId, string HouseName, string Role);

public sealed record AdminUserDto(
    Guid Id, string Name, string Email, string Status, bool IsPlatformAdmin, DateTimeOffset CreatedAt, IReadOnlyList<AdminMembershipDto> Houses);

public sealed record AdminMemberDto(Guid UserId, string Name, string Email, string Role);

/// <param name="Months">Billing periods of the house; <paramref name="LatestMonth"/> is the most recent one.</param>
public sealed record AdminHouseDto(
    Guid Id, string Name, string Slug, DateTimeOffset CreatedAt, IReadOnlyList<AdminMemberDto> Members,
    int Residents, int Months, string? LatestMonth);

public sealed record AdminOverviewDto(int Houses, int Users, int PendingUsers, int BlockedUsers);

public sealed record SetPlatformAdminRequest(bool IsPlatformAdmin);

public sealed record AddMemberRequest(string Email, HouseRole Role);

/// <summary>
/// The platform admin's screen: every account and every house. Approving sign-ups, blocking people,
/// and putting people in houses. Only platform admins get here.
/// </summary>
internal static class AdminEndpoints
{
    public static IEndpointRouteBuilder MapAdminEndpoints(this IEndpointRouteBuilder app)
    {
        var admin = app.MapGroup("/api/admin")
            .WithTags("Platform admin")
            .RequireAuthorization()
            .AddEndpointFilter(async (context, next) =>
                context.HttpContext.RequestServices.GetRequiredService<ICurrentUser>().IsPlatformAdmin
                    ? await next(context)
                    : Results.Problem(statusCode: StatusCodes.Status403Forbidden, detail: "Só para o admin da plataforma."));

        admin.MapGet("/overview", async (RepFinanceDbContext db) =>
            TypedResults.Ok(new AdminOverviewDto(
                await db.Houses.CountAsync(),
                await db.Users.CountAsync(),
                await db.Users.CountAsync(u => u.Status == UserStatus.Pending),
                await db.Users.CountAsync(u => u.Status == UserStatus.Blocked))));

        admin.MapGet("/users", async (RepFinanceDbContext db) => TypedResults.Ok(await UsersAsync(db)))
            .WithSummary("Every account, pending ones first");

        admin.MapPost("/users/{userId:guid}/approve", (Guid userId, RepFinanceDbContext db, ICurrentUser me) =>
                SetStatusAsync(db, me, userId, UserStatus.Active))
            .WithSummary("Lets a pending (or blocked) account in");

        admin.MapPost("/users/{userId:guid}/block", (Guid userId, RepFinanceDbContext db, ICurrentUser me) =>
                SetStatusAsync(db, me, userId, UserStatus.Blocked))
            .WithSummary("Blocks an account: it stops working at the next request");

        admin.MapPut("/users/{userId:guid}/platform-admin", async (Guid userId, SetPlatformAdminRequest request, RepFinanceDbContext db, ICurrentUser me) =>
            {
                if (userId == me.UserId && !request.IsPlatformAdmin)
                    throw new ForbiddenException("Você não pode tirar o seu próprio acesso de admin.");

                var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId) ?? throw new NotFoundException($"User {userId} was not found.");
                user.IsPlatformAdmin = request.IsPlatformAdmin;
                await db.SaveChangesAsync();
                return TypedResults.Ok((await UsersAsync(db)).Single(u => u.Id == userId));
            })
            .WithSummary("Gives or removes platform admin access");

        admin.MapGet("/houses", async (RepFinanceDbContext db) => TypedResults.Ok(await HousesAsync(db)))
            .WithSummary("Every house with its members and how much it has been used");

        admin.MapPost("/houses/{houseId:guid}/members", async (Guid houseId, AddMemberRequest request, RepFinanceDbContext db, UserManager<AppUser> users) =>
            {
                var house = await db.Houses.FirstOrDefaultAsync(h => h.Id == houseId) ?? throw new NotFoundException($"House {houseId} was not found.");
                var user = await users.FindByEmailAsync(request.Email.Trim())
                    ?? throw new NotFoundException($"Nenhuma conta com o e-mail {request.Email.Trim()}.");

                house.AddMember(user.Id, request.Role);
                await db.SaveChangesAsync();
                return TypedResults.Ok((await HousesAsync(db)).Single(h => h.Id == houseId));
            })
            .WithSummary("Puts an existing account in a house, with a role");

        admin.MapDelete("/houses/{houseId:guid}/members/{userId:guid}", async (Guid houseId, Guid userId, RepFinanceDbContext db) =>
            {
                var house = await db.Houses.FirstOrDefaultAsync(h => h.Id == houseId) ?? throw new NotFoundException($"House {houseId} was not found.");
                house.RemoveMember(userId);
                await db.SaveChangesAsync();
                return TypedResults.Ok((await HousesAsync(db)).Single(h => h.Id == houseId));
            })
            .WithSummary("Takes someone out of a house (a house always keeps one treasurer)");

        return app;
    }

    private static async Task<IResult> SetStatusAsync(RepFinanceDbContext db, ICurrentUser me, Guid userId, UserStatus status)
    {
        if (userId == me.UserId)
            throw new ForbiddenException("Você não pode mudar a sua própria conta por aqui.");

        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId) ?? throw new NotFoundException($"User {userId} was not found.");
        user.Status = status;
        await db.SaveChangesAsync();
        return TypedResults.Ok((await UsersAsync(db)).Single(u => u.Id == userId));
    }

    private static async Task<List<AdminUserDto>> UsersAsync(RepFinanceDbContext db)
    {
        var users = await db.Users.AsNoTracking().ToListAsync();
        var houses = await db.Houses.AsNoTracking().ToListAsync();
        var byUser = houses
            .SelectMany(h => h.Members.Select(m => (m.UserId, Membership: new AdminMembershipDto(h.Id, h.Name, m.Role.ToString()))))
            .ToLookup(x => x.UserId, x => x.Membership);

        return users
            .Select(u => new AdminUserDto(u.Id, u.DisplayName, u.Email ?? "", u.Status.ToString(), u.IsPlatformAdmin, u.CreatedAt, byUser[u.Id].ToList()))
            .OrderBy(u => u.Status == nameof(UserStatus.Pending) ? 0 : 1)
            .ThenByDescending(u => u.CreatedAt)
            .ToList();
    }

    private static async Task<List<AdminHouseDto>> HousesAsync(RepFinanceDbContext db)
    {
        var houses = await db.Houses.AsNoTracking().OrderBy(h => h.Name).ToListAsync();
        var users = await db.Users.AsNoTracking().ToDictionaryAsync(u => u.Id);

        // Counts across every house: the house filter is turned off on purpose (admin screen)
        var residents = await db.Residents.IgnoreQueryFilters()
            .GroupBy(r => EF.Property<Guid>(r, RepFinanceDbContext.HouseIdColumn))
            .Select(g => new { HouseId = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.HouseId, x => x.Count);
        var months = (await db.BillingPeriods.IgnoreQueryFilters()
                .Select(b => new { HouseId = EF.Property<Guid>(b, RepFinanceDbContext.HouseIdColumn), b.ReferenceMonth })
                .ToListAsync())
            .GroupBy(x => x.HouseId)
            .ToDictionary(g => g.Key, g => (Count: g.Count(), Latest: g.Max(x => x.ReferenceMonth)?.ToString()));

        return houses.Select(h => new AdminHouseDto(
                h.Id, h.Name, h.Slug, h.CreatedAt,
                h.Members
                    .Select(m => users.TryGetValue(m.UserId, out var u)
                        ? new AdminMemberDto(m.UserId, u.DisplayName, u.Email ?? "", m.Role.ToString())
                        : new AdminMemberDto(m.UserId, "?", "", m.Role.ToString()))
                    .ToList(),
                residents.GetValueOrDefault(h.Id),
                months.TryGetValue(h.Id, out var m) ? m.Count : 0,
                months.TryGetValue(h.Id, out var latest) ? latest.Latest : null))
            .ToList();
    }
}
