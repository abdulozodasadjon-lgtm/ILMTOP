using ILMTOP.Domain.Entities;

namespace ILMTOP.Tests;

public class AgeRangeTests
{
    [Theory]
    [InlineData("6–13 лет", 6, 13)]
    [InlineData("6-13", 6, 13)]
    [InlineData("13 - 6", 6, 13)]
    [InlineData("от 5 лет", 5, 18)]
    [InlineData("7+", 7, 18)]
    [InlineData(null, 2, 18)]
    [InlineData("", 2, 18)]
    [InlineData("для всех", 2, 18)]
    public void Parse_ReturnsExpectedRange(string? input, int min, int max)
    {
        Assert.Equal((min, max), AgeRange.Parse(input));
    }
}
