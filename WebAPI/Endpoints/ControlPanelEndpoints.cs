using ILMTOP.Application.Common;
using ILMTOP.Application.DTOs;
using ILMTOP.Application.Interfaces;
using static ILMTOP.Domain.Entities.UserRole;

namespace ILMTOP.WebAPI.Endpoints;

/// <summary>«Панель контроля» для администраторов и суперадминистраторов.</summary>
internal static class ControlPanelEndpoints
{
    public static void MapControlPanelEndpoints(this WebApplication app)
    {
        var control = app.MapGroup("/api/admin/control");

        control.MapGet("/overview", async (HttpContext context, IControlPanelService panel, CancellationToken ct) =>
                (await panel.GetOverviewAsync(ct)).ToHttpResult(context))
            .RequireRoles(Admin, SuperAdmin);

        control.MapGet("/centers", async (int? page, int? pageSize, string? search, bool? verified, HttpContext context, IControlPanelService panel, CancellationToken ct) =>
                (await panel.GetCentersAsync(PageRequest.From(page, pageSize), search, verified, ct)).ToHttpResult(context))
            .RequireRoles(Admin, SuperAdmin);

        control.MapPatch("/centers/{centerId}/verified", async (string centerId, SetCenterVerifiedRequest request, HttpContext context, IControlPanelService panel, CancellationToken ct) =>
                (await panel.SetCenterVerifiedAsync(centerId, request.Verified, ct)).ToHttpResult(context))
            .RequireRoles(Admin, SuperAdmin)
            .RequireRateLimiting("writes");

        control.MapGet("/leads", async (int? page, int? pageSize, string? status, string? search, HttpContext context, IControlPanelService panel, CancellationToken ct) =>
                (await panel.GetLeadsAsync(PageRequest.From(page, pageSize), status, search, ct)).ToHttpResult(context))
            .RequireRoles(Admin, SuperAdmin);

        control.MapGet("/reviews", async (int? page, int? pageSize, int? maxRating, HttpContext context, IControlPanelService panel, CancellationToken ct) =>
                (await panel.GetReviewsAsync(PageRequest.From(page, pageSize), maxRating, ct)).ToHttpResult(context))
            .RequireRoles(Admin, SuperAdmin);
    }
}
