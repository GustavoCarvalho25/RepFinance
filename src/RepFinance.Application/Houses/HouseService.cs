using RepFinance.Application.Common;
using RepFinance.Domain.Entities;
using RepFinance.Domain.Enums;
using RepFinance.Domain.Repositories;
using RepFinance.Domain.SeedWork;

namespace RepFinance.Application.Houses;

/// <param name="Role">The caller's role in the house; null when a platform admin sees a house they are not a member of.</param>
/// <param name="PrimaryColor">The house's main colour (#RRGGBB) or null for RepFin's default; same for <paramref name="SidebarColor"/>.</param>
public sealed record HouseDto(
    Guid Id, string Name, string Slug, string? Role, int MemberCount, string? PrimaryColor, string? SidebarColor,
    string? PixKey = null, string? PixReceiverName = null, string? PixCity = null, bool LegacySpreadsheetImport = false);

public sealed record SetPixRequest(string? Key, string? ReceiverName, string? City);

public sealed record ChangeHouseColorsRequest(string? PrimaryColor, string? SidebarColor);

public sealed record CreateHouseRequest(string Name);

public sealed record RenameHouseRequest(string Name);

public sealed class HouseService(IHouseRepository houses, IUnitOfWork unitOfWork, ICurrentUser currentUser, TimeProvider clock)
{
    /// <summary>The caller's houses; a platform admin sees every house.</summary>
    public async Task<IReadOnlyList<HouseDto>> ListAsync(CancellationToken cancellationToken = default)
    {
        var userId = RequireUser();
        var list = await houses.ListAsync(currentUser.IsPlatformAdmin ? null : userId, cancellationToken);
        return list.Select(h => ToDto(h, userId)).OrderBy(h => h.Role is null).ThenBy(h => h.Name, StringComparer.CurrentCulture).ToList();
    }

    /// <summary>Anyone with an active account can create a house and becomes its treasurer.</summary>
    public async Task<HouseDto> CreateAsync(CreateHouseRequest request, CancellationToken cancellationToken = default)
    {
        var userId = RequireUser();
        ArgumentException.ThrowIfNullOrWhiteSpace(request.Name);

        var slug = await UniqueSlugAsync(House.SlugFrom(request.Name), cancellationToken);
        var house = new House(request.Name, slug, clock.GetUtcNow());
        house.AddMember(userId, HouseRole.Treasurer);

        houses.Add(house);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ToDto(house, userId);
    }

    public Task<HouseDto> RenameAsync(Guid houseId, RenameHouseRequest request, CancellationToken cancellationToken = default) =>
        ChangeAsync(houseId, house => house.Rename(request.Name), cancellationToken);

    /// <summary>The treasurer picks the house's colours (or goes back to RepFin's).</summary>
    public Task<HouseDto> ChangeColorsAsync(Guid houseId, ChangeHouseColorsRequest request, CancellationToken cancellationToken = default) =>
        ChangeAsync(houseId, house => house.ChangeColors(request.PrimaryColor, request.SidebarColor), cancellationToken);

    /// <summary>The Pix residents pay to (the treasurer's choice of key).</summary>
    public Task<HouseDto> SetPixAsync(Guid houseId, SetPixRequest request, CancellationToken cancellationToken = default) =>
        ChangeAsync(houseId, house => house.SetPix(request.Key, request.ReceiverName, request.City), cancellationToken);

    /// <summary>Changes to the house itself: its treasurers and platform admins only.</summary>
    private async Task<HouseDto> ChangeAsync(Guid houseId, Action<House> change, CancellationToken cancellationToken)
    {
        var userId = RequireUser();
        var house = await houses.GetByIdAsync(houseId, cancellationToken)
            ?? throw new NotFoundException($"House {houseId} was not found.");

        if (!currentUser.IsPlatformAdmin && house.RoleOf(userId) != HouseRole.Treasurer)
            throw new ForbiddenException("Only the house's treasurers can change it.");

        change(house);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ToDto(house, userId);
    }

    private async Task<string> UniqueSlugAsync(string slug, CancellationToken cancellationToken)
    {
        var candidate = slug;
        for (var n = 2; await houses.SlugExistsAsync(candidate, cancellationToken); n++)
            candidate = $"{slug}-{n}";
        return candidate;
    }

    private Guid RequireUser() => currentUser.UserId ?? throw new ForbiddenException("Sign in first.");

    private static HouseDto ToDto(House house, Guid userId) =>
        new(house.Id, house.Name, house.Slug, house.RoleOf(userId)?.ToString(), house.Members.Count, house.PrimaryColor, house.SidebarColor,
            house.PixKey, house.PixReceiverName, house.PixCity, house.LegacySpreadsheetImport);
}
