using RepFinance.Application.Common;
using RepFinance.Domain.Entities;
using RepFinance.Domain.Repositories;
using RepFinance.Domain.SeedWork;

namespace RepFinance.Application.Residents;

public sealed class ResidentService(IResidentRepository residents, IUnitOfWork unitOfWork)
{
    public async Task<IReadOnlyList<ResidentDto>> ListAsync(bool onlyActive, CancellationToken cancellationToken = default) =>
        (await residents.ListAsync(onlyActive, cancellationToken)).Select(ResidentDto.From).ToList();

    public async Task<ResidentDto> GetAsync(Guid id, CancellationToken cancellationToken = default) =>
        ResidentDto.From(await FindAsync(id, cancellationToken));

    public async Task<ResidentDto> CreateAsync(CreateResidentRequest request, CancellationToken cancellationToken = default)
    {
        var resident = new Resident(request.Name);

        residents.Add(resident);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return ResidentDto.From(resident);
    }

    public async Task<ResidentDto> UpdateAsync(Guid id, UpdateResidentRequest request, CancellationToken cancellationToken = default)
    {
        var resident = await FindAsync(id, cancellationToken);

        resident.Rename(request.Name);
        resident.SetStatementName(request.StatementName);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return ResidentDto.From(resident);
    }

    public async Task<ResidentDto> DeactivateAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var resident = await FindAsync(id, cancellationToken);

        resident.Deactivate();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return ResidentDto.From(resident);
    }

    public async Task<ResidentDto> ReactivateAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var resident = await FindAsync(id, cancellationToken);

        resident.Reactivate();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return ResidentDto.From(resident);
    }

    private async Task<Resident> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await residents.GetByIdAsync(id, cancellationToken)
        ?? throw new NotFoundException($"Resident {id} was not found.");
}
