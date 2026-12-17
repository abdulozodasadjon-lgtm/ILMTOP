namespace ILMTOP.Domain.Entities;

public sealed class CenterStudentEnrollment
{
    public string CenterId { get; init; } = string.Empty;
    public Guid StudentId { get; init; }
    public CenterRequestStatus Status { get; set; } = CenterRequestStatus.Pending;
    public DateTimeOffset RequestedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ReviewedAt { get; set; }
}
