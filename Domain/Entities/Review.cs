namespace ILMTOP.Domain.Entities;

public sealed class Review
{
    public const int MaxTextLength = 1000;

    public Guid Id { get; init; } = Guid.NewGuid();
    public string CenterId { get; init; } = string.Empty;
    public Guid AuthorId { get; init; }
    public int Rating { get; private set; }
    public string? Text { get; private set; }
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public DateTimeOffset? UpdatedAt { get; private set; }

    public static string? Validate(int rating, string? text)
    {
        if (rating is < 1 or > 5)
            return "Оценка должна быть от 1 до 5";
        if (text?.Trim().Length > MaxTextLength)
            return $"Отзыв не должен превышать {MaxTextLength} символов";
        return null;
    }

    public void Update(int rating, string? text)
    {
        var error = Validate(rating, text);
        if (error is not null)
            throw new ArgumentException(error);
        if (Rating != 0)
            UpdatedAt = DateTimeOffset.UtcNow;
        Rating = rating;
        Text = string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }
}
