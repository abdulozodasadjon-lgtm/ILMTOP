namespace ILMTOP.Domain.Entities;

public sealed class Lead
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string PromoCode { get; init; } = string.Empty;
    public string CenterId { get; init; } = string.Empty;
    public Guid? ParentId { get; init; }
    public string Course { get; init; } = string.Empty;
    public string ParentName { get; init; } = string.Empty;
    public int ChildAge { get; init; }
    public string Phone { get; init; } = string.Empty;
    public string? Comment { get; init; }
    public LeadStatus Status { get; private set; } = LeadStatus.New;
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;

    public void ConfirmVisit() => Status = LeadStatus.Visited;
}
