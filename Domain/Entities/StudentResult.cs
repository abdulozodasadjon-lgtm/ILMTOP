namespace ILMTOP.Domain.Entities;

public sealed class StudentResult
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public Guid StudentId { get; init; }
    public string? CenterId { get; init; }
    public string Subject { get; private set; } = string.Empty;
    public decimal Score { get; private set; }
    public decimal MaxScore { get; private set; }
    public DateOnly ResultDate { get; private set; }
    public string? Period { get; private set; }
    public string? Comment { get; private set; }
    public Guid CreatedById { get; init; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;

    public void Update(
        string subject,
        decimal score,
        decimal maxScore,
        DateOnly resultDate,
        string? period,
        string? comment)
    {
        Subject = subject;
        Score = score;
        MaxScore = maxScore;
        ResultDate = resultDate;
        Period = period;
        Comment = comment;
    }
}
