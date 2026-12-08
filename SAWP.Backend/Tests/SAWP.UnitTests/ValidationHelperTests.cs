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
}
