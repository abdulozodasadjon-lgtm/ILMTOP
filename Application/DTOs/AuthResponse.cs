namespace ILMTOP.Application.DTOs;

public sealed record AuthResponse(Guid Id, string FullName, string Phone, string Role, string AccessToken);
