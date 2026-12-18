using ILMTOP.Application.Common;
using ILMTOP.Application.Interfaces;
using ILMTOP.Domain.Entities;
using ILMTOP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ILMTOP.Infrastructure.Services;

public sealed class ControlPanelService(AppDbContext db, TimeProvider clock) : IControlPanelService
{
    private const int ChartDays = 14;

    public async Task<ServiceResult> GetOverviewAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow();
        var weekAgo = now.AddDays(-7);
        var chartStart = new DateTimeOffset(now.UtcDateTime.Date.AddDays(-(ChartDays - 1)), TimeSpan.Zero);

        var usersByRole = await db.Users.AsNoTracking()
            .GroupBy(user => user.Role)
            .Select(group => new { role = group.Key, count = group.Count() })
            .ToArrayAsync(cancellationToken);
        var blockedUsers = await db.Users.CountAsync(user => !user.IsActive, cancellationToken);
        var newUsers = await db.Users.CountAsync(user => user.CreatedAt >= weekAgo, cancellationToken);

        var centers = await db.Centers.AsNoTracking()
            .GroupBy(_ => 1)
            .Select(group => new
            {
                total = group.Count(),
                verified = group.Count(center => center.Verified),
                withOwner = group.Count(center => center.OwnerId != null),
                withoutPhoto = group.Count(center => center.Image == ""),
                withoutPhone = group.Count(center => center.Phone == null || center.Phone == "")
            })
            .SingleOrDefaultAsync(cancellationToken);

        var leadsByStatus = await db.Leads.AsNoTracking()
            .GroupBy(lead => lead.Status)
            .Select(group => new { status = group.Key, count = group.Count() })
            .ToArrayAsync(cancellationToken);
        var recentLeadTimes = await db.Leads.AsNoTracking()
            .Where(lead => lead.CreatedAt >= chartStart)
            .Select(lead => lead.CreatedAt)
            .ToArrayAsync(cancellationToken);
        var leadsPerDay = Enumerable.Range(0, ChartDays)
            .Select(offset => DateOnly.FromDateTime(chartStart.UtcDateTime.AddDays(offset)))
            .Select(day => new
            {
                date = day,
                count = recentLeadTimes.Count(time => DateOnly.FromDateTime(time.UtcDateTime) == day)
            })
            .ToArray();

        var reviewStats = await db.Reviews.AsNoTracking()
            .GroupBy(_ => 1)
            .Select(group => new
            {
                total = group.Count(),
                average = group.Average(review => (double)review.Rating),
                lastWeek = group.Count(review => review.CreatedAt >= weekAgo),
                low = group.Count(review => review.Rating <= 2)
            })
            .SingleOrDefaultAsync(cancellationToken);

        var topCenters = await db.Centers.AsNoTracking()
            .Select(center => new
            {
                center.Id,
                center.Name,
                center.Rating,
                center.Reviews,
                leads = db.Leads.Count(lead => lead.CenterId == center.Id),
                leadsWeek = db.Leads.Count(lead => lead.CenterId == center.Id && lead.CreatedAt >= weekAgo)
            })
            .OrderByDescending(center => center.leads)
            .ThenBy(center => center.Name)
            .Take(5)
            .ToArrayAsync(cancellationToken);

        var pending = new
        {
            centerApplications = await db.CenterApplications.CountAsync(item => item.Status == CenterRequestStatus.Pending, cancellationToken),
            adminApplications = await db.AdminRoleApplications.CountAsync(item => item.Status == CenterRequestStatus.Pending, cancellationToken),
            disputedLeads = await db.Leads.CountAsync(lead => lead.Status == LeadStatus.Dispute, cancellationToken),
            newLeads = await db.Leads.CountAsync(lead => lead.Status == LeadStatus.New, cancellationToken)
        };

