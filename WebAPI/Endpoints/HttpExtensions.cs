using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using ILMTOP.Application.Common;
using ILMTOP.Domain.Entities;

namespace ILMTOP.WebAPI.Endpoints;

internal static class HttpExtensions
{
    public static bool TryGetUserId(this ClaimsPrincipal user, out Guid userId) =>
        Guid.TryParse(user.FindFirstValue(JwtRegisteredClaimNames.Sub), out userId);

    public static Guid? GetUserIdOrNull(this ClaimsPrincipal user) =>
        user.TryGetUserId(out var userId) ? userId : null;

    public static bool TryGetRole(this ClaimsPrincipal user, out UserRole role) =>
        Enum.TryParse(user.FindFirstValue("role"), true, out role);

    /// <summary>Выполняет операцию от имени текущего пользователя; без валидного токена — 401.</summary>
    public static async Task<IResult> ForUserAsync(this ClaimsPrincipal user, HttpContext context, Func<Guid, Task<ServiceResult>> action) =>
        user.TryGetUserId(out var userId)
            ? (await action(userId)).ToHttpResult(context)
            : Results.Unauthorized();

    public static IResult ToHttpResult(this ServiceResult result, HttpContext context)
    {
        var value = result.Value;
        if (value is PagedValue paged)
        {
            context.Response.Headers["X-Total-Count"] = paged.TotalCount.ToString();
            value = paged.Items;
        }

        return result.Kind switch
        {
            ServiceResultKind.Ok => Results.Ok(value),
            ServiceResultKind.Created => Results.Created(result.Location, value),
            ServiceResultKind.Accepted => Results.Accepted(result.Location, value),
            ServiceResultKind.NoContent => Results.NoContent(),
            ServiceResultKind.BadRequest => Results.BadRequest(value),
            ServiceResultKind.Unauthorized => Results.Unauthorized(),
            ServiceResultKind.Forbidden => value is null
                ? Results.Forbid()
                : Results.Json(value, statusCode: StatusCodes.Status403Forbidden),
            ServiceResultKind.NotFound => value is null ? Results.NotFound() : Results.NotFound(value),
            ServiceResultKind.Conflict => Results.Conflict(value),
            _ => throw new ArgumentOutOfRangeException(nameof(result))
        };
    }

    public static RouteHandlerBuilder RequireRoles(this RouteHandlerBuilder builder, params UserRole[] roles) =>
        builder.RequireAuthorization(policy => policy.RequireRole(roles.Select(role => role.ToString())));
}
