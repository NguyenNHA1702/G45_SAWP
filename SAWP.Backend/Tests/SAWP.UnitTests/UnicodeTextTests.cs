using System.Reflection;
using System.Text;
using System.Text.Json;
using Core.Common;
using Core.DTOs;
using FluentAssertions;
using Xunit;

namespace SAWP.UnitTests;

/// <summary>
/// OVR-16: person names and addresses enter SAWP in the composed Unicode form (NFC); every other field (codes, emails,
/// phones, passwords) is read exactly as typed.
/// </summary>
public class UnicodeTextTests
{
    private const string Composed = "Nguyễn Thị Ánh Tuyết";
    private static readonly string Decomposed = Composed.Normalize(NormalizationForm.FormD);
    private const string KelvinSign = "K"; // looks like "K"; NFC turns it into the ASCII "K"

    // The API's request settings (Program.cs registers no string converter of its own)
    private static readonly JsonSerializerOptions ApiOptions = new(JsonSerializerDefaults.Web);

    [Fact]
    public void OVR16_Nfc_ComposesAndKeepsTheVisibleText()
    {
        Decomposed.Should().NotBe(Composed, "the test needs the two forms to differ");
        UnicodeText.Nfc(Decomposed).Should().Be(Composed);
        UnicodeText.Nfc(Composed).Should().BeSameAs(Composed, "text already composed is returned as is");
        UnicodeText.Nfc(null).Should().BeNull();
    }

    [Fact]
    public void OVR16_NamesAndAddresses_ArriveComposed_OtherFieldsAsTyped()
    {
        var email = "me" + KelvinSign + "@example.com";
        var json = JsonSerializer.Serialize(new { fullName = Decomposed, address = Decomposed, email, phoneNumber = "0901234567" });

        var dto = JsonSerializer.Deserialize<GuardianInputDto>(json, ApiOptions)!;

        dto.FullName.Should().Be(Composed);
        dto.Address.Should().Be(Composed);
        dto.Email.Should().Be(email, "an email is read as typed, so its own check refuses the look-alike K");
    }

    [Fact]
    public void OVR16_StudentCode_KelvinSign_StaysAsTyped()
    {
        var code = "HS2026" + KelvinSign + "01";
        var json = JsonSerializer.Serialize(new { studentCode = code, fullName = Decomposed });

        var dto = JsonSerializer.Deserialize<CreateStudentDto>(json, ApiOptions)!;

        dto.StudentCode.Should().Be(code);
        StudentValidationHelper.IsValidStudentCode(dto.StudentCode).Should().BeFalse();
        dto.FullName.Should().Be(Composed);
    }

    [Fact]
    public void OVR16_Passwords_StayAsSent()
    {
        var password = "Mậtkhẩu1!".Normalize(NormalizationForm.FormD);
        var json = JsonSerializer.Serialize(new { email = "a@school.edu.vn", password });

        JsonSerializer.Deserialize<LoginRequestDto>(json, ApiOptions)!.Password.Should().Be(password);
    }

    [Fact]
    public void OVR16_NullStringsStayNull()
    {
        var dto = JsonSerializer.Deserialize<GuardianInputDto>("{\"fullName\":\"Lê Y\",\"address\":null}", ApiOptions)!;
        dto.Address.Should().BeNull();
    }

    /// <summary>A name or address property added later without the attribute would keep a decomposed value.</summary>
    [Fact]
    public void OVR16_EveryNameAndAddressPropertyOfADto_IsMarked()
    {
        var names = new[] { "FullName", "GuardianName", "Address", "ResidentialArea" };
        var unmarked = typeof(GuardianInputDto).Assembly.GetTypes()
            .Where(t => t.Namespace?.StartsWith("Core.DTOs") == true)
            .SelectMany(t => t.GetProperties(BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly))
            .Where(p => p.PropertyType == typeof(string) && names.Contains(p.Name))
            .Where(p => p.GetCustomAttribute<VietnameseTextAttribute>() == null)
            .Select(p => $"{p.DeclaringType!.Name}.{p.Name}")
            .ToList();

        unmarked.Should().BeEmpty("every person name and address of a DTO carries [VietnameseText]");
    }
}
