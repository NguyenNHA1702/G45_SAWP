using System.Globalization;
using System.Text;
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

    // -----------------------------------------------------------------------------------------------------------------
    // Regular expressions. Each one says in words what it accepts, with examples that match and examples that do not.
    // [0-9] is written instead of \d on purpose: in .NET \d also matches full-width and other Unicode digits ("１２３").
    // -----------------------------------------------------------------------------------------------------------------

    // Student code: "HS" followed by 1 to 28 characters, each one an upper-case English letter (no accents), a digit,
    // "_" or "-".
    //   matches:        "HS2026001", "HS-1A_02"
    //   does not match: "hs2026001" (lower case), "HS" (nothing after HS), "HS 2026" (space), "HSĐ01" (accent)
    private static readonly Regex StudentCodeRegex = new(@"^HS[A-Z0-9_-]{1,28}$", RegexOptions.Compiled);

    // Phone number: exactly 10 ASCII digits, the first one 0.
    //   matches:        "0912345678"
    //   does not match: "912345678" (9 digits), "1912345678" (does not start with 0), "０９１２３４５６７８" (full-width)
    private static readonly Regex PhoneRegex = new(@"^0[0-9]{9}$", RegexOptions.Compiled);

    // Two or more whitespace characters in a row, or a single whitespace character that is not the ordinary space
    // (a tab, a line break, a non-breaking space …).
    //   matches:        "Nguyễn  Văn" (two spaces), "Nguyễn\tVăn" (tab), "Nguyễn\u00A0Văn" (non-breaking space)
    //   does not match: "Nguyễn Văn An" (single ordinary spaces)
    private static readonly Regex RepeatedOrSpecialSpaceRegex = new(@"\s{2,}|[^\S ]", RegexOptions.Compiled);

    // An HTML tag: "<", then any characters except ">", then ">".
    //   matches:        "<b>", "<script src=x>"
    //   does not match: "a < b" (no closing ">")
    private static readonly Regex HtmlTagRegex = new(@"<[^>]*>", RegexOptions.Compiled);

    // The class section letter after the grade ("A" in "1A"): exactly one English letter.
    //   matches:        "A", "b"
    //   does not match: "AB" (two letters), "1" (digit), "Đ" (accent)
    private static readonly Regex SectionSuffixRegex = new(@"^[A-Za-z]$", RegexOptions.Compiled);

    // -----------------------------------------------------------------------------------------------------------------
    // OVR-16: the letters of the Vietnamese alphabet (the same list as the frontend's utils/validation.ts).
    // -----------------------------------------------------------------------------------------------------------------

    // The letters that never carry a tone mark: the English alphabet (f, j, w, z included, as in names of ethnic
    // groups) and the Vietnamese letters with a stroke, a breve, a circumflex or a horn.
    private const string BaseLetters = "abcdefghijklmnopqrstuvwxyz" + "đ" + "ă" + "â" + "ê" + "ô" + "ơ" + "ư";

    // The twelve vowels; each one can also carry one of the five tone marks below.
    private static readonly string[] Vowels = { "a", "ă", "â", "e", "ê", "i", "o", "ô", "ơ", "u", "ư", "y" };

    // The five Vietnamese tone marks as Unicode "combining" characters. A combining character is not a letter by
    // itself: it is drawn on (or under) the letter just before it. "a" followed by U+0300 shows as "à" but is two
    // characters; to get the single character "à" the pair is composed (NFC, see ComposeLetter below).
    private static readonly string[] ToneMarks =
    {
        "\u0300", // dấu huyền – combining grave accent: a → à
        "\u0301", // dấu sắc – combining acute accent:   a → á
        "\u0303", // dấu ngã – combining tilde:          a → ã
        "\u0309", // dấu hỏi – combining hook above:     a → ả
        "\u0323", // dấu nặng – combining dot below:     a → ạ
    };

    /// <summary>Every letter a person name may contain, lower and upper case, each as one composed character.</summary>
    private static readonly HashSet<char> VietnameseLetters = BuildVietnameseLetters();

    /// <summary>Joins a letter and its marks into one character, e.g. "ê" + dấu sắc ("ê\u0301", two characters) → 'ế'.</summary>
    private static char ComposeLetter(string letterWithMarks)
    {
        var composed = letterWithMarks.Normalize(NormalizationForm.FormC);
        if (composed.Length != 1)
        {
            throw new InvalidOperationException($"'{letterWithMarks}' does not compose into a single character.");
        }
        return composed[0];
    }

    private static HashSet<char> BuildVietnameseLetters()
    {
        var letters = new HashSet<char>();

        foreach (var letter in BaseLetters)
        {
            letters.Add(letter);
            letters.Add(char.ToUpperInvariant(letter));
        }

        foreach (var vowel in Vowels)
        {
            foreach (var toneMark in ToneMarks)
            {
                var vowelWithTone = ComposeLetter(vowel + toneMark); // e.g. "ơ" + dấu ngã → 'ỡ'
                letters.Add(vowelWithTone);
                letters.Add(char.ToUpperInvariant(vowelWithTone));
            }
        }

        return letters;
    }

    /// <summary>The first character of the name that is neither a Vietnamese letter nor a space, or null if none.</summary>
    private static char? FindCharacterNotAllowedInName(string name)
    {
        foreach (var character in name)
        {
            var isSpace = character == ' ';
            var isVietnameseLetter = VietnameseLetters.Contains(character);
            if (!isSpace && !isVietnameseLetter)
            {
                return character;
            }
        }
        return null;
    }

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

        // Checked as typed: only leading/trailing spaces are ignored; repeated spaces are an error, not collapsed.
        // OVR-16: names from requests and import cells already arrive in the composed form (NFC, see UnicodeText); the
        // check converts again so a caller that skipped that step gets the same result.
        var name = fullName.Trim().Normalize(NormalizationForm.FormC);

        // OVR-16: at most 100 characters; no character minimum (the two-word rule below sets the shortest name, "Lê Y")
        if (name.Length > 100)
        {
            return $"Trường {fieldLabel} không được dài quá 100 ký tự.";
        }

        if (name.Contains('<') || name.Contains('>'))
        {
            return $"Trường {fieldLabel} không được chứa thẻ HTML.";
        }

        if (RepeatedOrSpecialSpaceRegex.IsMatch(name))
        {
            return $"Trường {fieldLabel} không được chứa nhiều khoảng trắng liền nhau, dấu tab hoặc xuống dòng.";
        }

        var characterNotAllowed = FindCharacterNotAllowedInName(name);
        if (characterNotAllowed != null)
        {
            return $"Trường {fieldLabel} chỉ được chứa chữ cái tiếng Việt và khoảng trắng, không được chứa chữ số hoặc ký tự đặc biệt (ký tự '{characterNotAllowed}' không hợp lệ).";
        }

        // OVR-16: a family name and a given name at least (Civil Code art. 26); a word may be a single letter
        var words = name.Split(' ');
        if (words.Length < 2)
        {
            return $"Trường {fieldLabel} phải gồm ít nhất họ và tên (ít nhất 2 từ).";
        }

        // OVR-17: each word starts with a capital letter, the rest is lower case. Refused with the suggested form;
        // the name is never capitalised here (checked as typed).
        var suggestedName = SuggestNameCapitalisation(name);
        if (name != suggestedName)
        {
            return $"Trường {fieldLabel} phải viết hoa chữ cái đầu của mỗi từ (gợi ý: {suggestedName}).";
        }

        return null;
    }

    /// <summary>
    /// OVR-17: the name with each word's first letter in upper case and the rest in lower case, e.g.
    /// "nguyễn văn AN" → "Nguyễn Văn An", "lê y" → "Lê Y". Only used to suggest the fix to the user; a name is never
    /// stored in this form unless the user accepts it. Expects a name that passes the OVR-16 checks (single spaces).
    /// </summary>
    public static string SuggestNameCapitalisation(string name)
    {
        var words = name.Split(' ');
        var capitalisedWords = new List<string>();
        foreach (var word in words)
        {
            if (word.Length == 0)
            {
                capitalisedWords.Add(word);
                continue;
            }

            var firstLetter = word.Substring(0, 1).ToUpperInvariant();
            var restOfWord = word.Substring(1).ToLowerInvariant();
            capitalisedWords.Add(firstLetter + restOfWord);
        }
        return string.Join(' ', capitalisedWords);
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

    /// <summary>Exactly one of <see cref="ImportRelationships"/> (leading/trailing spaces ignored); empty is not valid.</summary>
    public static bool TryParseRelationship(string? relationship, out Enums.RelationshipTypes type)
    {
        type = default;
        if (string.IsNullOrWhiteSpace(relationship)) return false;
        return ImportRelationships.TryGetValue(relationship.Trim().Normalize(System.Text.NormalizationForm.FormC), out type);
    }
}
