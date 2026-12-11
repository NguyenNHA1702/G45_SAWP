using Core.Common;
namespace Core.DTOs;

public class RoleOptionDto
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
    public string? Description { get; set; }
}

public class AdminUserDto
{
    public int Id { get; set; }
    public string Email { get; set; } = string.Empty;
    [VietnameseText]
    public string FullName { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public bool IsActive { get; set; }
    /// <summary>Account state: PendingActivation, Active or Deactivated (BR-63).</summary>
    public string Status { get; set; } = string.Empty;
    public bool CanDelete { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<string> Roles { get; set; } = new();
    public string? StaffCode { get; set; }
    public string? Position { get; set; }
    public string? Department { get; set; }
    public string? HomeroomClassName { get; set; }
}

public class CreateUserRequestDto
{
    public string Email { get; set; } = string.Empty;
    [VietnameseText]
    public string FullName { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    // No password: the account starts Disabled (unless EnableNow = true -> Pending Activation + sends activation link).
    public List<string> Roles { get; set; } = new();
    public bool EnableNow { get; set; } = false;
    public string? StaffCode { get; set; }
    public string? Position { get; set; }
    public string? Department { get; set; }
    public string? HomeroomClassName { get; set; }
}

public class AdminChangeEmailRequestDto
{
    public string NewEmail { get; set; } = string.Empty;
}

/// <summary>UC-53 A8 (OVR-66): the staff fields the System Administrator adds or corrects; an empty field becomes empty.</summary>
public class UpdateStaffProfileRequestDto
{
    public string? StaffCode { get; set; }
    public string? Position { get; set; }
    public string? Department { get; set; }
}

public class UpdateUserRolesRequestDto
{
    public List<string> Roles { get; set; } = new();
}

public class UpdateUserStatusRequestDto
{
    public bool IsActive { get; set; }
}

public class SchoolCalendarDayDto
{
    public int Id { get; set; }
    public int SchoolYearId { get; set; }
    public string? SchoolYearName { get; set; }
    public DateTime Date { get; set; }
    public bool IsSchoolDay { get; set; }
    public string? Note { get; set; }
}

public class UpdateCalendarDayDto
{
    public int? SchoolYearId { get; set; }
    public DateTime Date { get; set; }
    public bool IsSchoolDay { get; set; }
    public string? Note { get; set; }
}

public class UpdateCalendarRangeDto
{
    public int? SchoolYearId { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public bool IsSchoolDay { get; set; }
    public string? Note { get; set; }
}

// ---- GAP-05: Admin UC-54..UC-57 ----

public class PermissionDto
{
    public int Id { get; set; }
    public string Code { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Module { get; set; } = string.Empty;
    public string? Description { get; set; }
}

public class RolePermissionMatrixItemDto
{
    public int RoleId { get; set; }
    public string RoleName { get; set; } = string.Empty;
    public string? RoleDescription { get; set; }
    public List<string> GrantedPermissionCodes { get; set; } = new();
}

public class RolePermissionMatrixDto
{
    public List<PermissionDto> Permissions { get; set; } = new();
    public List<RolePermissionMatrixItemDto> Roles { get; set; } = new();
}

public class UpdateRolePermissionsDto
{
    public List<string> GrantedPermissionCodes { get; set; } = new();
}

public class AdminUserProfileLinkInfoDto
{
    public int UserId { get; set; }
    [VietnameseText]
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public List<string> Roles { get; set; } = new();
    public int? LinkedStaffProfileId { get; set; }
    public string? LinkedStaffLabel { get; set; }
    public int? LinkedGuardianId { get; set; }
    public string? LinkedGuardianLabel { get; set; }
}

