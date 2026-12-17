using ILMTOP.Application.Services;

namespace ILMTOP.Tests;

public class PromoCodeGeneratorTests
{
    [Fact]
    public void Generate_FitsDatabaseColumnAndUsesUnambiguousCharacters()
    {
        var code = PromoCodeGenerator.Generate();

        Assert.StartsWith("EDU-", code);
        Assert.Equal(10, code.Length); // Lead.PromoCode имеет HasMaxLength(10)
        Assert.DoesNotContain(code[4..], character => "01OIL".Contains(character));
    }

    [Fact]
    public void Generate_RarelyRepeats()
    {
        var codes = Enumerable.Range(0, 5_000).Select(_ => PromoCodeGenerator.Generate()).ToHashSet();
        // Старый генератор (EDU-1000..9999) на 5000 кодах давал тысячи повторов.
        Assert.True(codes.Count >= 4_995);
    }
}
