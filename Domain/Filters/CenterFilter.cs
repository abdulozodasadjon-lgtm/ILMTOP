namespace ILMTOP.Domain.Filters;

public sealed record CenterFilter(
    string? Category = null,
    string? District = null,
    int? ChildAge = null);
