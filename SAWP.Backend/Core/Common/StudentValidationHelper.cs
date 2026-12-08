using System.Globalization;
using System.Net.Mail;
using System.Text.RegularExpressions;

namespace Core.Common;

public static class StudentValidationHelper
{
    private static readonly string[] StrictDateFormats =
    {
        "dd/MM/yyyy",
        "d/M/yyyy",
        "dd-MM-yyyy",
        "d-M-yyyy",
        "yyyy-MM-dd",
        "yyyy/MM/dd"
    };

    private static readonly string[] ExcelSlashDateFormats =
    {
        "dd/MM/yyyy",
        "d/M/yyyy"
    };

    private static readonly Regex StudentCodeRegex = new(@"^HS[A-Z0-9_-]{1,28}$", RegexOptions.Compiled);
    private static readonly Regex UsernameRegex = new(@"^[A-Za-z0-9][A-Za-z0-9._-]{1,48}[A-Za-z0-9]$", RegexOptions.Compiled);
    private static readonly Regex EmailLocalPartRegex = new(@"^[A-Za-z0-9!#$%&'*+/=?^_`{|}~.-]+$", RegexOptions.Compiled);
    private static readonly Regex EmailDomainLabelRegex = new(@"^[A-Za-z0-9](?:[A-Za-z0-9-]*[A-Za-z0-9])?$", RegexOptions.Compiled);
    private static readonly Regex EmailTldRegex = new(@"^[A-Za-z]{2,}$", RegexOptions.Compiled);
    // ASCII digits only: in .NET "\d" also matches full-width and other Unicode digits (e.g. "１２３")
    private static readonly Regex PhoneRegex = new(@"^0[0-9]{9}$", RegexOptions.Compiled);
    private static readonly Regex RepeatedOrSpecialSpaceRegex = new(@"\s{2,}|[^\S ]", RegexOptions.Compiled);
    private static readonly Regex ValidPersonNameRegex = new(@"^[\p{L}\s]+$", RegexOptions.Compiled);
    private static readonly Regex ContainsLetterRegex = new(@"\p{L}", RegexOptions.Compiled);
    private static readonly Regex HtmlTagRegex = new(@"<[^>]*>", RegexOptions.Compiled);
    private static readonly Regex SectionSuffixRegex = new(@"^[A-Za-z]$", RegexOptions.Compiled);

    /// <summary>
    /// The relationship labels an import file may use, exactly as the app shows them (UC-10). One guardian per
    /// student, so the father, the mother or a legal guardian.
    /// </summary>
    public static readonly IReadOnlyDictionary<string, Enums.RelationshipTypes> ImportRelationships =
        new Dictionary<string, Enums.RelationshipTypes>(StringComparer.Ordinal)
        {
            ["Bố"] = Enums.RelationshipTypes.Father,
            ["Mẹ"] = Enums.RelationshipTypes.Mother,
            ["Người giám hộ"] = Enums.RelationshipTypes.Guardian,
        };

    public static bool TryParseStrictDate(string? raw, out DateTime parsed)
    {
        parsed = default;
        if (string.IsNullOrWhiteSpace(raw)) return false;
        var trimmed = raw.Trim();
        return DateTime.TryParseExact(
            trimmed,
            StrictDateFormats,
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out parsed);
    }

    /// <summary>
    /// Strict Excel date parser: only accepts dd/MM/yyyy or d/M/yyyy (rejects dd-MM-yyyy and non-slash formats).
    /// </summary>
    public static bool TryParseExcelDateSlashOnly(string? raw, out DateTime parsed)
    {
        parsed = default;
        if (string.IsNullOrWhiteSpace(raw)) return false;
        var trimmed = raw.Trim();
        return DateTime.TryParseExact(
            trimmed,
            ExcelSlashDateFormats,
            CultureInfo.InvariantCulture,
            DateTimeStyles.None,
            out parsed);
    }

    /// <summary>Checked as typed (only leading/trailing spaces ignored): "HS", then upper-case letters, digits, '_' or '-', 3–30 characters.</summary>
    public static bool IsValidStudentCode(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return false;
        return StudentCodeRegex.IsMatch(code.Trim());
    }

    /// <summary>Column length of Students.ResidentialArea: one limit for the forms and the imports.</summary>
    public const int ResidentialAreaMaxLength = 200;

    /// <summary>Column length of Students.SpecialNeedsNotes.</summary>
    public const int SpecialNeedsNotesMaxLength = 250;

    public const string StudentCodeRule = "bắt đầu bằng 'HS', 3–30 ký tự, chỉ gồm chữ in hoa không dấu, chữ số, '-' hoặc '_', không khoảng trắng";

