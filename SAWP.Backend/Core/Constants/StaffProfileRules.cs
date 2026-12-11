namespace Core.Constants;

/// <summary>
/// The rules of the optional staff profile fields (UC-53 step 3 and A6, OVR-54). The account form and the staff import
/// check the same rules, so an account looks the same whichever way it was created.
/// </summary>
public static class StaffProfileRules
{
    /// <summary>Longest staff code the column holds; the format of BR-83 allows at most 30 characters (StaffCodeValidation).</summary>
    public const int MaxStaffCodeLength = 50;

    /// <summary>Longest position (the column length).</summary>
    public const int MaxPositionLength = 100;

    /// <summary>Longest department (the column length).</summary>
    public const int MaxDepartmentLength = 100;

    /// <summary>Field names used in the error messages (Vietnamese UI text).</summary>
    public const string PositionLabel = "chức vụ";
    public const string DepartmentLabel = "tổ / bộ phận";
}
