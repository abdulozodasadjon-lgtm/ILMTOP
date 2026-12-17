namespace ILMTOP.Domain.Entities;

public sealed class CenterTeacherMembership
{
    public string CenterId { get; init; } = string.Empty;
    public Guid TeacherId { get; init; }
    public CenterRequestStatus Status { get; set; } = CenterRequestStatus.Pending;
    public DateTimeOffset RequestedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ReviewedAt { get; set; }
    public Guid? ReviewedById { get; set; }
}
