using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RepFinance.Application.Houses;
using RepFinance.Domain.Enums;
using RepFinance.Infrastructure.Identity;
using RepFinance.Infrastructure.Persistence;

namespace RepFinance.Api.Auth;

public sealed record RegisterRequest(string Name, string Email, string Password);

public sealed record LoginRequest(string Email, string Password);

/// <param name="Status">"Pending" (waiting for a platform admin), "Active" or "Blocked".</param>
public sealed record MeDto(Guid Id, string Name, string Email, bool IsPlatformAdmin, string Status, IReadOnlyList<HouseDto> Houses);

/// <summary>
/// Sign-up, sign-in and the signed-in person. Sign-in sets an HttpOnly cookie (the browser keeps it; JavaScript never sees it).
/// New accounts wait for a platform admin, except the very first one, which IS the platform admin.
/// </summary>
internal static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder app)
    {
        var group = app.MapGroup("/api/auth").WithTags("Auth");

        group.MapPost("/register", async (RegisterRequest request, UserManager<AppUser> users, RepFinanceDbContext db, TimeProvider clock) =>
            {
                ArgumentException.ThrowIfNullOrWhiteSpace(request.Name);
                ArgumentException.ThrowIfNullOrWhiteSpace(request.Email);

                var isFirst = !await users.Users.AnyAsync();
                var user = new AppUser
                {
                    UserName = request.Email.Trim(),
                    Email = request.Email.Trim(),
                    DisplayName = request.Name.Trim(),
                    CreatedAt = clock.GetUtcNow(),
                    IsPlatformAdmin = isFirst,
                    Status = isFirst ? UserStatus.Active : UserStatus.Pending
                };

                var result = await users.CreateAsync(user, request.Password);
                if (!result.Succeeded)
                    return Results.ValidationProblem(result.Errors.GroupBy(e => e.Code).ToDictionary(g => g.Key, g => g.Select(e => Translate(e)).ToArray()),
                        detail: string.Join(" ", result.Errors.Select(Translate)));

                // The first account takes the houses that existed before accounts (the data that was already here)
                if (isFirst)
                {
                    foreach (var house in await db.Houses.Where(h => !h.Members.Any()).ToListAsync())
                        house.AddMember(user.Id, HouseRole.Treasurer);
                    await db.SaveChangesAsync();
                }

                return Results.Ok(new { status = user.Status.ToString() });
            })
            .WithSummary("Creates an account; it waits for a platform admin unless it is the first one");

        group.MapPost("/login", async (LoginRequest request, UserManager<AppUser> users, SignInManager<AppUser> signIn) =>
            {
                var user = await users.FindByEmailAsync(request.Email.Trim());
                if (user is null)
                    return Problem(StatusCodes.Status401Unauthorized, "E-mail ou senha incorretos.");

                var check = await signIn.CheckPasswordSignInAsync(user, request.Password, lockoutOnFailure: true);
                if (check.IsLockedOut)
                    return Problem(StatusCodes.Status429TooManyRequests, "Muitas tentativas. Espere alguns minutos e tente de novo.");
                if (!check.Succeeded)
                    return Problem(StatusCodes.Status401Unauthorized, "E-mail ou senha incorretos.");
                if (user.Status == UserStatus.Pending)
                    return Problem(StatusCodes.Status403Forbidden, "Seu cadastro está aguardando liberação.");
                if (user.Status == UserStatus.Blocked)
                    return Problem(StatusCodes.Status403Forbidden, "Seu acesso está bloqueado.");

                await signIn.SignInAsync(user, isPersistent: true);
                return Results.NoContent();
            })
            .WithSummary("Signs in (sets the auth cookie)");

        group.MapPost("/logout", async (SignInManager<AppUser> signIn) =>
            {
                await signIn.SignOutAsync();
                return Results.NoContent();
            })
            .WithSummary("Signs out (removes the auth cookie)");

        group.MapGet("/me", async (ClaimsPrincipal principal, UserManager<AppUser> users, HouseService houses) =>
            {
                var user = await users.GetUserAsync(principal);
                if (user is null) return Results.Unauthorized();
                return Results.Ok(new MeDto(user.Id, user.DisplayName, user.Email ?? "", user.IsPlatformAdmin, user.Status.ToString(),
                    await houses.ListAsync()));
            })
            .RequireAuthorization()
            .WithSummary("The signed-in person and their houses");

        return app;
    }

    private static IResult Problem(int status, string detail) => Results.Problem(statusCode: status, detail: detail);

    /// <summary>Identity's messages are in English; these are the ones a person can hit when signing up.</summary>
    private static string Translate(IdentityError error) => error.Code switch
    {
        "DuplicateUserName" or "DuplicateEmail" => "Já existe uma conta com este e-mail.",
        "InvalidEmail" or "InvalidUserName" => "E-mail inválido.",
        "PasswordTooShort" => "A senha precisa ter pelo menos 8 caracteres.",
        "PasswordRequiresDigit" => "A senha precisa ter pelo menos um número.",
        "PasswordRequiresLower" => "A senha precisa ter pelo menos uma letra minúscula.",
        _ => error.Description
    };
}
