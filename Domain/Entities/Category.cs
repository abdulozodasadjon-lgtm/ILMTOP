namespace ILMTOP.Domain.Entities;

public sealed class Category
{
    public int Id { get; init; }
    public string NameRu { get; init; } = string.Empty;
    public string NameTj { get; init; } = string.Empty;
    public string Icon { get; init; } = string.Empty;
    public int Count { get; init; }
    public string Slug { get; init; } = string.Empty;
}
