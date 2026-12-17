using System.Security.Claims;
using ILMTOP.Application.Common;
using ILMTOP.Application.DTOs;
using ILMTOP.Application.Interfaces;
using static ILMTOP.Domain.Entities.UserRole;

namespace ILMTOP.WebAPI.Endpoints;

internal static class LeadEndpoints
{
    public static void MapLeadEndpoints(this WebApplication app)
    {
        app.MapPost("/api/leads", (LeadRequest request, ClaimsPrincipal user, HttpContext context, ILeadWorkflowService leads, CancellationToken ct) =>
                user.ForUserAsync(context, userId => leads.CreateForUserAsync(userId, request, ct)))
            .RequireRoles(Parent, Student)
            .RequireRateLimiting("writes");

        app.MapGet("/api/parent/leads", (ClaimsPrincipal user, HttpContext context, ILeadWorkflowService leads, CancellationToken ct) =>
                user.ForUserAsync(context, userId => leads.GetParentLeadsAsync(userId, ct)))
            .RequireRoles(Parent);

        app.MapGet("/api/partner/leads", (string? status, ClaimsPrincipal user, HttpContext context, ILeadWorkflowService leads, CancellationToken ct) =>
                user.ForUserAsync(context, userId => leads.GetPartnerLeadsAsync(userId, status, ct)))
            .RequireRoles(Partner);

        app.MapPatch("/api/partner/leads/{leadId:guid}/status", (Guid leadId, ChangeLeadStatusRequest request, ClaimsPrincipal user, HttpContext context, ILeadWorkflowService leads, CancellationToken ct) =>
                user.ForUserAsync(context, userId => leads.ChangeStatusAsync(userId, leadId, request, ct)))
            .RequireRoles(Partner);

        app.MapGet("/api/admin/leads", async (int? page, int? pageSize, HttpContext context, ILeadWorkflowService leads, CancellationToken ct) =>
                (await leads.GetAllLeadsAsync(PageRequest.From(page, pageSize), ct)).ToHttpResult(context))
            .RequireRoles(SuperAdmin);
    }
}
