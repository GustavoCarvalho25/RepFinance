using RepFinance.Domain.Entities;

namespace RepFinance.Application.Residents;

/// <param name="StatementName">How the name shows up in the bank statement Pix; used to recognise payments.</param>
/// <param name="HasAccess">The resident accepted an invite and signs in to the portal.</param>
public sealed record ResidentDto(Guid Id, string Name, bool IsActive, string? StatementName, bool HasAccess = false)
{
    public static ResidentDto From(Resident resident) =>
        new(resident.Id, resident.Name, resident.IsActive, resident.StatementName, resident.UserId is not null);
}

public sealed record CreateResidentRequest(string Name);

/// <param name="StatementName">Optional. E.g. "MARIA S OLIVEIRA", when the bank shortens or changes the name.</param>
public sealed record UpdateResidentRequest(string Name, string? StatementName = null);
