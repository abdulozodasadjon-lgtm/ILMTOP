namespace ILMTOP.Application.Common;

public enum ServiceResultKind
{
    Ok,
    Created,
    Accepted,
    NoContent,
    BadRequest,
    Unauthorized,
    Forbidden,
    NotFound,
    Conflict
}

/// <summary>
/// Результат прикладной операции без привязки к HTTP. WebAPI переводит его в ответ,
/// а сервисы остаются тестируемыми и не знают про эндпоинты.
/// </summary>
public sealed record ServiceResult(ServiceResultKind Kind, object? Value = null, string? Location = null)
{
    public static ServiceResult Ok(object? value = null) => new(ServiceResultKind.Ok, value);
    public static ServiceResult Created(string location, object value) => new(ServiceResultKind.Created, value, location);
    public static ServiceResult Accepted(string location, object value) => new(ServiceResultKind.Accepted, value, location);
    public static ServiceResult NoContent() => new(ServiceResultKind.NoContent);
    public static ServiceResult BadRequest(string message) => new(ServiceResultKind.BadRequest, new { message });
    public static ServiceResult Unauthorized() => new(ServiceResultKind.Unauthorized);
    public static ServiceResult Forbidden() => new(ServiceResultKind.Forbidden);
    public static ServiceResult NotFound(string? message = null) =>
        new(ServiceResultKind.NotFound, message is null ? null : new { message });
    public static ServiceResult Conflict(string message) => new(ServiceResultKind.Conflict, new { message });
}
