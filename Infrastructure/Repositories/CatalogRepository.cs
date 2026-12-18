using ILMTOP.Application.Interfaces;
using ILMTOP.Domain.Entities;
using ILMTOP.Domain.Filters;
using ILMTOP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ILMTOP.Infrastructure.Repositories;

public sealed class CatalogRepository(AppDbContext dbContext) : ICatalogRepository
{
    public async Task<IReadOnlyCollection<Category>> GetCategoriesAsync(CancellationToken cancellationToken = default) =>
        await dbContext.Categories.AsNoTracking()
            .OrderBy(x => x.Id)
            .Select(x => new Category
            {
                Id = x.Id,
                NameRu = x.NameRu,
                NameTj = x.NameTj,
                Icon = x.Icon,
                Slug = x.Slug,
                // Реальное количество центров вместо захардкоженного числа из начальных данных.
                Count = dbContext.Centers.Count(center => center.Category == x.NameRu)
            })
            .ToArrayAsync(cancellationToken);

    public async Task<IReadOnlyCollection<EducationCenter>> SearchAsync(
        CenterFilter filter,
        CancellationToken cancellationToken = default)
    {
        var query = dbContext.Centers.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(filter.Category))
            query = query.Where(x => EF.Functions.ILike(x.Category, $"%{EscapeLikePattern(filter.Category.Trim())}%", "\\"));
        if (!string.IsNullOrWhiteSpace(filter.District))
            query = query.Where(x => EF.Functions.ILike(x.District, $"%{EscapeLikePattern(filter.District.Trim())}%", "\\"));
        if (filter.ChildAge is int age)
            query = query.Where(x => x.AgeMin <= age && x.AgeMax >= age);

        return await query
            .OrderByDescending(x => x.Rating)
            .ThenByDescending(x => x.Reviews)
            .ThenBy(x => x.Name)
            .ToArrayAsync(cancellationToken);
    }

    private static string EscapeLikePattern(string value) =>
        value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");

    public Task<EducationCenter?> FindAsync(string centerId, CancellationToken cancellationToken = default) =>
        dbContext.Centers.AsNoTracking().SingleOrDefaultAsync(x => x.Id == centerId, cancellationToken);

    public Task<bool> CenterExistsAsync(string centerId, CancellationToken cancellationToken = default) =>
        dbContext.Centers.AnyAsync(x => x.Id == centerId, cancellationToken);
}
