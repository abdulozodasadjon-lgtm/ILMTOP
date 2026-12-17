namespace ILMTOP.Application.DTOs;

public sealed record LeadRequest(
    string? CenterId,
    string? Course,
    string ParentName,
    int ChildAge,
    string Phone,
    string? Comment);
