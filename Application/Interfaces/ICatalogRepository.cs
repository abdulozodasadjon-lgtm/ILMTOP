using ILMTOP.Domain.Entities;
using ILMTOP.Domain.Filters;

namespace ILMTOP.Application.Interfaces;

public interface ICatalogRepository
{
    Task<IReadOnlyCollection<Category>> GetCategoriesAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyCollection<EducationCenter>> SearchAsync(CenterFilter filter, CancellationToken cancellationToken = default);
    Task<EducationCenter?> FindAsync(string centerId, CancellationToken cancellationToken = default);
    Task<bool> CenterExistsAsync(string centerId, CancellationToken cancellationToken = default);
}
