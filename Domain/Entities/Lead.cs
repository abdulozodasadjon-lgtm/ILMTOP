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

    public DateTimeOffset? StatusChangedAt { get; private set; }

    /// <summary>Статусы, которые может выставить центр. Dispute оставлен для администратора.</summary>
    public static readonly LeadStatus[] CenterSettableStatuses =
        [LeadStatus.Confirmed, LeadStatus.Visited, LeadStatus.NoAnswer, LeadStatus.Rejected];

    public void ChangeStatus(LeadStatus status)
    {
        if (!Enum.IsDefined(status))
            throw new ArgumentException("Неизвестный статус заявки");
        Status = status;
        StatusChangedAt = DateTimeOffset.UtcNow;
    }
}
