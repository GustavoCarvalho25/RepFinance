using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RepFinance.Application.Common;
using RepFinance.Domain.Entities;
using RepFinance.Domain.Enums;
using RepFinance.Infrastructure.Identity;
using RepFinance.Infrastructure.Persistence;

namespace RepFinance.Api.Auth;

public sealed record InviteLinkDto(string Token, DateTimeOffset ExpiresAt);

public sealed record InviteInfoDto(string HouseName, string ResidentName, bool Usable);

/// <param name="Name">Only for a new account; an existing account just signs in with its password.</param>
public sealed record AcceptInviteRequest(string Email, string Password, string? Name);

/// <summary>
/// The treasurer creates a link for a resident; the resident opens it, creates an account (or signs in with one)
/// and lands in the house's portal. No approval by the platform admin: the treasurer vouched for them.
/// </summary>
internal static class InviteEndpoints
{
    private static readonly TimeSpan ValidFor = TimeSpan.FromDays(7);

    /// <summary>POST /api/houses/{houseId}/residents/{residentId}/invite (treasurers only, in the house group).</summary>
    public static IEndpointRouteBuilder MapInviteCreation(this IEndpointRouteBuilder house)
    {
        house.MapPost("/residents/{residentId:guid}/invite", async (Guid residentId, RepFinanceDbContext db, ICurrentHouse currentHouse, TimeProvider clock) =>
            {
                var resident = await db.Residents.FirstOrDefaultAsync(r => r.Id == residentId)
                    ?? throw new NotFoundException($"Resident {residentId} was not found.");

                var token = Convert.ToBase64String(RandomNumberGenerator.GetBytes(24)).Replace('+', '-').Replace('/', '_').TrimEnd('=');
                var invite = new HouseInvite(currentHouse.HouseId!.Value, resident.Id, Hash(token), clock.GetUtcNow(), ValidFor);
                db.HouseInvites.Add(invite);
                await db.SaveChangesAsync();

                return TypedResults.Ok(new InviteLinkDto(token, invite.ExpiresAt));
            })
            .WithTags("Invites")
            .WithSummary("Creates a 7-day link for a resident to get access to the portal");

        return house;
    }

    public static IEndpointRouteBuilder MapInviteEndpoints(this IEndpointRouteBuilder app)
    {
        var invites = app.MapGroup("/api/invites").WithTags("Invites");

        invites.MapGet("/{token}", async (string token, RepFinanceDbContext db, RequestContext context, TimeProvider clock) =>
            {
                var hash = Hash(token);
                var invite = await db.HouseInvites.AsNoTracking().FirstOrDefaultAsync(i => i.TokenHash == hash)
                    ?? throw new NotFoundException("Convite não encontrado.");
                var house = await db.Houses.AsNoTracking().FirstAsync(h => h.Id == invite.HouseId);

                context.HouseId = invite.HouseId; // to read the resident of that house
                var resident = await db.Residents.AsNoTracking().FirstAsync(r => r.Id == invite.ResidentId);

                return TypedResults.Ok(new InviteInfoDto(house.Name, resident.Name, invite.IsUsable(clock.GetUtcNow())));
            })
            .WithSummary("Who the invite is for (shown before accepting)");

        invites.MapPost("/{token}/accept", async (
                string token, AcceptInviteRequest request, RepFinanceDbContext db, RequestContext context,
                UserManager<AppUser> users, SignInManager<AppUser> signIn, TimeProvider clock) =>
            {
                var hash = Hash(token);
                var invite = await db.HouseInvites.FirstOrDefaultAsync(i => i.TokenHash == hash)
                    ?? throw new NotFoundException("Convite não encontrado.");
                invite.Accept(clock.GetUtcNow());

                // An existing account signs in with its password; otherwise a new, already active account
                var user = await users.FindByEmailAsync(request.Email.Trim());
                if (user is not null)
                {
                    if (!await users.CheckPasswordAsync(user, request.Password))
                        return Results.Problem(statusCode: StatusCodes.Status401Unauthorized, detail: "Já existe uma conta com este e-mail, e a senha não confere.");
                    if (user.Status == UserStatus.Blocked)
                        return Results.Problem(statusCode: StatusCodes.Status403Forbidden, detail: "Seu acesso está bloqueado.");
                    if (user.Status == UserStatus.Pending) user.Status = UserStatus.Active; // the treasurer vouched for them
                }
                else
                {
                    ArgumentException.ThrowIfNullOrWhiteSpace(request.Name);
                    user = new AppUser
                    {
                        UserName = request.Email.Trim(),
                        Email = request.Email.Trim(),
                        DisplayName = request.Name.Trim(),
                        CreatedAt = clock.GetUtcNow(),
                        Status = UserStatus.Active
                    };
                    var created = await users.CreateAsync(user, request.Password);
                    if (!created.Succeeded)
                        return Results.Problem(statusCode: StatusCodes.Status400BadRequest, detail: string.Join(" ", created.Errors.Select(e => e.Description)));
                }

                context.HouseId = invite.HouseId;
                var house = await db.Houses.FirstAsync(h => h.Id == invite.HouseId);
                if (house.RoleOf(user.Id) is null)
                    house.AddMember(user.Id, HouseRole.Resident);

                var resident = await db.Residents.FirstAsync(r => r.Id == invite.ResidentId);
                resident.LinkAccount(user.Id);

                await db.SaveChangesAsync();
                await signIn.SignInAsync(user, isPersistent: true);
                return Results.Ok(new { houseId = invite.HouseId });
            })
            .WithSummary("Accepts an invite: creates (or uses) the account, joins the house as resident and signs in");

        return app;
    }

    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));
}
