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

public sealed record ForgotPasswordRequest(string Email);

public sealed record ResetPasswordRequest(string Email, string Token, string Password);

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

        // Forgot password: always the same answer, so nobody finds out which e-mails have an account
        group.MapPost("/forgot-password", async (ForgotPasswordRequest request, HttpContext http, UserManager<AppUser> users,
                RepFinance.Application.Common.IEmailSender email, IConfiguration configuration) =>
            {
                var user = await users.FindByEmailAsync(request.Email.Trim());
                if (user is { Status: not UserStatus.Blocked })
                {
                    var link = await ResetLinkAsync(user, users, PublicUrl(http, configuration));
                    var name = System.Net.WebUtility.HtmlEncode(user.DisplayName);
                    await email.SendAsync(user.Email!, "RepFin: criar uma nova senha",
                        $"<p>Olá, {name}!</p>" +
                        "<p>Para criar uma nova senha no RepFin, abra o link abaixo. Ele vale por 2 horas.</p>" +
                        $"<p><a href=\"{link}\">{link}</a></p>" +
                        "<p>Se não foi você quem pediu, ignore este e-mail: sua senha continua a mesma.</p>");
                }

                return Results.NoContent();
            })
            .WithSummary("Sends a link to create a new password (same answer whether the e-mail exists or not)");

        group.MapPost("/reset-password", async (ResetPasswordRequest request, UserManager<AppUser> users) =>
            {
                var user = await users.FindByEmailAsync(request.Email.Trim());
                if (user is null)
                    return Problem(StatusCodes.Status400BadRequest, "Este link não vale mais. Peça um novo.");

                var result = await users.ResetPasswordAsync(user, request.Token, request.Password);
                if (!result.Succeeded)
                    return Problem(StatusCodes.Status400BadRequest,
                        result.Errors.Any(e => e.Code == "InvalidToken") ? "Este link não vale mais. Peça um novo." : string.Join(" ", result.Errors.Select(Translate)));

                await users.SetLockoutEndDateAsync(user, null); // a fresh password also ends a lockout
                await users.ResetAccessFailedCountAsync(user);
                return Results.NoContent();
            })
            .WithSummary("Sets a new password with the link's token");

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

    /// <summary>Link to the frontend page that sets the new password.</summary>
    internal static async Task<string> ResetLinkAsync(AppUser user, UserManager<AppUser> users, string publicUrl)
    {
        var token = await users.GeneratePasswordResetTokenAsync(user);
        return $"{publicUrl.TrimEnd('/')}/redefinir-senha?email={Uri.EscapeDataString(user.Email!)}&token={Uri.EscapeDataString(token)}";
    }

    /// <summary>The frontend's address: App:PublicUrl in production, otherwise the page that made the request.</summary>
    internal static string PublicUrl(HttpContext http, IConfiguration configuration) =>
        configuration["App:PublicUrl"] is { Length: > 0 } configured
            ? configured
            : http.Request.Headers.Origin.FirstOrDefault() is { Length: > 0 } origin ? origin : $"{http.Request.Scheme}://{http.Request.Host}";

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
