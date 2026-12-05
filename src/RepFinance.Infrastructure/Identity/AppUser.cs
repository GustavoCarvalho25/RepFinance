using Microsoft.AspNetCore.Identity;

namespace RepFinance.Infrastructure.Identity;

public enum UserStatus
{
    /// <summary>Signed up and waits for a platform admin to let them in.</summary>
    Pending = 1,
    Active = 2,
    Blocked = 3
}

/// <summary>
/// A person who can sign in (ASP.NET Core Identity, in our own database). Who they are in each house
/// lives in the house's members; this only knows the login and the platform-wide flags.
/// </summary>
public sealed class AppUser : IdentityUser<Guid>
{
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>Sees and manages every house and every account.</summary>
    public bool IsPlatformAdmin { get; set; }

    public UserStatus Status { get; set; } = UserStatus.Pending;

    public DateTimeOffset CreatedAt { get; set; }
}
