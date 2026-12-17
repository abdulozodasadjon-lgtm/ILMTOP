using ILMTOP.Infrastructure.Security;

namespace ILMTOP.Tests;

public class PasswordHasherTests
{
    [Fact]
    public void Hash_VerifiesOnlyTheOriginalPassword()
    {
        var hash = PasswordHasher.Hash("secret-password");

        Assert.True(PasswordHasher.Verify("secret-password", hash));
        Assert.False(PasswordHasher.Verify("Secret-password", hash));
    }

    [Theory]
    [InlineData("")]
    [InlineData("plain-text")]
    [InlineData("pbkdf2-sha256$10$AAAA$BBBB")]
    [InlineData("pbkdf2-sha256$600000$not-base64$also-not")]
    public void Verify_RejectsMalformedHashes(string hash)
    {
        Assert.False(PasswordHasher.Verify("anything", hash));
    }
}
