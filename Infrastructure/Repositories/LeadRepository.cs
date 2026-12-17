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
}
