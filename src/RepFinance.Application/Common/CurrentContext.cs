namespace RepFinance.Application.Common;

/// <summary>
/// The house the current request works on (from the URL /api/houses/{houseId}/...).
/// The database only shows and saves data of this house; with no house, house data is simply not visible.
/// </summary>
public interface ICurrentHouse
{
    Guid? HouseId { get; }

    /// <summary>Also show months deleted by a treasurer (only the platform admin's screen turns this on).</summary>
    bool IncludeDeletedMonths => false;
}

/// <summary>Who is calling: the signed-in person, or nobody.</summary>
public interface ICurrentUser
{
    Guid? UserId { get; }
    bool IsPlatformAdmin { get; }
}

/// <summary>Filled once per request by the API (after checking access); read by the database and the use cases.</summary>
public sealed class RequestContext : ICurrentHouse, ICurrentUser
{
    public Guid? HouseId { get; set; }

    public bool IncludeDeletedMonths { get; set; }

    /// <summary>The caller's role in <see cref="HouseId"/> (null for a platform admin who is not a member).</summary>
    public Domain.Enums.HouseRole? HouseRole { get; set; }
    public Guid? UserId { get; set; }
    public bool IsPlatformAdmin { get; set; }
}

public sealed class ForbiddenException(string message) : Exception(message);

/// <summary>Sends e-mail (password reset). Without SMTP configured, the message only goes to the log.</summary>
public interface IEmailSender
{
    Task SendAsync(string to, string subject, string htmlBody, CancellationToken cancellationToken = default);
}
