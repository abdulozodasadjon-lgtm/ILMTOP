namespace ILMTOP.Domain.Entities;

public sealed class AppUser
{
    public Guid Id { get; init; } = Guid.NewGuid();
    public string FullName { get; init; } = string.Empty;
    public string Phone { get; init; } = string.Empty;
    public string PasswordHash { get; set; } = string.Empty;
    public UserRole Role { get; private set; } = UserRole.Parent;
    public Guid? ParentId { get; private set; }
    public bool IsActive { get; private set; } = true;
    public DateTimeOffset CreatedAt { get; init; } = DateTimeOffset.UtcNow;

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
