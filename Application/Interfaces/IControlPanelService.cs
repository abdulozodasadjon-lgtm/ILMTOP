using ILMTOP.Application.Common;

namespace ILMTOP.Application.Interfaces;

/// <summary>Данные для «Панели контроля» администраторов: сводка, центры, заявки, отзывы.</summary>
public interface IControlPanelService
{
    Task<ServiceResult> GetOverviewAsync(CancellationToken cancellationToken);
    Task<ServiceResult> GetCentersAsync(PageRequest page, string? search, bool? verified, CancellationToken cancellationToken);
    Task<ServiceResult> SetCenterVerifiedAsync(string centerId, bool verified, CancellationToken cancellationToken);
    Task<ServiceResult> GetLeadsAsync(PageRequest page, string? status, string? search, CancellationToken cancellationToken);
    Task<ServiceResult> GetReviewsAsync(PageRequest page, int? maxRating, CancellationToken cancellationToken);
}
