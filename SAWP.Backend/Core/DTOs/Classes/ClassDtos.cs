using Core.Common;
namespace Core.DTOs;

public class CreateSchoolYearDto
{
    public string YearName { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
}

public class SchoolYearDto
{
    public int Id { get; set; }
    public string YearName { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public bool IsActive { get; set; }

    /// <summary>Draft, Active or Archived (UC-13, BR-72).</summary>
    public string Status { get; set; } = Core.Constants.SchoolYearStatuses.Active;
    public int ClassCount { get; set; }
}

public class CreateClassDto
{
    public int SchoolYearId { get; set; }
    public string ClassName { get; set; } = string.Empty;
    public int Grade { get; set; }
    public int Capacity { get; set; } = 35;
}

public class UpdateClassDto
{
    public string ClassName { get; set; } = string.Empty;
    public int Grade { get; set; }
    public int Capacity { get; set; } = 35;
    public string Status { get; set; } = "Active";
}

public class ClassSummaryDto
{
    public int Id { get; set; }
    public int SchoolYearId { get; set; }
    public string SchoolYearName { get; set; } = string.Empty;
    public string ClassName { get; set; } = string.Empty;
    public int Grade { get; set; }
    public int Capacity { get; set; }
    public int EnrolledCount { get; set; }
    public string Status { get; set; } = "Active";
    public int? HomeroomTeacherId { get; set; }
    public int? HomeroomTeacherUserId { get; set; }
    public string? HomeroomTeacherName { get; set; }
    public string? HomeroomTeacherStaffCode { get; set; }

    /// <summary>Review mark of a class of a Draft school year (UC-14 A2, BR-72).</summary>
    public bool IsReviewed { get; set; }
    public DateTime? ReviewedAt { get; set; }
}

public class AssignTeacherDto
{
    public int StaffProfileId { get; set; }
    public int? TeacherUserId { get; set; }
    public DateTime? EffectiveDate { get; set; }
}

public class TeacherOptionDto
{
    public int StaffProfileId { get; set; }
    public int UserId { get; set; }
    [VietnameseText]
    public string FullName { get; set; } = string.Empty;
    public string StaffCode { get; set; } = string.Empty;
    public string Department { get; set; } = string.Empty;
    public string? CurrentHomeroomClassName { get; set; }
    public bool HasActiveHomeroom { get; set; }
}

public class AssignStudentsDto
{
    public List<int> StudentIds { get; set; } = new();

    /// <summary>
    /// OVR-23 (BR-79): Office Staff have seen the age warnings (MSG99, MSG324) of the selected students and checked the
    /// school's records. Without it nothing is assigned when a warning applies; the answer carries the warnings instead.
    /// </summary>
    public bool AgeWarningsAcknowledged { get; set; } = false;
}

public class RemoveStudentsBatchDto
{
    public List<int> StudentIds { get; set; } = new();
}

public class RosterStudentItemDto
{
    public int StudentId { get; set; }
    public string StudentCode { get; set; } = string.Empty;
    [VietnameseText]
    public string FullName { get; set; } = string.Empty;
    public DateTime DateOfBirth { get; set; }
    public string Gender { get; set; } = string.Empty;
    public string Status { get; set; } = "Active";
    public string? AvatarUrl { get; set; }
    [VietnameseText]
    public string? ResidentialArea { get; set; }
    public bool IsSpecialNeeds { get; set; }
    public string? SpecialNeedsNotes { get; set; }
    public DateTime EnrolledDate { get; set; }
    public string? PrimaryGuardianName { get; set; }
    public string? PrimaryGuardianPhone { get; set; }
    public string? PrimaryGuardianRelationship { get; set; }
    public string? EmergencyContactPhone { get; set; }
}

public class ClassRosterDto
{
    public int ClassId { get; set; }
    public string ClassName { get; set; } = string.Empty;
    public int Grade { get; set; }
    public string AcademicYear { get; set; } = string.Empty;
    public DateTime? SchoolYearStartDate { get; set; }
    public DateTime? SchoolYearEndDate { get; set; }
    public int Capacity { get; set; }
    public int TotalEnrolled { get; set; }
    public string? HomeroomTeacherName { get; set; }
    public string? HomeroomTeacherPhone { get; set; }
    public string? HomeroomTeacherEmail { get; set; }
    public List<RosterStudentItemDto> Students { get; set; } = new();
}

