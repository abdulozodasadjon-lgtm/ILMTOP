using System.Security.Claims;
using ILMTOP.Application.DTOs;
using ILMTOP.Application.Interfaces;
using ILMTOP.Application.Services;
using ILMTOP.Domain.Entities;
using ILMTOP.Domain.Filters;
using ILMTOP.Infrastructure.Persistence;
using static ILMTOP.Domain.Entities.UserRole;

namespace ILMTOP.WebAPI.Endpoints;

internal static class CatalogEndpoints
{
    public static void MapCatalogEndpoints(this WebApplication app)
    {
        app.MapGet("/api/health", async (AppDbContext dbContext, CancellationToken cancellationToken) =>
            await dbContext.Database.CanConnectAsync(cancellationToken)
                ? Results.Ok(new { status = "healthy", database = "connected" })
                : Results.StatusCode(StatusCodes.Status503ServiceUnavailable));

        app.MapGet("/api/categories", async (CatalogService service, CancellationToken cancellationToken) =>
        {
            var categories = await service.GetCategoriesAsync(cancellationToken);
            return Results.Ok(categories.Select(x => new
            {
                id = x.Id,
                name = x.NameRu,
                nameTj = x.NameTj,
                icon = x.Icon,
                count = x.Count,
                slug = x.Slug
            }));
        });

        app.MapGet("/api/centers", async (
            string? category,
            string? district,
            int? age,
            CatalogService service,
            CancellationToken cancellationToken) =>
        {
            var centers = await service.SearchAsync(new CenterFilter(category, district, age), cancellationToken);
            return Results.Ok(centers.Select(ToPublicCenter));
        });

        app.MapGet("/api/centers/{centerId}", async (string centerId, CatalogService service, CancellationToken cancellationToken) =>
            await service.FindAsync(centerId, cancellationToken) is { } center
                ? Results.Ok(ToPublicCenter(center))
                : Results.NotFound(new { message = "Учебный центр не найден" }));

        app.MapGet("/api/centers/{centerId}/reviews", async (
                string centerId,
                ClaimsPrincipal user,
                HttpContext context,
                IReviewService reviews,
                CancellationToken cancellationToken) =>
            (await reviews.GetForCenterAsync(centerId, user.GetUserIdOrNull(), cancellationToken)).ToHttpResult(context));

        app.MapPut("/api/centers/{centerId}/reviews/mine", (
                string centerId,
                ReviewRequest request,
                ClaimsPrincipal user,
                HttpContext context,
                IReviewService reviews,
                CancellationToken cancellationToken) =>
            user.ForUserAsync(context, userId => reviews.UpsertAsync(userId, centerId, request, cancellationToken)))
            .RequireRoles(Parent, Student)
            .RequireRateLimiting("writes");

        app.MapDelete("/api/centers/{centerId}/reviews/mine", (
                string centerId,
                ClaimsPrincipal user,
                HttpContext context,
                IReviewService reviews,
                CancellationToken cancellationToken) =>
            user.ForUserAsync(context, userId => reviews.DeleteOwnAsync(userId, centerId, cancellationToken)))
            .RequireRoles(Parent, Student);

        app.MapDelete("/api/admin/reviews/{reviewId:guid}", async (
                Guid reviewId,
                HttpContext context,
                IReviewService reviews,
                CancellationToken cancellationToken) =>
            (await reviews.DeleteAsAdminAsync(reviewId, cancellationToken)).ToHttpResult(context))
            .RequireRoles(Admin, SuperAdmin);
    }

    private static object ToPublicCenter(EducationCenter x) => new
    {
        id = x.Id,
        name = x.Name,
        district = x.District,
        landmark = x.Landmark,
        address = x.Address,
        rating = x.Rating,
        reviews = x.Reviews,
        minPrice = x.MinPrice,
        discount = x.Discount,
        freeTrial = x.FreeTrial,
        verified = x.Verified,
        category = x.Category,
        age = x.Age,
        image = x.Image,
        lat = x.Lat,
        lng = x.Lng,
        phone = x.Phone,
        description = x.Description
    };
}
