using Core.Common;
using FluentAssertions;
using Xunit;

namespace SAWP.UnitTests;

/// <summary>
/// Input rules: values are checked as typed, only leading/trailing spaces ignored, never changed to pass (team decision,
/// 05/12/2026); MSG122 (UC-09, UC-11) and the optional-text length check. Unit level.
/// </summary>
public class InputValidationRuleTests
{
    [Theory]
    [InlineData("０９１２３４５６７８")] // full-width digits
    [InlineData("0٩١٢٣٤٥٦٧٨")]          // Arabic-Indic digits
    public void MSG122_IsValidPhone_RejectsNonAsciiDigits(string input)
    {
        StudentValidationHelper.IsValidPhone(input).Should().BeFalse();
    }

    [Theory]
    [InlineData("HS2026001", true)]
    [InlineData(" HS2026001 ", true)]
    [InlineData("hs2026001", false)]   // not upper-cased to pass
    [InlineData("HS 2026", false)]
    public void Rule_IsValidStudentCode_AsTyped(string code, bool valid)
    {
        StudentValidationHelper.IsValidStudentCode(code).Should().Be(valid);
    }

    [Theory]
    [InlineData("Nam", true)]
    [InlineData(" Nữ ", true)]
    [InlineData("nam", false)]
    [InlineData("Male", false)]
    [InlineData("Nu", false)]
    public void Rule_Gender_ExactlyNamOrNu(string gender, bool valid)
    {
        StudentValidationHelper.TryNormalizeGender(gender, out _).Should().Be(valid);
    }

    [Fact]
    public void Rule_Gender_AcceptsTheDecomposedSpellingOfNu()
    {
        StudentValidationHelper.TryNormalizeGender("Nữ".Normalize(System.Text.NormalizationForm.FormD), out var g).Should().BeTrue();
        g.Should().Be("Nữ");
    }

    [Theory]
    [InlineData("Nguyễn  Văn An")]
    [InlineData("Nguyễn\tVăn An")]
    [InlineData("Nguyễn\u00A0Văn An")]
    public void Rule_FullName_RepeatedOrSpecialSpacesAreErrors(string name)
    {
        StudentValidationHelper.ValidateFullName(name).Should().Contain("khoảng trắng");
    }

    [Theory]
    [InlineData("Bố", true)]
    [InlineData("Mẹ", true)]
    [InlineData("Người giám hộ", true)]
    [InlineData("Người thân khác", false)] // one guardian per student: father, mother or legal guardian
    [InlineData("bố", false)]
    [InlineData("Cha", false)]
    [InlineData("Phụ huynh", false)]
    [InlineData("", false)]
    public void Rule_Relationship_ExactLabels(string text, bool valid)
    {
        StudentValidationHelper.TryParseRelationship(text, out _).Should().Be(valid);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Kỹ sư")]
    public void Rule_ValidateOptionalText_AcceptsEmptyOrShortText(string? input)
    {
        TextValidationHelper.ValidateOptionalText(input, "nghề nghiệp", 100).Should().BeNull();
    }

    [Fact]
    public void Rule_ValidateOptionalText_AcceptsExactlyTheLimit()
    {
        TextValidationHelper.ValidateOptionalText(new string('a', 100), "nghề nghiệp", 100).Should().BeNull();
    }

    [Fact]
    public void Rule_ValidateOptionalText_RejectsOverTheLimitAndHtml()
    {
        TextValidationHelper.ValidateOptionalText(new string('a', 101), "nghề nghiệp", 100)
            .Should().Contain("100");
        TextValidationHelper.ValidateOptionalText("<b>Kỹ sư</b>", "nghề nghiệp", 100)
            .Should().Contain("HTML");
    }
}
