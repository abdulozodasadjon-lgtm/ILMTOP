namespace ILMTOP.Domain.Entities;

public sealed class AdminRoleApplication
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid ApplicantId { get; init; }
    public string? Note { get; init; }
    public CenterRequestStatus Status { get; set; } = CenterRequestStatus.Pending;
    public string? ReviewNote { get; set; }
    public Guid? ReviewedById { get; set; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ReviewedAt { get; set; }
}
