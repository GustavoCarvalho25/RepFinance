using RepFinance.Application.Common;
using RepFinance.Domain.Entities;
using RepFinance.Domain.Exceptions;
using RepFinance.Domain.Repositories;
using RepFinance.Domain.SeedWork;

namespace RepFinance.Application.ImportRules;

public sealed class ImportRuleService(IImportRuleRepository rules, IUnitOfWork unitOfWork)
{
    public async Task<IReadOnlyList<ImportRuleDto>> ListAsync(CancellationToken cancellationToken = default) =>
        (await rules.ListAsync(cancellationToken)).Select(ImportRuleDto.From).ToList();

    public async Task<ImportRuleDto> CreateAsync(SaveImportRuleRequest request, CancellationToken cancellationToken = default)
    {
        var rule = new ImportRule(request.Pattern, request.Category, request.Description, request.Ignore);
        await EnsureUniqueAsync(rule.Pattern, exceptId: null, cancellationToken);

        rules.Add(rule);
        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ImportRuleDto.From(rule);
    }

    public async Task<ImportRuleDto> UpdateAsync(Guid id, SaveImportRuleRequest request, CancellationToken cancellationToken = default)
    {
        var rule = await FindAsync(id, cancellationToken);

        rule.Update(request.Pattern, request.Category, request.Description, request.Ignore);
        await EnsureUniqueAsync(rule.Pattern, exceptId: id, cancellationToken);

        await unitOfWork.SaveChangesAsync(cancellationToken);
        return ImportRuleDto.From(rule);
    }

    public async Task DeleteAsync(Guid id, CancellationToken cancellationToken = default)
    {
        rules.Remove(await FindAsync(id, cancellationToken));
        await unitOfWork.SaveChangesAsync(cancellationToken);
    }

    private async Task EnsureUniqueAsync(string pattern, Guid? exceptId, CancellationToken cancellationToken)
    {
        var existing = await rules.ListAsync(cancellationToken);
        if (existing.Any(r => r.Pattern == pattern && r.Id != exceptId))
            throw new DomainException($"There is already a rule for \"{pattern}\".");
    }

    private async Task<ImportRule> FindAsync(Guid id, CancellationToken cancellationToken) =>
        await rules.GetByIdAsync(id, cancellationToken)
        ?? throw new NotFoundException($"Import rule {id} was not found.");
}
