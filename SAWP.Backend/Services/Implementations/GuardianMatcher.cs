using System.Net.Mail;
using Core.Entities;

namespace Services.Implementations;

/// <summary>How a guardian from an import row or a form relates to the existing guardian records.</summary>
public enum GuardianMatchKind
{
    /// <summary>No guardian given.</summary>
    None,
    /// <summary>No record matches: a new guardian record is created.</summary>
    New,
    /// <summary>One record matches exactly by the email on the guardian record: it is reused.</summary>
    Reused,
    /// <summary>Several records share the email, so the match is ambiguous.</summary>
    Conflict
}

public sealed record GuardianMatch(GuardianMatchKind Kind, Guardian? Record, string? Note)
{
    /// <summary>A guardian can receive an account only with an email address and no account yet (BR-64).</summary>
    public static bool IsEligibleForAccount(string? email, Guardian? record) =>
        record?.UserId == null
        && !string.IsNullOrWhiteSpace(string.IsNullOrWhiteSpace(record?.Email) ? email : record.Email);
}

/// <summary>
/// UC-09 A3, BR-66: an existing guardian record is reused only when the email address on the guardian record matches
/// exactly (case-insensitive, as email addresses are). Phone numbers, names and account emails are never used to
/// match. The guardian ID number (CMND/CCCD) is not kept (see docs/guardian-id-number-removal.md).
/// </summary>
public static class GuardianMatcher
{
    /// <summary>Comparison key only; the stored email stays as typed (trimmed).</summary>
    public static string NormalizeEmail(string? value) =>
        string.IsNullOrWhiteSpace(value) ? string.Empty : value.Trim().ToLowerInvariant();

    public static bool IsValidEmail(string? value) =>
        Core.Common.StudentValidationHelper.IsValidEmail(value);

    /// <summary>Matches against <paramref name="candidates"/> (existing records plus records created earlier in the same import).</summary>
    public static GuardianMatch Match(string? fullName, string? email, IEnumerable<Guardian> candidates)
    {
        if (string.IsNullOrWhiteSpace(fullName))
        {
            return new GuardianMatch(GuardianMatchKind.None, null, null);
        }

        var mail = NormalizeEmail(email);
        if (mail.Length == 0)
        {
            return new GuardianMatch(GuardianMatchKind.New, null, null);
        }

        var byEmail = candidates.Where(g => NormalizeEmail(g.Email) == mail).ToList();
        if (byEmail.Count > 1)
        {
            return new GuardianMatch(GuardianMatchKind.Conflict, null, Core.Constants.SystemMessages.MSG112.Content);
        }

        var record = byEmail.FirstOrDefault();
        if (record == null)
        {
            return new GuardianMatch(GuardianMatchKind.New, null, null);
        }

        var note = string.Equals(record.FullName?.Trim(), fullName.Trim(), StringComparison.OrdinalIgnoreCase)
            ? null
            : $"Dùng hồ sơ có sẵn \"{record.FullName}\" (họ tên trong dữ liệu khác).";
        return new GuardianMatch(GuardianMatchKind.Reused, record, note);
    }

    /// <summary>Fills only the empty contact fields of a reused record; existing values are never overwritten.</summary>
    public static bool FillEmptyFields(Guardian record, string? phone, string? email)
    {
        var changed = false;
        if (string.IsNullOrWhiteSpace(record.PhoneNumber) && !string.IsNullOrWhiteSpace(phone))
        {
            record.PhoneNumber = phone.Trim();
            changed = true;
        }
        if (string.IsNullOrWhiteSpace(record.Email) && !string.IsNullOrWhiteSpace(email))
        {
            record.Email = email.Trim();
            changed = true;
        }
        return changed;
    }
}
