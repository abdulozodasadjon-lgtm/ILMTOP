namespace ILMTOP.Application.DTOs;

public sealed record CenterApplicationRequest(
    string? CenterId,
    string? Name,
    string? Category,
    string? District,
    string? Address,
    string? Landmark,
    string? Age,
    double? Lat = null,
    double? Lng = null);
