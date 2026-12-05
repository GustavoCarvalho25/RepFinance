using System.Security.Claims;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using RepFinance.Application.Common;
using RepFinance.Domain.Enums;
using RepFinance.Infrastructure.Identity;
using RepFinance.Infrastructure.Persistence;

namespace RepFinance.Api.Auth;

/// <summary>
/// Runs on every request after authentication:
/// <list type="number">
/// <item>who is calling: the account is read from the database each time, so blocking someone takes effect at once;</item>
/// <item>which house: for /api/houses/{houseId}/..., the caller must be a treasurer of that house or a platform admin.
/// Only then is the house set, and the database starts showing that house's data.</item>
/// </list>
/// </summary>
internal sealed class RequestContextMiddleware(RequestDelegate next, ILogger<RequestContextMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext http, RequestContext context, UserManager<AppUser> users, RepFinanceDbContext db)
    {
        if (http.User.Identity?.IsAuthenticated == true && Guid.TryParse(http.User.FindFirstValue(ClaimTypes.NameIdentifier), out var userId))
        {
            var account = await users.Users.AsNoTracking()
                .Where(u => u.Id == userId)
                .Select(u => new { u.Status, u.IsPlatformAdmin })
                .FirstOrDefaultAsync(http.RequestAborted);

            if (account is null || account.Status != UserStatus.Active)
            {
                await Deny(http, StatusCodes.Status401Unauthorized, "Sua sessão não é mais válida. Entre de novo.");
                return;
            }

            context.UserId = userId;
            context.IsPlatformAdmin = account.IsPlatformAdmin;
        }

        if (http.GetRouteValue("houseId") is string raw && Guid.TryParse(raw, out var houseId) && IsHouseScoped(http))
        {
            if (context.UserId is not { } caller)
            {
                await Deny(http, StatusCodes.Status401Unauthorized, "Entre para continuar.");
                return;
            }

            var role = await db.Houses.AsNoTracking()
                .Where(h => h.Id == houseId)
                .SelectMany(h => h.Members.Where(m => m.UserId == caller).Select(m => (HouseRole?)m.Role))
                .FirstOrDefaultAsync(http.RequestAborted);

            // Treasurers (and platform admins) open everything; residents only the endpoints of the resident portal
            var residentAllowed = http.GetEndpoint()?.Metadata.GetMetadata<ResidentAllowedMetadata>() is not null;
            // A guest reaches the portal only to read "wait for the treasurer" (the portal itself needs a resident link)
            var allowed = role == HouseRole.Treasurer || context.IsPlatformAdmin
                || ((role is HouseRole.Resident or HouseRole.Guest) && residentAllowed);
            if (!allowed)
            {
                await Deny(http, StatusCodes.Status403Forbidden, "Você não tem acesso a esta casa.");
                return;
            }

            context.HouseRole = role;

            if (role is null)
                logger.LogInformation("Platform admin {UserId} opened house {HouseId}: {Method} {Path}",
                    caller, houseId, http.Request.Method, http.Request.Path);

            context.HouseId = houseId;
        }

        await next(http);
    }

    /// <summary>Endpoints under /api/houses/{houseId}/... (not /api/houses/{houseId} itself, which is the house).</summary>
    private static bool IsHouseScoped(HttpContext http) =>
        http.GetEndpoint()?.Metadata.GetMetadata<HouseScopedMetadata>() is not null;

    private static Task Deny(HttpContext http, int status, string detail)
    {
        http.Response.StatusCode = status;
        return Results.Problem(statusCode: status, detail: detail).ExecuteAsync(http);
    }
}

/// <summary>Marks the endpoints that work inside one house.</summary>
internal sealed class HouseScopedMetadata;

/// <summary>House endpoints that residents can open too (the resident portal), not only treasurers.</summary>
internal sealed class ResidentAllowedMetadata;

/// <summary>
/// Cookie sign-in + JSON API: a form on another site cannot send custom headers, so requiring one on every
/// change (POST/PUT/DELETE) blocks cross-site request forgery. The frontend always sends it.
/// </summary>
internal sealed class CsrfHeaderMiddleware(RequestDelegate next)
{
    public const string HeaderName = "X-Requested-With";

    public Task InvokeAsync(HttpContext http)
    {
        var changes = !HttpMethods.IsGet(http.Request.Method) && !HttpMethods.IsHead(http.Request.Method) && !HttpMethods.IsOptions(http.Request.Method);
        if (changes && http.Request.Path.StartsWithSegments("/api") && !http.Request.Headers.ContainsKey(HeaderName))
        {
            http.Response.StatusCode = StatusCodes.Status400BadRequest;
            return Results.Problem(statusCode: 400, detail: $"Missing the {HeaderName} header.").ExecuteAsync(http);
        }

        return next(http);
    }
}
