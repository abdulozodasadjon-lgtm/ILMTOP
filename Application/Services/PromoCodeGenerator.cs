using System.Security.Cryptography;

namespace ILMTOP.Application.Services;

public static class PromoCodeGenerator
{
    // Без похожих символов (0/O, 1/I/L), чтобы код было легко продиктовать администратору центра.
    private const string Alphabet = "23456789ABCDEFGHJKMNPQRSTUVWXYZ";
    public const string Prefix = "EDU-";
    public const int RandomPartLength = 6;

    public static string Generate() => Prefix + RandomNumberGenerator.GetString(Alphabet, RandomPartLength);
}
