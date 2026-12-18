namespace ILMTOP.Domain.Entities;

public sealed class CenterApplication
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid ApplicantId { get; init; }
    public string? ExistingCenterId { get; init; }
    public string? ProposedName { get; init; }
    public string? ProposedCategory { get; init; }
    public string? ProposedDistrict { get; init; }
    public string? ProposedAddress { get; init; }
    public string? ProposedLandmark { get; init; }
    public string? ProposedAge { get; init; }
    public string? ProposedPhone { get; init; }
    public double ProposedLat { get; init; } = 38.5598;
    public double ProposedLng { get; init; } = 68.7870;
    public CenterRequestStatus Status { get; set; } = CenterRequestStatus.Pending;
    public string? ReviewNote { get; set; }
    public Guid? ReviewedById { get; set; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? ReviewedAt { get; set; }
}
