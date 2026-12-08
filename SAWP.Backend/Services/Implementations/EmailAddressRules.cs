using EmailValidation;

namespace Services.Implementations;

/// <summary>
/// The one email address check of SAWP, used by every service and importer. It lives in Services, not in
/// Core.Common, because it uses a package (EmailValidation) and the Core project has no package references.
/// Why this library: docs/dependencies.md.
/// </summary>
public static class EmailAddressRules
{
    // The longest email address that fits the SMTP path (RFC 5321: a 256-character path minus the "<" and ">").
    private const int EmailMaxLength = 254;

    /// <summary>
    /// Whether the text is an email address SAWP accepts. The format check is done by the EmailValidation library
    /// (RFC 5321 / 5322), which also refuses letters outside ASCII ("nguyễn@example.com") and one-word domains
    /// ("user@localhost"). On top of it SAWP refuses the two RFC forms that no school or personal mailbox uses:
    /// a quoted local part ("a b"@example.com) and an IP address instead of a domain (user@[127.0.0.1]).
    /// Checked as typed: only leading and trailing spaces are ignored.
    /// </summary>
    public static bool IsValid(string? email)
    {
        if (string.IsNullOrWhiteSpace(email))
        {
            return false;
        }

        var address = email.Trim();

        if (address.Length > EmailMaxLength)
        {
            return false;
        }

        var hasQuotedLocalPart = address.Contains('"');
        if (hasQuotedLocalPart)
        {
            return false;
        }

        var hasIpAddressDomain = address.Contains('[') || address.Contains(']');
        if (hasIpAddressDomain)
        {
            return false;
        }

        return EmailValidator.Validate(address, allowTopLevelDomains: false, allowInternational: false);
    }
}
