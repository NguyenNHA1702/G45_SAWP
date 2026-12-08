using FluentAssertions;
using Services.Implementations;

namespace SAWP.UnitTests;

/// <summary>EmailAddressRules.IsValid: the EmailValidation library plus SAWP's own limits (see docs/dependencies.md).</summary>
public class EmailAddressRulesTests
{
    [Fact]
    public void IsValid_ShouldRejectLocalPartOver64Chars()
    {
        var local240 = new string('a', 240);
        var local65 = new string('a', 65);
        EmailAddressRules.IsValid($"{local240}@example.com").Should().BeFalse();
        EmailAddressRules.IsValid($"{local65}@example.com").Should().BeFalse();

        // 64 + "@" + 189 = 254 characters (the limit); one more letter makes 255
        var longLocalPart = new string('a', 64);
        var domainOf189 = new string('d', 63) + "." + new string('d', 63) + "." + new string('d', 58) + ".vn";
        var domainOf190 = new string('d', 63) + "." + new string('d', 63) + "." + new string('d', 59) + ".vn";
        EmailAddressRules.IsValid($"{longLocalPart}@{domainOf189}").Should().BeTrue("254 characters is the limit");
        EmailAddressRules.IsValid($"{longLocalPart}@{domainOf190}").Should().BeFalse("255 characters is over the limit");

        var local64 = new string('a', 64);
        EmailAddressRules.IsValid($"{local64}@example.com").Should().BeTrue();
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
    [InlineData("user@-example.com")]
    [InlineData("user@ex_ample.com")]
    [InlineData("user@example..com")]
    [InlineData("user@ｅxample.com")]            // full-width "ｅ"
    [InlineData("an @example.com")]
    [InlineData("a@b@example.com")]
    [InlineData("<b>an</b>@example.com")]
    [InlineData("\"a b\"@example.com")]          // quoted local part: valid in the RFC, refused by SAWP
    [InlineData("\"an\"@example.com")]
    [InlineData("user@[127.0.0.1]")]            // IP address instead of a domain: refused by SAWP
    [InlineData("user@[IPv6:::1]")]
    public void IsValid_ShouldRejectUnicodeAndMalformedEmails(string email)
    {
        EmailAddressRules.IsValid(email).Should().BeFalse();
    }

    [Theory]
    [InlineData("admin@sawp.edu.vn")]
    [InlineData("user.name+tag@gmail.com")]
    [InlineData("parent_1@school-domain.vn")]
    [InlineData("o'brien@example.com")]
    [InlineData("a@b.co")]
    [InlineData("  admin@sawp.edu.vn  ")]       // leading and trailing spaces are ignored
    public void IsValid_ShouldAcceptValidAsciiEmails(string email)
    {
        EmailAddressRules.IsValid(email).Should().BeTrue();
    }
}