        return ServiceResult.Ok(new
        {
            generatedAt = now,
            users = new
            {
                total = usersByRole.Sum(item => item.count),
                blocked = blockedUsers,
                lastWeek = newUsers,
                byRole = Enum.GetValues<UserRole>().ToDictionary(
                    role => role.ToString(),
                    role => usersByRole.FirstOrDefault(item => item.role == role)?.count ?? 0)
            },
            centers = centers ?? new { total = 0, verified = 0, withOwner = 0, withoutPhoto = 0, withoutPhone = 0 },
            leads = new
            {
                total = leadsByStatus.Sum(item => item.count),
                lastWeek = recentLeadTimes.Count(time => time >= weekAgo),
                byStatus = Enum.GetValues<LeadStatus>().ToDictionary(
                    status => status.ToString(),
                    status => leadsByStatus.FirstOrDefault(item => item.status == status)?.count ?? 0),
                perDay = leadsPerDay
            },
            reviews = new
            {
                total = reviewStats?.total ?? 0,
                average = reviewStats is null ? 0 : Math.Round(reviewStats.average, 2),
                lastWeek = reviewStats?.lastWeek ?? 0,
                low = reviewStats?.low ?? 0
            },
            pending,
            topCenters
        });
    }

    public async Task<ServiceResult> GetCentersAsync(PageRequest page, string? search, bool? verified, CancellationToken cancellationToken)
    {
        var weekAgo = clock.GetUtcNow().AddDays(-7);
        var query = db.Centers.AsNoTracking();
        if (verified.HasValue)
            query = query.Where(center => center.Verified == verified.Value);
        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = "%" + EscapeLike(search.Trim()) + "%";
            query = query.Where(center =>
                EF.Functions.ILike(center.Name, pattern, "\\") ||
                EF.Functions.ILike(center.District, pattern, "\\") ||
                EF.Functions.ILike(center.Category, pattern, "\\"));
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderBy(center => center.Name)
            .ThenBy(center => center.Id)
            .Skip(page.Skip)
            .Take(page.PageSize)
            .Select(center => new
            {
                center.Id,
                center.Name,
                center.Category,
                center.District,
                center.Verified,
                center.Rating,
                center.Reviews,
                center.Phone,
                hasPhoto = center.Image != "",
                ownerName = db.Users.Where(user => user.Id == center.OwnerId).Select(user => user.FullName).FirstOrDefault(),
                ownerPhone = db.Users.Where(user => user.Id == center.OwnerId).Select(user => user.Phone).FirstOrDefault(),
                leads = db.Leads.Count(lead => lead.CenterId == center.Id),
                leadsWeek = db.Leads.Count(lead => lead.CenterId == center.Id && lead.CreatedAt >= weekAgo),
                newLeads = db.Leads.Count(lead => lead.CenterId == center.Id && lead.Status == LeadStatus.New)
            })
            .ToArrayAsync(cancellationToken);
        return ServiceResult.Ok(new PagedValue(items, total));
    }

    public async Task<ServiceResult> SetCenterVerifiedAsync(string centerId, bool verified, CancellationToken cancellationToken)
    {
        var center = await db.Centers.SingleOrDefaultAsync(item => item.Id == centerId, cancellationToken);
        if (center is null)
            return ServiceResult.NotFound();
        center.SetVerified(verified);
        await db.SaveChangesAsync(cancellationToken);
        return ServiceResult.Ok(new { center.Id, center.Verified });
    }

    public async Task<ServiceResult> GetLeadsAsync(PageRequest page, string? status, string? search, CancellationToken cancellationToken)
    {
        var query = db.Leads.AsNoTracking();
        if (!string.IsNullOrWhiteSpace(status))
        {
            if (!Enum.TryParse<LeadStatus>(status, true, out var parsed) || !Enum.IsDefined(parsed))
                return ServiceResult.BadRequest("Неизвестный статус заявки");
            query = query.Where(lead => lead.Status == parsed);
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            var pattern = "%" + EscapeLike(search.Trim()) + "%";
            query = query.Where(lead =>
                EF.Functions.ILike(lead.PromoCode, pattern, "\\") ||
                EF.Functions.ILike(lead.ParentName, pattern, "\\") ||
                EF.Functions.ILike(lead.Phone, pattern, "\\") ||
                db.Centers.Any(center => center.Id == lead.CenterId && EF.Functions.ILike(center.Name, pattern, "\\")));
        }

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(lead => lead.CreatedAt)
            .ThenBy(lead => lead.Id)
            .Skip(page.Skip)
            .Take(page.PageSize)
            .Select(lead => new
            {
                lead.Id,
                lead.PromoCode,
                lead.CenterId,
                centerName = db.Centers.Where(center => center.Id == lead.CenterId).Select(center => center.Name).FirstOrDefault(),
                lead.Course,
                lead.ParentName,
                lead.ChildAge,
                lead.Phone,
                status = lead.Status.ToString(),
                lead.CreatedAt,
                lead.StatusChangedAt
            })
            .ToArrayAsync(cancellationToken);
        return ServiceResult.Ok(new PagedValue(items, total));
    }

    public async Task<ServiceResult> GetReviewsAsync(PageRequest page, int? maxRating, CancellationToken cancellationToken)
    {
        var query = db.Reviews.AsNoTracking();
        if (maxRating is >= 1 and <= 5)
            query = query.Where(review => review.Rating <= maxRating.Value);

        var total = await query.CountAsync(cancellationToken);
        var items = await query
            .OrderByDescending(review => review.UpdatedAt ?? review.CreatedAt)
            .ThenBy(review => review.Id)
            .Skip(page.Skip)
            .Take(page.PageSize)
            .Select(review => new
            {
                review.Id,
                review.CenterId,
                centerName = db.Centers.Where(center => center.Id == review.CenterId).Select(center => center.Name).FirstOrDefault(),
                authorName = db.Users.Where(user => user.Id == review.AuthorId).Select(user => user.FullName).FirstOrDefault(),
                review.Rating,
                review.Text,
                review.CreatedAt,
                review.UpdatedAt
            })
            .ToArrayAsync(cancellationToken);
        return ServiceResult.Ok(new PagedValue(items, total));
    }

    private static string EscapeLike(string value) =>
        value.Replace("\\", "\\\\").Replace("%", "\\%").Replace("_", "\\_");
}
