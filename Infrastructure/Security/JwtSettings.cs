namespace ILMTOP.Infrastructure.Security;

public sealed class JwtSettings
{
    public string Issuer { get; set; } = "ILMTOP";
    public string Audience { get; set; } = "ILMTOP";
    public string Key { get; set; } = string.Empty;
    public int AccessTokenMinutes { get; set; } = 60;
}
