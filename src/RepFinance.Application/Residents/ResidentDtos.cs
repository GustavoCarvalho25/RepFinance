using RepFinance.Domain.Entities;

namespace RepFinance.Application.Residents;

public sealed record ResidentDto(Guid Id, string Name, bool IsActive)
{
    public static ResidentDto From(Resident resident) => new(resident.Id, resident.Name, resident.IsActive);
}

public sealed record CreateResidentRequest(string Name);

public sealed record RenameResidentRequest(string Name);
