using ILMTOP.Application.Interfaces;
using ILMTOP.Domain.Entities;
using ILMTOP.Domain.Filters;
using ILMTOP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ILMTOP.Infrastructure.Repositories;

public sealed class CatalogRepository(AppDbContext dbContext) : ICatalogRepository
{
    public async Task<IReadOnlyCollection<Category>> GetCategoriesAsync(CancellationToken cancellationToken = default) =>
        await dbContext.Categories.AsNoTracking().OrderBy(x => x.Id).ToArrayAsync(cancellationToken);

    public async Task<IReadOnlyCollection<EducationCenter>> SearchAsync(
        CenterFilter filter,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.Centers.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(filter.Category))
            query = query.Where(x => EF.Functions.ILike(x.Category, $"%{filter.Category}%"));
        if (!string.IsNullOrWhiteSpace(filter.District))
            query = query.Where(x => EF.Functions.ILike(x.District, $"%{filter.District}%"));
        if (filter.ChildAge is int age)
            query = query.Where(x => x.AgeMin <= age && x.AgeMax >= age);

        return await query.OrderByDescending(x => x.Rating).ToArrayAsync(cancellationToken);
    }

    public Task<bool> CenterExistsAsync(string centerId, CancellationToken cancellationToken = default) =>
        dbContext.Centers.AnyAsync(x => x.Id == centerId, cancellationToken);
}
