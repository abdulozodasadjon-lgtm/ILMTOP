using ILMTOP.Application.Common;
using ILMTOP.Application.DTOs;

namespace ILMTOP.Application.Interfaces;

public interface ILeadWorkflowService
{
    Task<ServiceResult> CreateForUserAsync(Guid userId, LeadRequest request, CancellationToken cancellationToken);
    Task<ServiceResult> GetParentLeadsAsync(Guid parentId, CancellationToken cancellationToken);
    Task<ServiceResult> GetPartnerLeadsAsync(Guid partnerId, string? status, CancellationToken cancellationToken);
    Task<ServiceResult> GetAllLeadsAsync(PageRequest page, CancellationToken cancellationToken);
    Task<ServiceResult> ChangeStatusAsync(Guid partnerId, Guid leadId, ChangeLeadStatusRequest request, CancellationToken cancellationToken);
}
