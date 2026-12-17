using ILMTOP.Domain.Entities;

namespace ILMTOP.Tests;

public class PhoneNumberTests
{
    [Theory]
    [InlineData("+992 90 000 00 01", "+992900000001")]
    [InlineData("900000001", "+992900000001")]
    [InlineData("(992) 900-00-00-01", "+992900000001")]
    [InlineData("+7 900 000 00 01", null)]
    [InlineData("12345", null)]
    [InlineData("", null)]
    [InlineData(null, null)]
    public void TryNormalize_HandlesCommonFormats(string? input, string? expected)
    {
        Assert.Equal(expected, PhoneNumber.TryNormalize(input));
    }

    [Fact]
    public void Normalize_ThrowsReadableError()
    {
        var error = Assert.Throws<ArgumentException>(() => PhoneNumber.Normalize("abc"));
        Assert.Contains("+992", error.Message);
    }
}
