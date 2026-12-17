namespace ILMTOP.Domain.Entities;

public sealed class AppUser
{
    public Guid Id { get; init; } = Guid.NewGuid();
    private string fullName = string.Empty;

    public string FullName { get => fullName; init => fullName = value; }
    public string Phone { get; init; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public UserRole Role { get; private set; } = UserRole.Parent;
    public Guid? ParentId { get; private set; }
    public bool IsActive { get; private set; } = true;
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;
    public Gender Gender { get; private set; } = Gender.Unspecified;
    public DateOnly? BirthDate { get; private set; }

    public void Rename(string newFullName)
    {
        if (string.IsNullOrWhiteSpace(newFullName))
            throw new ArgumentException("Укажите имя");
        fullName = newFullName.Trim();
    }

    public void SetPersonalDetails(Gender gender, DateOnly? birthDate)
    {
        if (!Enum.IsDefined(gender))
            throw new ArgumentOutOfRangeException(nameof(gender));
        Gender = gender;
        BirthDate = birthDate;
    }

    public void LinkToParent(Guid parentId)
    {
        if (Role != UserRole.Student)
            throw new InvalidOperationException("Только ученика можно связать с родителем");
        ParentId = parentId;
    }

    public void UnlinkFromParent()
    {
        if (Role != UserRole.Student)
            throw new InvalidOperationException("Только у ученика можно изменить связь с родителем");
        ParentId = null;
    }

    public void ChangeRole(UserRole role)
    {
        Role = role;
        if (role != UserRole.Student)
            ParentId = null;
    }

    public void SetActive(bool isActive) => IsActive = isActive;
}
