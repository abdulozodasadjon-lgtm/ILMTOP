using ILMTOP.Application.Interfaces;
using ILMTOP.Domain.Entities;
using ILMTOP.Domain.Filters;

namespace ILMTOP.Application.Services;

public sealed class CatalogService(ICatalogRepository repository)
{
    public Task<IReadOnlyCollection<Category>> GetCategoriesAsync(CancellationToken cancellationToken = default) =>
        repository.GetCategoriesAsync(cancellationToken);

    public Task<IReadOnlyCollection<EducationCenter>> SearchAsync(CenterFilter filter, CancellationToken cancellationToken = default) =>
        repository.SearchAsync(filter, cancellationToken);

    public Task<EducationCenter?> FindAsync(string centerId, CancellationToken cancellationToken = default) =>
        repository.FindAsync(centerId, cancellationToken);

    public Task<bool> CenterExistsAsync(string centerId, CancellationToken cancellationToken = default) =>
        repository.CenterExistsAsync(centerId, cancellationToken);
}
