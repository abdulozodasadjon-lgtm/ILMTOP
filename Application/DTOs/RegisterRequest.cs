namespace ILMTOP.Application.DTOs;

public sealed record RegisterRequest(string FullName, string Phone, string Password, string? Role = null);
