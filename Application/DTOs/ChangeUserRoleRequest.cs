namespace ILMTOP.Application.DTOs;

public sealed record ChangeUserRoleRequest(string Role, Guid? ParentId);
