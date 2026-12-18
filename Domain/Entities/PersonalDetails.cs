namespace ILMTOP.Domain.Entities;

/// <summary>Пол и дата рождения пользователя: разбор и проверка введённых значений.</summary>
public static class PersonalDetails
{
    public const int MaxAgeYears = 110;

    public static Gender ParseGender(string? value) =>
        string.IsNullOrWhiteSpace(value)
            ? Gender.Unspecified
            : Enum.TryParse<Gender>(value.Trim(), true, out var gender) && Enum.IsDefined(gender)
                ? gender
                : throw new ArgumentException("Укажите пол: мужской или женский");

    public static DateOnly? ValidateBirthDate(DateOnly? birthDate, DateOnly today)
    {
        if (birthDate is null)
            return null;
        if (birthDate.Value > today)
            throw new ArgumentException("Дата рождения не может быть в будущем");
        if (birthDate.Value < today.AddYears(-MaxAgeYears))
            throw new ArgumentException("Проверьте дату рождения");
        return birthDate;
    }

    public static int? AgeOn(DateOnly? birthDate, DateOnly today)
    {
        if (birthDate is null)
            return null;
        var age = today.Year - birthDate.Value.Year;
        if (birthDate.Value > today.AddYears(-age))
            age--;
        return age;
    }
}
