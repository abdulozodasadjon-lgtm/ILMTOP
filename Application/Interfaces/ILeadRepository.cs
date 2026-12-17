using ILMTOP.Domain.Entities;

namespace ILMTOP.Application.Interfaces;

public interface ILeadRepository
{
    Task<bool> PromoCodeExistsAsync(string promoCode, CancellationToken cancellationToken = default);
    Task<Lead> AddAsync(Lead lead, CancellationToken cancellationToken = default);
    Task<IReadOnlyCollection<Lead>> GetAllAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyCollection<Lead>> GetForPartnerAsync(Guid partnerId, CancellationToken cancellationToken = default);
    Task<IReadOnlyCollection<Lead>> GetForParentAsync(Guid parentId, CancellationToken cancellationToken = default);
}
