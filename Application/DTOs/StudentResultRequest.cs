namespace ILMTOP.Application.DTOs;

public sealed record StudentResultRequest(
    string Subject,
    decimal Score,
    decimal MaxScore,
    DateOnly ResultDate,
    string? Period,
    string? Comment);
