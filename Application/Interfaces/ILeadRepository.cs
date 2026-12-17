using ILMTOP.Domain.Entities;

namespace ILMTOP.Application.Interfaces;

public interface ILeadRepository
{
    Task<bool> PromoCodeExistsAsync(string promoCode, CancellationToken cancellationToken = default);
    Task<Lead> AddAsync(Lead lead, CancellationToken cancellationToken = default);
}
