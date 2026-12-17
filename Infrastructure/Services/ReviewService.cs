using ILMTOP.Application.Common;
using ILMTOP.Application.DTOs;
using ILMTOP.Application.Interfaces;
using ILMTOP.Domain.Entities;
using ILMTOP.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace ILMTOP.Infrastructure.Services;

/// <summary>
/// Отзывы пишут только те, кто реально связан с центром: родитель с заявкой в этот центр
/// (или ребёнком, подключённым к нему) и ученик, чей родитель оставлял заявку или который подключён к центру.
/// Рейтинг центра пересчитывается из отзывов, а не задаётся вручную.
/// </summary>
public sealed class ReviewService(AppDbContext db) : IReviewService
{
    public async Task<ServiceResult> GetForCenterAsync(string centerId, Guid? viewerId, CancellationToken cancellationToken)
    {
        var center = await db.Centers.AsNoTracking()
            .Where(item => item.Id == centerId)
            .Select(item => new { item.Rating, item.Reviews })
            .SingleOrDefaultAsync(cancellationToken);
        if (center is null)
            return ServiceResult.NotFound("Учебный центр не найден");

        var reviews = await db.Reviews.AsNoTracking()
            .Where(review => review.CenterId == centerId)
            .OrderByDescending(review => review.CreatedAt)
            .Take(100)
            .Join(db.Users.AsNoTracking(),
                review => review.AuthorId,
                author => author.Id,
                (review, author) => new { review, authorName = author.FullName })
            .ToArrayAsync(cancellationToken);

        var canReview = viewerId.HasValue && await CanReviewAsync(viewerId.Value, centerId, cancellationToken);
        return ServiceResult.Ok(new
        {
            rating = center.Rating,
            count = center.Reviews,
            canReview,
            items = reviews.Select(item => new
            {
                item.review.Id,
                author = ShortName(item.authorName),
                item.review.Rating,
                item.review.Text,
                item.review.CreatedAt,
                item.review.UpdatedAt,
                mine = viewerId.HasValue && item.review.AuthorId == viewerId.Value
            })
        });
    }

    public async Task<ServiceResult> UpsertAsync(Guid authorId, string centerId, ReviewRequest request, CancellationToken cancellationToken)
    {
        var error = Review.Validate(request.Rating, request.Text);
        if (error is not null)
            return ServiceResult.BadRequest(error);
        var center = await db.Centers.SingleOrDefaultAsync(item => item.Id == centerId, cancellationToken);
        if (center is null)
            return ServiceResult.NotFound("Учебный центр не найден");
        if (!await CanReviewAsync(authorId, centerId, cancellationToken))
            return new ServiceResult(ServiceResultKind.Forbidden, new
            {
                message = "Отзыв можно оставить после заявки в этот центр или подключения ребёнка к нему."
            });

        var review = await db.Reviews.SingleOrDefaultAsync(
            item => item.CenterId == centerId && item.AuthorId == authorId,
            cancellationToken);
        var created = review is null;
        if (review is null)
        {
            review = new Review { CenterId = centerId, AuthorId = authorId };
            db.Reviews.Add(review);
        }
        review.Update(request.Rating, request.Text);
        await db.SaveChangesAsync(cancellationToken);
        await RecalculateRatingAsync(center, cancellationToken);

        var body = new { review.Id, review.Rating, review.Text, centerRating = center.Rating, centerReviews = center.Reviews };
        return created
            ? ServiceResult.Created($"/api/centers/{centerId}/reviews", body)
            : ServiceResult.Ok(body);
    }

    public async Task<ServiceResult> DeleteOwnAsync(Guid authorId, string centerId, CancellationToken cancellationToken)
    {
        var review = await db.Reviews.SingleOrDefaultAsync(
            item => item.CenterId == centerId && item.AuthorId == authorId,
            cancellationToken);
        return review is null ? ServiceResult.NotFound() : await RemoveAsync(review, cancellationToken);
    }

    public async Task<ServiceResult> DeleteAsAdminAsync(Guid reviewId, CancellationToken cancellationToken)
    {
        var review = await db.Reviews.SingleOrDefaultAsync(item => item.Id == reviewId, cancellationToken);
        return review is null ? ServiceResult.NotFound() : await RemoveAsync(review, cancellationToken);
    }

    private async Task<ServiceResult> RemoveAsync(Review review, CancellationToken cancellationToken)
    {
        db.Reviews.Remove(review);
        await db.SaveChangesAsync(cancellationToken);
        var center = await db.Centers.SingleAsync(item => item.Id == review.CenterId, cancellationToken);
        await RecalculateRatingAsync(center, cancellationToken);
        return ServiceResult.NoContent();
    }

    private async Task RecalculateRatingAsync(EducationCenter center, CancellationToken cancellationToken)
    {
        var stats = await db.Reviews.AsNoTracking()
            .Where(review => review.CenterId == center.Id)
            .GroupBy(review => review.CenterId)
            .Select(group => new { Count = group.Count(), Average = group.Average(review => (double)review.Rating) })
            .SingleOrDefaultAsync(cancellationToken);
        center.SetRating(stats?.Average ?? 0, stats?.Count ?? 0);
        await db.SaveChangesAsync(cancellationToken);
    }

    private async Task<bool> CanReviewAsync(Guid userId, string centerId, CancellationToken cancellationToken)
    {
        var user = await db.Users.AsNoTracking()
            .Where(account => account.Id == userId && account.IsActive)
            .Select(account => new { account.Role, account.ParentId })
            .SingleOrDefaultAsync(cancellationToken);
        if (user is null)
            return false;

        return user.Role switch
        {
            UserRole.Parent => await db.Leads.AnyAsync(
                                   lead => lead.CenterId == centerId && lead.ParentId == userId, cancellationToken) ||
                               await db.CenterStudentEnrollments.AnyAsync(
                                   enrollment => enrollment.CenterId == centerId &&
                                                 enrollment.Status == CenterRequestStatus.Approved &&
                                                 db.Users.Any(child => child.Id == enrollment.StudentId && child.ParentId == userId),
                                   cancellationToken),
            UserRole.Student => await db.CenterStudentEnrollments.AnyAsync(
                                    enrollment => enrollment.CenterId == centerId &&
                                                  enrollment.StudentId == userId &&
                                                  enrollment.Status == CenterRequestStatus.Approved,
                                    cancellationToken) ||
                                (user.ParentId.HasValue && await db.Leads.AnyAsync(
                                    lead => lead.CenterId == centerId && lead.ParentId == user.ParentId, cancellationToken)),
            _ => false
        };
    }

    /// <summary>«Мадина Каримова» → «Мадина К.»: публично не показываем полное имя.</summary>
    private static string ShortName(string fullName)
    {
        var parts = fullName.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length switch
        {
            0 => "Пользователь",
            1 => parts[0],
            _ => $"{parts[0]} {char.ToUpperInvariant(parts[1][0])}."
        };
    }
}
