namespace ILMTOP.Application.DTOs;

public sealed record LeadResponse(Guid Id, string PromoCode, string Status, string Message);
