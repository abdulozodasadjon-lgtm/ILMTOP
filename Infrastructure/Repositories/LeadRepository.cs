using ILMTOP.Application.Interfaces;
using ILMTOP.Domain.Entities;
using ILMTOP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ILMTOP.Infrastructure.Repositories;

public sealed class LeadRepository(AppDbContext dbContext) : ILeadRepository
{
    public Task<bool> PromoCodeExistsAsync(string promoCode, CancellationToken cancellationToken = default) =>
        dbContext.Leads.AnyAsync(x => x.PromoCode == promoCode, cancellationToken);

    public async Task<Lead> AddAsync(Lead lead, CancellationToken cancellationToken = default)
    {
        dbContext.Leads.Add(lead);
        await dbContext.SaveChangesAsync(cancellationToken);
        return lead;
    }

    public async Task<IReadOnlyCollection<Lead>> GetAllAsync(CancellationToken cancellationToken = default) =>
        await dbContext.Leads.AsNoTracking().OrderByDescending(x => x.CreatedAt).ToArrayAsync(cancellationToken);

    public async Task<IReadOnlyCollection<Lead>> GetForPartnerAsync(
        Guid partnerId,
        CancellationToken cancellationToken = default) =>
        await dbContext.Leads
            .AsNoTracking()
            .Where(lead => dbContext.Centers.Any(center => center.Id == lead.CenterId && center.OwnerId == partnerId))
            .OrderByDescending(x => x.CreatedAt)
            .ToArrayAsync(cancellationToken);

    public async Task<IReadOnlyCollection<Lead>> GetForParentAsync(
        Guid parentId,
        CancellationToken cancellationToken = default) =>
        await dbContext.Leads
            .AsNoTracking()
            .Where(lead => lead.ParentId == parentId)
            .OrderByDescending(x => x.CreatedAt)
            .ToArrayAsync(cancellationToken);
}
