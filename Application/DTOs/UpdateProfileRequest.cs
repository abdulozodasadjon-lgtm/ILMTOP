namespace ILMTOP.Application.DTOs;

/// <summary>Изменение своего профиля: имя, пол и дата рождения.</summary>
public sealed record UpdateProfileRequest(string FullName, string? Gender, DateOnly? BirthDate);
