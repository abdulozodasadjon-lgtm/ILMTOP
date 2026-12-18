namespace ILMTOP.Application.DTOs;

public sealed record CreateStudentRequest(
    string FullName,
    string Phone,
    string Password,
    string? Gender = null,
    DateOnly? BirthDate = null);
