using ILMTOP.Application.Common;
using ILMTOP.Application.DTOs;
using ILMTOP.Application.Interfaces;
using ILMTOP.Application.Services;
using ILMTOP.Domain.Entities;
using ILMTOP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ILMTOP.Infrastructure.Services;

public sealed class LeadWorkflowService(AppDbContext db, LeadService leadService, INotificationQueue notifications) : ILeadWorkflowService
{
    public async Task<ServiceResult> CreateForUserAsync(Guid userId, LeadRequest request, CancellationToken cancellationToken)
    {
        var account = await db.Users.AsNoTracking()
            .SingleOrDefaultAsync(candidate => candidate.Id == userId && candidate.IsActive, cancellationToken);
        if (account is null)
            return ServiceResult.Unauthorized();

        // Заявку всегда оформляем на родителя: ученик записывается только через подтверждённого родителя.
        AppUser? parent = account.Role switch
        {
            UserRole.Parent => account,
            UserRole.Student when account.ParentId.HasValue => await db.Users.AsNoTracking().SingleOrDefaultAsync(
                candidate => candidate.Id == account.ParentId.Value &&
                             candidate.Role == UserRole.Parent &&
                             candidate.IsActive,
                cancellationToken),
            _ => null
        };
        if (parent is null)
            return new ServiceResult(ServiceResultKind.Forbidden, new
            {
                message = account.Role == UserRole.Student
                    ? "Сначала отправьте запрос родителю и дождитесь подтверждения."
                    : "Записаться могут только родители и ученики, связанные с родителем."
            });

        try
        {
            var response = await leadService.CreateAsync(
                request with { ParentName = parent.FullName, Phone = parent.Phone },
                parent.Id,
                cancellationToken);
            notifications.Enqueue(new NewLeadNotification(response.Id));
            return ServiceResult.Ok(response);
        }
        catch (ArgumentException exception)
        {
            return ServiceResult.BadRequest(exception.Message);
        }
        catch (InvalidOperationException exception)
        {
            return ServiceResult.Conflict(exception.Message);
        }
    }

    public async Task<ServiceResult> GetParentLeadsAsync(Guid parentId, CancellationToken cancellationToken) =>
        ServiceResult.Ok(await ProjectLeads(db.Leads.AsNoTracking().Where(lead => lead.ParentId == parentId))
            .ToArrayAsync(cancellationToken));

    public async Task<ServiceResult> GetPartnerLeadsAsync(Guid partnerId, string? status, CancellationToken cancellationToken)
    {
        var query = db.Leads.AsNoTracking()
            .Where(lead => db.Centers.Any(center => center.Id == lead.CenterId && center.OwnerId == partnerId));
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<LeadStatus>(status, true, out var parsed) || !Enum.IsDefined(parsed))
                return ServiceResult.BadRequest("Неизвестный статус заявки");
            query = query.Where(lead => lead.Status == parsed);
        }
        return ServiceResult.Ok(await ProjectLeads(query).ToArrayAsync(cancellationToken));
    }

    public async Task<ServiceResult> GetAllLeadsAsync(PageRequest page, CancellationToken cancellationToken)
    {
        var query = db.Leads.AsNoTracking();
        var total = await query.CountAsync(cancellationToken);
        var leads = await ProjectLeads(query).Skip(page.Skip).Take(page.PageSize).ToArrayAsync(cancellationToken);
        return ServiceResult.Ok(new PagedValue(leads, total));
    }

    public async Task<ServiceResult> ChangeStatusAsync(
        Guid partnerId,
        Guid leadId,
        ChangeLeadStatusRequest request,
        CancellationToken cancellationToken)
    {
        if (!Enum.TryParse<LeadStatus>(request.Status, true, out var status) ||
            !Lead.CenterSettableStatuses.Contains(status))
            return ServiceResult.BadRequest("Центр может выставить статусы: Confirmed, Visited, NoAnswer, Rejected");

        var lead = await db.Leads.SingleOrDefaultAsync(
            item => item.Id == leadId &&
                    db.Centers.Any(center => center.Id == item.CenterId && center.OwnerId == partnerId),
            cancellationToken);
        if (lead is null)
            return ServiceResult.NotFound();
        if (lead.Status == status)
            return ServiceResult.Ok(new { lead.Id, status = lead.Status.ToString(), lead.StatusChangedAt });

        lead.ChangeStatus(status);
        await db.SaveChangesAsync(cancellationToken);
        notifications.Enqueue(new LeadStatusChangedNotification(lead.Id));
        return ServiceResult.Ok(new { lead.Id, status = lead.Status.ToString(), lead.StatusChangedAt });
    }

    private IQueryable<LeadView> ProjectLeads(IQueryable<Lead> leads) =>
        leads.OrderByDescending(lead => lead.CreatedAt)
            .Select(lead => new LeadView(
                lead.Id,
                lead.PromoCode,
                lead.CenterId,
                db.Centers.Where(center => center.Id == lead.CenterId).Select(center => center.Name).FirstOrDefault(),
                lead.Course,
                lead.ParentName,
                lead.ChildAge,
                lead.Phone,
                lead.Comment,
                lead.Status.ToString(),
                lead.CreatedAt,
                lead.StatusChangedAt));

    private sealed record LeadView(
        Guid Id,
        string PromoCode,
        string CenterId,
        string? CenterName,
        string Course,
        string ParentName,
        int ChildAge,
        string Phone,
        string? Comment,
        string Status,
        DateTimeOffset CreatedAt,
        DateTimeOffset? StatusChangedAt);
}
