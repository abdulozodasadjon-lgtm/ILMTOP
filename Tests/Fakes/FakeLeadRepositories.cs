using ILMTOP.Application.Interfaces;
using ILMTOP.Domain.Entities;
using ILMTOP.Domain.Filters;

namespace ILMTOP.Tests.Fakes;

internal sealed class InMemoryLeadRepository : ILeadRepository
{
    public List<Lead> Leads { get; } = [];
    public Func<string, bool> PromoCodeTaken { get; set; } = _ => false;

    public Task<bool> PromoCodeExistsAsync(string promoCode, CancellationToken cancellationToken = default) =>
        Task.FromResult(PromoCodeTaken(promoCode) || Leads.Any(lead => lead.PromoCode == promoCode));

    public Task<Lead> AddAsync(Lead lead, CancellationToken cancellationToken = default)
    {
        Leads.Add(lead);
        return Task.FromResult(lead);
    }

    public Task<IReadOnlyCollection<Lead>> GetAllAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyCollection<Lead>>(Leads.ToArray());

    public Task<IReadOnlyCollection<Lead>> GetForPartnerAsync(Guid partnerId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyCollection<Lead>>([]);

    public Task<IReadOnlyCollection<Lead>> GetForParentAsync(Guid parentId, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyCollection<Lead>>(Leads.Where(lead => lead.ParentId == parentId).ToArray());
}

internal sealed class FakeCatalogRepository(params string[] centerIds) : ICatalogRepository
{
    public Task<IReadOnlyCollection<Category>> GetCategoriesAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyCollection<Category>>([]);

    public Task<IReadOnlyCollection<EducationCenter>> SearchAsync(CenterFilter filter, CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyCollection<EducationCenter>>([]);

    public Task<bool> CenterExistsAsync(string centerId, CancellationToken cancellationToken = default) =>
        Task.FromResult(centerIds.Contains(centerId));
}