    public static string? ValidateFullName(string? fullName, string fieldLabel = "họ và tên học sinh")
    {
        if (string.IsNullOrWhiteSpace(fullName))
            return $"Thiếu {fieldLabel}.";

        // Checked as typed: only leading/trailing spaces are ignored; repeated spaces are an error, not collapsed
        var cleaned = fullName.Trim();
        if (cleaned.Length < 2 || cleaned.Length > 100)
            return $"Độ dài {fieldLabel} phải từ 2 đến 100 ký tự.";

        if (cleaned.Contains('<') || cleaned.Contains('>'))
            return $"Trường {fieldLabel} không được chứa thẻ HTML.";

        if (!ValidPersonNameRegex.IsMatch(cleaned) || !ContainsLetterRegex.IsMatch(cleaned))
            return $"Trường {fieldLabel} chỉ được chứa chữ cái và khoảng trắng, không được chứa chữ số hoặc ký tự đặc biệt.";

        if (RepeatedOrSpecialSpaceRegex.IsMatch(cleaned))
            return $"Trường {fieldLabel} không được chứa nhiều khoảng trắng liền nhau, dấu tab hoặc xuống dòng.";

        return null;
    }

    public static string? ValidateClassNameForGrade(string? className, int grade)
    {
        if (string.IsNullOrWhiteSpace(className))
            return "Vui lòng nhập tên lớp học.";

        var trimmed = className.Trim();
        if (trimmed.Contains('<') || trimmed.Contains('>') || HtmlTagRegex.IsMatch(trimmed))
            return "Tên lớp học không được chứa thẻ HTML hoặc ký tự đặc biệt.";

        if (!Regex.IsMatch(trimmed, $"^{grade}[A-Za-z]$"))
            return $"Tên lớp '{trimmed}' không hợp lệ với Khối {grade}. Quy tắc đặt tên: Khối ({grade}) + 1 chữ cái phân lớp (ví dụ: {grade}A, {grade}B).";

        return null;
    }

    public static bool IsValidSectionSuffix(string? suffix)
        => !string.IsNullOrWhiteSpace(suffix) && SectionSuffixRegex.IsMatch(suffix.Trim());

    public static bool ContainsHtmlTags(string? input)
        => !string.IsNullOrWhiteSpace(input) && (input.Contains('<') || input.Contains('>') || HtmlTagRegex.IsMatch(input));

    /// <summary>
    /// Exactly "Nam" or "Nữ" (leading/trailing spaces ignored); other spellings ("nam", "Male", "Nu") are errors, not
    /// mapped. The comparison ignores only the Unicode encoding form (NFC/NFD), which the user cannot see.
    /// </summary>
    public static bool TryNormalizeGender(string? raw, out string normalized)
    {
        normalized = string.Empty;
        if (string.IsNullOrWhiteSpace(raw)) return false;

        var trimmed = raw.Trim().Normalize(System.Text.NormalizationForm.FormC);
        if (trimmed == "Nam" || trimmed == "Nữ")
        {
            normalized = trimmed;
            return true;
        }
        return false;
    }

    public static string? ValidateBirthDateAndAge(DateTime dob, int? referenceYear = null, bool allowAgeException = false)
    {
        if (dob == default || dob.Year < 1900)
            return "Ngày sinh không hợp lệ.";

        var today = DateTime.UtcNow.Date;
        if (dob.Date >= today.AddDays(1))
            return "Ngày sinh không hợp lệ (không thể là ngày trong tương lai).";

        var refYear = (referenceYear.HasValue && referenceYear.Value >= 2000) ? referenceYear.Value : today.Year;
        var age = refYear - dob.Year;
        if (age < 5)
            return $"Độ tuổi học sinh tiểu học không hợp lệ ({age} tuổi). Tuổi hợp lệ phải từ 5 đến 15 tuổi.";

        if (age > 15 && !allowAgeException)
            return $"Độ tuổi học sinh tiểu học không hợp lệ ({age} tuổi). Tuổi hợp lệ phải từ 5 đến 15 tuổi. Nếu là trường hợp ngoại lệ quá tuổi, vui lòng xác nhận ngoại lệ.";

        return null;
    }

    public static string? ValidateAgeForGrade(DateTime dob, int grade, int? schoolYearStartYear = null, bool isSpecialNeeds = false, bool allowAgeException = false)
    {
        var baseError = ValidateBirthDateAndAge(dob, schoolYearStartYear, allowAgeException);
        if (baseError != null) return baseError;

        if (grade >= 1 && grade <= 5)
        {
            var refYear = (schoolYearStartYear.HasValue && schoolYearStartYear.Value >= 2000) ? schoolYearStartYear.Value : DateTime.UtcNow.Year;
            var age = refYear - dob.Year;
            var minAge = Math.Max(5, grade + 4);
            var maxAge = isSpecialNeeds ? 15 : Math.Min(15, grade + 9);
            if (age < minAge)
            {
                return $"Độ tuổi của học sinh ({age} tuổi) không phù hợp với Khối {grade} (yêu cầu từ {minAge} đến {maxAge} tuổi).";
            }

            if (age > maxAge && !(allowAgeException && age > 15))
            {
                return $"Độ tuổi của học sinh ({age} tuổi) không phù hợp với Khối {grade} (yêu cầu từ {minAge} đến {maxAge} tuổi).";
            }
        }

        return null;
    }

