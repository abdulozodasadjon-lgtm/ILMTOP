using ILMTOP.Domain.Entities;

namespace ILMTOP.Tests;

public sealed class PersonalDetailsTests
{
    private static readonly DateOnly Today = new(2026, 12, 17);

    [Theory]
    [InlineData(null, Gender.Unspecified)]
    [InlineData("", Gender.Unspecified)]
    [InlineData("male", Gender.Male)]
    [InlineData("Female", Gender.Female)]
    public void ParseGender_Accepts_Known_Values(string? value, Gender expected) =>
        Assert.Equal(expected, PersonalDetails.ParseGender(value));

    [Theory]
    [InlineData("other")]
    [InlineData("7")]
    public void ParseGender_Rejects_Unknown_Values(string value) =>
        Assert.Throws<ArgumentException>(() => PersonalDetails.ParseGender(value));

    [Fact]
    public void BirthDate_In_The_Future_Is_Rejected() =>
        Assert.Throws<ArgumentException>(() => PersonalDetails.ValidateBirthDate(Today.AddDays(1), Today));

    [Fact]
    public void Implausibly_Old_BirthDate_Is_Rejected() =>
        Assert.Throws<ArgumentException>(() => PersonalDetails.ValidateBirthDate(new DateOnly(1900, 1, 1), Today));

    [Theory]
    [InlineData("2014-12-17", 12)]
    [InlineData("2014-12-18", 11)]
    [InlineData("2016-02-29", 10)]
    public void Age_Counts_Full_Years(string birthDate, int expected) =>
        Assert.Equal(expected, PersonalDetails.AgeOn(DateOnly.Parse(birthDate), Today));
}
