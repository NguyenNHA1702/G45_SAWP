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

    [Theory]
    [InlineData("Nguyễn Văn An")]
    [InlineData("Đặng Thị Thùy Dương")]
    [InlineData("Lò Văn Pằng")]          // ethnic minority name
    [InlineData("Phạm Quỳnh Như Ý")]
    [InlineData("Hoàng Ngọc Fương")]     // f, j, w, z are allowed
    [InlineData("Lê Y")]                  // one-letter words are real (Ê Đê prefix "Y", "Như Ý")
    [InlineData("H Hen Niê")]             // Ê Đê name written without the apostrophe
    public void OVR16_FullName_VietnameseLettersPass(string name)
    {
        StudentValidationHelper.ValidateFullName(name).Should().BeNull();
    }

    [Fact]
    public void OVR16_FullName_DecomposedAccentsPassLikeComposed()
    {
        var decomposed = "Nguyễn Thị Ánh Tuyết".Normalize(System.Text.NormalizationForm.FormD);
        decomposed.Length.Should().BeGreaterThan("Nguyễn Thị Ánh Tuyết".Length, "the test needs separate accent marks");
        StudentValidationHelper.ValidateFullName(decomposed).Should().BeNull();
    }

    [Theory]
    [InlineData("Müller Hans", "ü")]
    [InlineData("Иван Петров", "И")]
    [InlineData("王伟", "王")]
    [InlineData("Nguyễn Văn-An", "-")]
    [InlineData("O'Brien Lê", "'")]
    [InlineData("Nguyễn Văn A.", ".")]
    [InlineData("Nguyễn Văn 2", "2")]
    [InlineData("Lê Thị Ñga", "Ñ")]
    public void OVR16_FullName_OtherLettersAndMarks_NameTheCharacter(string name, string character)
    {
        StudentValidationHelper.ValidateFullName(name).Should()
            .Contain("chữ cái tiếng Việt").And.Contain($"'{character}'");
    }

    [Fact]
    public void OVR16_FullName_LengthCountsTheComposedForm()
    {
        var hundred = "Lê " + "Ễ" + string.Concat(Enumerable.Repeat("ễ", 96)); // 100 characters, capitalised (OVR-17)
        StudentValidationHelper.ValidateFullName(hundred.Normalize(System.Text.NormalizationForm.FormD)).Should().BeNull();
        StudentValidationHelper.ValidateFullName(hundred + "a").Should().Contain("không được dài quá 100 ký tự");
    }

    [Theory]
    [InlineData("An")]
    [InlineData("Y")]
    [InlineData("NguyễnVănAn")]
    public void OVR16_FullName_OneWord_Refused(string name)
    {
        StudentValidationHelper.ValidateFullName(name).Should().Contain("ít nhất 2 từ");
    }

    [Fact]
    public void OVR16_FullName_ApostropheIsOutOfScope()
    {
        StudentValidationHelper.ValidateFullName("H'Hen Niê").Should().Contain("ký tự '''");
    }

    // OVR-17: each word starts with a capital letter and the rest is lower case; the error gives the suggested form,
    // and the name itself is never changed
    [Theory]
    [InlineData("nguyễn văn an", "Nguyễn Văn An")]             // all lower case
    [InlineData("ĐẶNG THỊ THÙY DƯƠNG", "Đặng Thị Thùy Dương")] // all capitals
    [InlineData("Nguyễn văn An", "Nguyễn Văn An")]             // one word in lower case
    [InlineData("NGuyễn Văn An", "Nguyễn Văn An")]             // a capital inside a word
    [InlineData("lê y", "Lê Y")]                               // a one-letter word is a capital
    [InlineData("đỗ ữu ơn", "Đỗ Ữu Ơn")]                       // đ and toned vowels with a horn
    public void OVR17_FullName_WrongLetterCase_RefusedWithTheSuggestion(string typed, string suggested)
    {
        var error = StudentValidationHelper.ValidateFullName(typed);

        error.Should().Contain("viết hoa chữ cái đầu của mỗi từ").And.Contain($"gợi ý: {suggested}");
    }

    [Fact]
    public void OVR17_FullName_DecomposedLowerCase_SuggestionIsComposed()
    {
        var typed = "nguyễn thị ánh".Normalize(System.Text.NormalizationForm.FormD);

        var error = StudentValidationHelper.ValidateFullName(typed);

        error.Should().Contain("gợi ý: Nguyễn Thị Ánh".Normalize(System.Text.NormalizationForm.FormC));
    }

    [Fact]
    public void OVR17_FullName_OtherRulesAreReportedFirst()
    {
        // The letter case is checked last: a name with a digit gets the character message, not a suggestion
        StudentValidationHelper.ValidateFullName("nguyễn văn 2").Should().Contain("ký tự '2' không hợp lệ");
        StudentValidationHelper.ValidateFullName("an").Should().Contain("ít nhất 2 từ");
    }
}