    public static bool IsOverPrimaryAge(DateTime dob, int? referenceYear = null)
    {
        if (dob == default || dob.Year < 1900) return false;
        var refYear = (referenceYear.HasValue && referenceYear.Value >= 2000) ? referenceYear.Value : DateTime.UtcNow.Year;
        return (refYear - dob.Year) > 15;
    }

    public const string GuardianNameMissing = "Vui lòng nhập Họ tên phụ huynh.";
    public const string GuardianAddressMissing = "Vui lòng nhập Địa chỉ của phụ huynh.";
    public const string GuardianContactMissing = "Vui lòng nhập SĐT hoặc Email của phụ huynh (ít nhất một).";

    /// <summary>
    /// OVR-15: every guardian record has a name, an address and at least one way to reach the guardian (phone or email).
    /// Returns the message of each missing part; the format of a given value is checked separately.
    /// </summary>
    public static List<string> MissingGuardianFields(string? fullName, string? address, string? phone, string? email)
    {
        var missing = new List<string>();
        if (string.IsNullOrWhiteSpace(fullName)) missing.Add(GuardianNameMissing);
        if (string.IsNullOrWhiteSpace(address)) missing.Add(GuardianAddressMissing);
        if (string.IsNullOrWhiteSpace(phone) && string.IsNullOrWhiteSpace(email)) missing.Add(GuardianContactMissing);
        return missing;
    }

    public static bool IsValidPhone(string? phone)
    {
        if (string.IsNullOrWhiteSpace(phone)) return true;
        return PhoneRegex.IsMatch(phone.Trim());
    }

    public static string? ValidateUsername(string? username)
    {
        if (string.IsNullOrWhiteSpace(username))
            return "Tên đăng nhập là bắt buộc.";

        var trimmed = username.Trim();
        if (trimmed.Any(char.IsWhiteSpace))
            return "Tên đăng nhập không được chứa khoảng trắng.";

        if (ContainsHtmlTags(trimmed) || trimmed.Contains("..") || !UsernameRegex.IsMatch(trimmed))
            return "Tên đăng nhập phải từ 3 đến 50 ký tự, bắt đầu và kết thúc bằng chữ cái hoặc chữ số, chỉ gồm chữ cái không dấu, chữ số và '.', '_', '-' (không chứa '..').";

        return null;
    }

    public static bool IsValidEmail(string? email)
    {
        if (string.IsNullOrWhiteSpace(email)) return false;
        var trimmed = email.Trim();
        if (trimmed.Length > 254 || trimmed.Any(char.IsWhiteSpace) || ContainsHtmlTags(trimmed))
            return false;

        if (!System.Text.Ascii.IsValid(trimmed))
            return false;

        var atIndex = trimmed.IndexOf('@');
        if (atIndex <= 0 || atIndex != trimmed.LastIndexOf('@'))
            return false;

        var localPart = trimmed[..atIndex];
        var domain = trimmed[(atIndex + 1)..];

        if (localPart.Length is < 1 or > 64)
            return false;
        if (localPart.StartsWith('.') || localPart.EndsWith('.') || localPart.Contains(".."))
            return false;
        if (!EmailLocalPartRegex.IsMatch(localPart))
            return false;

        if (domain.Length is < 1 or > 253)
            return false;
        if (!domain.Contains('.') || domain.StartsWith('.') || domain.EndsWith('.') || domain.Contains(".."))
            return false;

        var labels = domain.Split('.');
        if (labels.Length < 2)
            return false;
        foreach (var label in labels)
        {
            if (label.Length is < 1 or > 63 || !EmailDomainLabelRegex.IsMatch(label))
                return false;
        }
        if (!EmailTldRegex.IsMatch(labels[^1]))
            return false;

        return MailAddress.TryCreate(trimmed, out var parsed) && parsed.Address == trimmed;
    }

    public static string NormalizeWhitespace(string value) =>
        Regex.Replace(value.Trim(), @"\s+", " ");

    /// <summary>Exactly one of <see cref="ImportRelationships"/> (leading/trailing spaces ignored); empty is not valid.</summary>
    public static bool TryParseRelationship(string? relationship, out Enums.RelationshipTypes type)
    {
        type = default;
        if (string.IsNullOrWhiteSpace(relationship)) return false;
        return ImportRelationships.TryGetValue(relationship.Trim().Normalize(System.Text.NormalizationForm.FormC), out type);
    }
}
