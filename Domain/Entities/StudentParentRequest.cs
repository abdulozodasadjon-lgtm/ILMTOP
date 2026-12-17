namespace ILMTOP.Domain.Entities;

public sealed class StudentParentRequest
{
    public Guid StudentId { get; init; }
    public Guid ParentId { get; init; }
    public CenterRequestStatus Status { get; set; } = CenterRequestStatus.Pending;
    public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ReviewedAt { get; set; }
}
