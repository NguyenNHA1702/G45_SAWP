using Core.Common;
using FluentAssertions;

namespace SAWP.UnitTests;

public class ValidationHelperTests
{
    [Theory]
    [InlineData("...")]
    [InlineData("___")]
    [InlineData("---")]
    [InlineData(".abc")]
    [InlineData("abc.")]
    [InlineData("a..b")]
    [InlineData("ab")]
    [InlineData("user name")]
    public void ValidateUsername_ShouldRejectInvalidUsernames(string username)
    {
        var err = StudentValidationHelper.ValidateUsername(username);
        err.Should().NotBeNullOrWhiteSpace();
    }

    [Theory]
    [InlineData("admin")]
    [InlineData("teacher.an")]
    [InlineData("ph_hs001")]
    [InlineData("user-01")]
    [InlineData("abc")]
    public void ValidateUsername_ShouldAcceptValidUsernames(string username)
    {
        var err = StudentValidationHelper.ValidateUsername(username);
        err.Should().BeNull();
    }

    [Fact]
    public void IsValidEmail_ShouldRejectLocalPartOver64Chars()
    {
        var local240 = new string('a', 240);
        var local65 = new string('a', 65);
        StudentValidationHelper.IsValidEmail($"{local240}@example.com").Should().BeFalse();
        StudentValidationHelper.IsValidEmail($"{local65}@example.com").Should().BeFalse();

        var local64 = new string('a', 64);
        StudentValidationHelper.IsValidEmail($"{local64}@example.com").Should().BeTrue();
    }

    [Theory]
    [InlineData("tést@example.com")]
    [InlineData("nguyễn@example.com")]
    [InlineData("user@tést.com")]
    [InlineData(".user@example.com")]
    [InlineData("user.@example.com")]
    [InlineData("us..er@example.com")]
    [InlineData("user@localhost")]
    [InlineData("user@example.c")]
    public void IsValidEmail_ShouldRejectUnicodeAndMalformedEmails(string email)
    {
        StudentValidationHelper.IsValidEmail(email).Should().BeFalse();
    }

    [Theory]
    [InlineData("admin@sawp.edu.vn")]
    [InlineData("user.name+tag@gmail.com")]
    [InlineData("parent_1@school-domain.vn")]
    public void IsValidEmail_ShouldAcceptValidAsciiEmails(string email)
    {
        StudentValidationHelper.IsValidEmail(email).Should().BeTrue();
    }
}
