using System.Text.RegularExpressions;
using Core.Constants;

namespace Core.Common;

/// <summary>
/// The staff code rule (OVR-66, BR-83), shared by the account form, the staff import, a role change and the staff
/// profile edit. A Teacher account needs a staff code, because the class import names a homeroom Teacher by it; for the
/// other staff roles the code is optional (OVR-54). The format is fixed by SAWP, like the student code (MSG97).
/// </summary>
public static class StaffCodeValidation
{
    /// <summary>
    /// A staff code as typed: 3 to 30 characters, an upper-case letter A–Z first, then upper-case letters A–Z,
    /// digits, "-" or "_". No spaces, no lower-case letters, no Vietnamese accents.
    /// Matches: "GV001", "NV-12", "STF0042", "GV_TOAN_01". Does not match: "gv001" (lower case), "GV 01" (space),
    /// "001GV" (starts with a digit), "GV" (too short), "GVĐ01" (accented letter).
    /// </summary>
    private static readonly Regex StaffCodeFormat = new(@"^[A-Z][A-Z0-9_-]{2,29}$", RegexOptions.Compiled);

    /// <summary>True when the code (leading and trailing spaces ignored) has the format of BR-83.</summary>
    public static bool HasValidFormat(string code)
    {
        return StaffCodeFormat.IsMatch(code.Trim());
    }

    /// <summary>
    /// Checks a staff code for an account with or without the Teacher role. Returns null when the code is valid, or the
    /// message that refuses it: MSG343 when a Teacher has no code, MSG342 when the format is wrong. Uniqueness is checked
    /// by the caller, which knows the other staff profiles.
    /// </summary>
    public static string? Check(string? staffCode, bool isTeacher)
    {
        var hasCode = !string.IsNullOrWhiteSpace(staffCode);
        if (!hasCode)
        {
            if (isTeacher)
            {
                return SystemMessages.MSG343.Content;
            }
            return null;
        }
        if (!HasValidFormat(staffCode!))
        {
            return SystemMessages.MSG342.Content;
        }
        return null;
    }
}
