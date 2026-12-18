namespace ILMTOP.Domain.Entities;

public static class PhoneNumber
{
    public const string FormatHint = "Введите номер в формате +992XXXXXXXXX";

    /// <summary>Приводит номер Таджикистана к виду +992XXXXXXXXX; принимает 9 цифр без кода страны.</summary>
    public static string? TryNormalize(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone))
            return null;
        var digits = new string(phone.Where(char.IsDigit).ToArray());
        if (digits.Length == 9)
            digits = "992" + digits;
        return digits.Length == 12 && digits.StartsWith("992", StringComparison.Ordinal)
            ? "+" + digits
            : null;
    }

    public static string Normalize(string? phone) =>
        TryNormalize(phone) ?? throw new ArgumentException(FormatHint);
}
