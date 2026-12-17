namespace ILMTOP.Application.DTOs;

public sealed record CreateManagedUserRequest(
    string FullName,
    string Phone,
    string Password,
    string Role,
    Guid? ParentId);
