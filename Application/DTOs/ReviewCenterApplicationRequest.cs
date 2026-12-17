namespace ILMTOP.Application.DTOs;

public sealed record ReviewCenterApplicationRequest(bool Approve, string? ReviewNote);
