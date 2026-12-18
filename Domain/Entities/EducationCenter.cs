namespace ILMTOP.Domain.Entities;

public sealed class EducationCenter
{
    public string Id { get; init; } = string.Empty;
    public string Name { get; init; } = string.Empty;
    public string District { get; init; } = string.Empty;
    public string Landmark { get; init; } = string.Empty;
    public string Address { get; init; } = string.Empty;
    public double Rating { get; private set; }
    public int Reviews { get; private set; }
    public decimal MinPrice { get; set; }
    public int Discount { get; init; }
    public bool FreeTrial { get; init; }
    private bool verified;

    public bool Verified { get => verified; init => verified = value; }

    /// <summary>Значок «Проверено» ставит и снимает администратор.</summary>
    public void SetVerified(bool value) => verified = value;
    public string Category { get; init; } = string.Empty;
    public string Age { get; init; } = string.Empty;
    public int AgeMin { get; init; }
    public int AgeMax { get; init; }
    public string Image { get; set; } = string.Empty;
    public double Lat { get; init; }
    public double Lng { get; init; }
    public Guid? OwnerId { get; set; }

    /// <summary>Контактный номер центра для родителей (кнопка WhatsApp, звонок).</summary>
    public string? Phone { get; set; }
    public string? Description { get; set; }
    /// <summary>Чат Telegram, куда бот присылает новые заявки. Видит только владелец.</summary>
    public string? TelegramChatId { get; set; }

    public void SetRating(double averageRating, int reviewCount)
    {
        Reviews = Math.Max(0, reviewCount);
        Rating = Reviews == 0 ? 0 : Math.Round(Math.Clamp(averageRating, 1, 5), 1);
    }
}
