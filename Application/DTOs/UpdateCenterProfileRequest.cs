namespace ILMTOP.Application.DTOs;

public sealed record UpdateCenterProfileRequest(
    string? Phone,
    string? Description,
    decimal? MinPrice,
    string? TelegramChatId);
