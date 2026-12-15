using System.Text;
using Core.Constants;
using Core.Entities;

namespace Services.Implementations;

/// <summary>
/// OVR-67: a form or an import row whose guardian email is already on a guardian record must give the same guardian
/// data as that record. Any difference is refused: it is either another person (a mistyped or copied email would show the
/// child to another family) or an old value, and SAWP cannot tell which. Nothing is dropped silently.
/// </summary>
public static class GuardianDifferences
{
    // The placeholders of MSG347 and MSG348
    private const string GuardianNamePlaceholder = "{guardianName}";
    private const string FieldNamePlaceholder = "{fieldName}";
    private const string StoredValuePlaceholder = "{storedValue}";

    /// <summary>MSG347 when the typed name is not the name of <paramref name="record"/>; null when it is the same.</summary>
    public static string? NameError(Guardian record, string? typedName)
    {
        if (IsSameText(record.FullName, typedName))
        {
            return null;
        }
        return SystemMessages.MSG347.Content.Replace(GuardianNamePlaceholder, record.FullName);
    }

    /// <summary>
    /// MSG348 when the typed value differs from the stored one; null when they are equal or one of them is empty. An empty
    /// typed value says nothing, and an empty stored value is filled from the form or the row.
    /// </summary>
    public static string? ValueError(Guardian record, string fieldName, string? storedValue, string? typedValue)
    {
        if (string.IsNullOrWhiteSpace(storedValue) || string.IsNullOrWhiteSpace(typedValue))
        {
            return null;
        }
        if (IsSameText(storedValue, typedValue))
        {
            return null;
        }
        return SystemMessages.MSG348.Content
            .Replace(FieldNamePlaceholder, fieldName)
            .Replace(GuardianNamePlaceholder, record.FullName)
            .Replace(StoredValuePlaceholder, storedValue.Trim());
    }

    /// <summary>
    /// True when both texts are the same apart from letter case, outer spaces and the two ways Unicode can store a
    /// Vietnamese letter (OVR-16). Any other difference counts: "Lan" and "Loan" are not the same name.
    /// </summary>
    public static bool IsSameText(string? firstText, string? secondText)
    {
        var first = (firstText ?? string.Empty).Trim().Normalize(NormalizationForm.FormC);
        var second = (secondText ?? string.Empty).Trim().Normalize(NormalizationForm.FormC);
        return string.Equals(first, second, StringComparison.OrdinalIgnoreCase);
    }
}
