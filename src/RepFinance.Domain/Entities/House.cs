using System.Globalization;
using System.Text;
using Ardalis.GuardClauses;
using RepFinance.Domain.Enums;
using RepFinance.Domain.Exceptions;
using RepFinance.Domain.SeedWork;

namespace RepFinance.Domain.Entities;

/// <summary>
/// A república or shared house: the tenant. Everything else (months, residents, rooms, rules) belongs to one house.
/// The people who can open it are its members; a person can be a member of many houses.
/// </summary>
public sealed class House : Entity, IAggregateRoot
{
    private readonly List<HouseMember> _members = [];

    public string Name { get; private set; }

    /// <summary>Short, URL-friendly name ("vai-da-nada"), unique across the platform.</summary>
    public string Slug { get; private set; }

    public DateTimeOffset CreatedAt { get; private set; }

    /// <summary>Main colour of the house's screens ("#RRGGBB"); null = RepFin's default.</summary>
    public string? PrimaryColor { get; private set; }

    /// <summary>Colour of the side menu ("#RRGGBB"); null = RepFin's default.</summary>
    public string? SidebarColor { get; private set; }

    /// <summary>Pix key residents pay to (chosen by the treasurer); null = no Pix in the bills.</summary>
    public string? PixKey { get; private set; }

    /// <summary>Who receives (as the bank shows it) and the city: both go in the Pix code.</summary>
    public string? PixReceiverName { get; private set; }
    public string? PixCity { get; private set; }

    public IReadOnlyCollection<HouseMember> Members => _members.AsReadOnly();

    /// <summary>
    /// The importer of one specific old spreadsheet (the república that started RepFin). Turned on by the platform
    /// admin for that house only; every other house imports through the RepFin template.
    /// </summary>
    public bool LegacySpreadsheetImport { get; private set; }

    public void AllowLegacySpreadsheetImport(bool allowed) => LegacySpreadsheetImport = allowed;

    public House(string name, string slug, DateTimeOffset createdAt)
    {
        Name = Guard.Against.NullOrWhiteSpace(name, nameof(name)).Trim();
        Slug = Guard.Against.NullOrWhiteSpace(slug, nameof(slug));
        CreatedAt = createdAt;
    }

    private House()
    {
        Name = null!;
        Slug = null!;
    }

    public void Rename(string name) => Name = Guard.Against.NullOrWhiteSpace(name, nameof(name)).Trim();

    /// <summary>The house's own colours, or back to the default with nulls.</summary>
    public void ChangeColors(string? primaryColor, string? sidebarColor)
    {
        PrimaryColor = Color(primaryColor, nameof(primaryColor));
        SidebarColor = Color(sidebarColor, nameof(sidebarColor));
    }

    private static string? Color(string? value, string name)
    {
        if (string.IsNullOrWhiteSpace(value)) return null;
        var color = value.Trim();
        if (color.Length != 7 || color[0] != '#' || !color[1..].All(char.IsAsciiHexDigit))
            throw new ArgumentException("Colours are written as #RRGGBB.", name);
        return color.ToLowerInvariant();
    }

    /// <summary>The Pix the residents pay to; an empty key turns it off.</summary>
    public void SetPix(string? key, string? receiverName, string? city)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            PixKey = PixReceiverName = PixCity = null;
            return;
        }

        if (key.Trim().Length > 77)
            throw new ArgumentException("A Pix key has at most 77 characters.", nameof(key));

        PixKey = key.Trim();
        PixReceiverName = Guard.Against.NullOrWhiteSpace(receiverName, nameof(receiverName)).Trim();
        PixCity = Guard.Against.NullOrWhiteSpace(city, nameof(city)).Trim();
    }

    public HouseRole? RoleOf(Guid userId) => _members.FirstOrDefault(m => m.UserId == userId)?.Role;

    public void AddMember(Guid userId, HouseRole role)
    {
        Guard.Against.Default(userId, nameof(userId));
        Guard.Against.EnumOutOfRange(role, nameof(role));

        if (_members.Any(m => m.UserId == userId))
            throw new DomainException("This person is already a member of the house.");

        _members.Add(new HouseMember(userId, role));
    }

    /// <summary>A guest becomes a resident once linked to a resident record (and back to guest when unlinked).</summary>
    public void ChangeRole(Guid userId, HouseRole role)
    {
        Guard.Against.EnumOutOfRange(role, nameof(role));
        var index = _members.FindIndex(m => m.UserId == userId);
        if (index < 0)
            throw new DomainException("This person is not a member of the house.");

        if (_members[index].Role == HouseRole.Treasurer && role != HouseRole.Treasurer && _members.Count(m => m.Role == HouseRole.Treasurer) == 1)
            throw new DomainException("A house needs at least one treasurer.");

        _members[index] = _members[index] with { Role = role };
    }

    public void RemoveMember(Guid userId)
    {
        var member = _members.FirstOrDefault(m => m.UserId == userId)
            ?? throw new DomainException("This person is not a member of the house.");

        if (member.Role == HouseRole.Treasurer && _members.Count(m => m.Role == HouseRole.Treasurer) == 1)
            throw new DomainException("A house needs at least one treasurer.");

        _members.Remove(member);
    }

    /// <summary>"Vai Da Nada!" → "vai-da-nada" (no accents, lowercase, dashes).</summary>
    public static string SlugFrom(string name)
    {
        var normalized = name.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var slug = new StringBuilder();
        foreach (var ch in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) == UnicodeCategory.NonSpacingMark) continue;
            if (char.IsAsciiLetterOrDigit(ch)) slug.Append(ch);
            else if (slug.Length > 0 && slug[^1] != '-') slug.Append('-');
        }

        var result = slug.ToString().Trim('-');
        return result.Length == 0 ? "casa" : result.Length > 60 ? result[..60].TrimEnd('-') : result;
    }
}

/// <summary>A person's access to one house.</summary>
public sealed record HouseMember(Guid UserId, HouseRole Role);
