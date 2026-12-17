using System.Text.Json.Serialization;
using Core.Common;
namespace Core.DTOs;

public class GuardianInputDto
{
    [VietnameseText]
    public string FullName { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }

    /// <summary>Contact email of the guardian record; needed for an account later (BR-64).</summary>
    public string? Email { get; set; }

    public string? Occupation { get; set; }
    [VietnameseText]
    public string? Address { get; set; }
    public int Relationship { get; set; } = 3; // RelationshipTypes.Guardian = 3
    public bool IsPrimaryContact { get; set; } = true;
}

public class CreateStudentDto
{
    public string StudentCode { get; set; } = string.Empty;
    [VietnameseText]
    public string FullName { get; set; } = string.Empty;
    public DateTime DateOfBirth { get; set; }
    public string Gender { get; set; } = string.Empty;
    // OVR-18: no InitialClassId; a student is created without a class.
    public string? AvatarUrl { get; set; }
    public string? Status { get; set; } = "Active";
    [VietnameseText]
    public string? ResidentialArea { get; set; }
    public bool IsSpecialNeeds { get; set; } = false;
    public string? SpecialNeedsNotes { get; set; }

    /// <summary>
    /// OVR-23 (BR-79): Office Staff have seen the age warning (MSG98) and checked the school's records. Without it a
    /// student whose age is outside the standard ages is not saved; the answer carries the warning instead.
    /// </summary>
    public bool AgeWarningAcknowledged { get; set; } = false;
    public GuardianInputDto? InitialGuardian { get; set; }
}

public class UpdateStudentDto
{
    [VietnameseText]
    public string FullName { get; set; } = string.Empty;
    public DateTime DateOfBirth { get; set; }
    public string Gender { get; set; } = string.Empty;
    public string Status { get; set; } = "Active";
    public string? AvatarUrl { get; set; }
    [VietnameseText]
    public string? ResidentialArea { get; set; }
    public bool IsSpecialNeeds { get; set; } = false;
    public string? SpecialNeedsNotes { get; set; }
    public int? CurrentClassId { get; set; }

    /// <summary>
    /// OVR-23 (BR-79): Office Staff have seen the age warning (MSG98, MSG99 or MSG324) of a changed date of birth and
    /// checked the school's records. Without it the change is not saved; the answer carries the warning instead.
    /// </summary>
    public bool AgeWarningAcknowledged { get; set; } = false;
}

public class StudentGuardianItemDto
{
    public int GuardianId { get; set; }
    public int? UserId { get; set; } // null = guardian record without an account
    [VietnameseText]
    public string FullName { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string? Email { get; set; }
    public string? Occupation { get; set; }
    [VietnameseText]
    public string? Address { get; set; }
    public int Relationship { get; set; }
    public string RelationshipName { get; set; } = string.Empty;
    public bool IsPrimaryContact { get; set; }
}

public class StudentProfileDto
{
    public int Id { get; set; }
    public string StudentCode { get; set; } = string.Empty;
    [VietnameseText]
    public string FullName { get; set; } = string.Empty;
    public DateTime DateOfBirth { get; set; }
    public string Gender { get; set; } = string.Empty;
    public DateTime EnrollmentDate { get; set; }
    public string Status { get; set; } = "Active";
    public string? AvatarUrl { get; set; }
    [VietnameseText]
    public string? ResidentialArea { get; set; }
    public bool IsSpecialNeeds { get; set; }
    public string? SpecialNeedsNotes { get; set; }
    public int? CurrentClassId { get; set; }
    public string? CurrentClassName { get; set; }
    public int? CurrentGrade { get; set; }
    public string? HomeroomTeacherName { get; set; }
    [VietnameseText]
    public string? Address { get; set; }
    public string? PrimaryGuardianName { get; set; }
    public string? PrimaryGuardianPhone { get; set; }
    public int GuardiansCount { get; set; }
    public DateTime CreatedAt { get; set; }
    public List<StudentGuardianItemDto> Guardians { get; set; } = new();
}

public class StudentFilterDto
{
    public string? SearchTerm { get; set; }
    public string? Keyword { get; set; }
    public int? Grade { get; set; }
    public int? ClassId { get; set; }
    public bool? UnassignedOnly { get; set; }
    public string? Status { get; set; }
    public int? SchoolYearId { get; set; }
    public int PageIndex { get; set; } = 1;
    public int PageSize { get; set; } = 20;
}

public class DuplicateCheckResultDto
{
    public bool IsDuplicate { get; set; }
    public string StudentCode { get; set; } = string.Empty;
    public StudentProfileDto? ExistingStudent { get; set; }
    public string Message { get; set; } = string.Empty;
}

public class ResolveDuplicateStudentDto
{
    public string StudentCode { get; set; } = string.Empty;
    /// <summary>
    /// Action: "Merge", "Overwrite", or "Rename"
    /// </summary>
    public string Action { get; set; } = "Merge";
    public string? ResolutionAction { get; set; }
    public int? ExistingStudentId { get; set; }
    public string? NewStudentCode { get; set; }
    public CreateStudentDto ProfileData { get; set; } = new();
    public CreateStudentDto? NewStudentData { get; set; }
}

// Import workflow: planned redesign, see docs/import-workflow-redesign.md. Do not change the import flow, its
// validation messages or its result model unless the team agreed on the task; keep the rules listed there.
public class ImportStudentRowDto
{
    public int RowNumber { get; set; }
    public string StudentCode { get; set; } = string.Empty;
    [VietnameseText]
    public string FullName { get; set; } = string.Empty;
    public string DateOfBirth { get; set; } = string.Empty;
    public string Gender { get; set; } = string.Empty;
    /// <summary>Preview only: active class name of an existing (duplicate) student in DB; never read from Excel or used to assign classes.</summary>
    public string ClassName { get; set; } = string.Empty;
    [VietnameseText]
    public string? ResidentialArea { get; set; }
    public bool IsSpecialNeeds { get; set; } = false;
    public string? SpecialNeedsNotes { get; set; }
    [VietnameseText]
    public string GuardianName { get; set; } = string.Empty;
    public string GuardianPhone { get; set; } = string.Empty;
    public string? GuardianEmail { get; set; }
    public string Relationship { get; set; } = string.Empty;

    /// <summary>Preview only (UC-10 step 3): "New", "Reused", "Conflict" or "None"; recomputed when the import is confirmed.</summary>
    public string GuardianMatch { get; set; } = "None";
    public string? GuardianMatchNote { get; set; }

    /// <summary>Preview only: the guardian has an email address and no account, so an account can be requested later (BR-64).</summary>
    public bool GuardianEligibleForAccount { get; set; }

    /// <summary>Preview only: the row has an age warning (OVR-23, BR-79) that must be acknowledged before the import.</summary>
    public bool HasAgeWarning { get; set; } = false;

    /// <summary>Update preview only (UC-10 A6): the row has a warning about the records it changes (MSG336, MSG337).</summary>
    public bool HasRecordWarning { get; set; } = false;
    public bool IsValid { get; set; } = true;
    public bool IsDuplicate { get; set; } = false;
    // Not sent to the web client: the same texts are in Messages, with their column and value (the answer of a large
    // file was several megabytes larger with them). The server still uses them while it checks the rows.
    [JsonIgnore]
    public string? ErrorMessage { get; set; }
    /// <summary>Every check the row failed, one message each (ErrorMessage joins them); the texts of the error messages.</summary>
    [JsonIgnore]
    public List<string> Errors { get; set; } = new();

    /// <summary>Preview only: what happens to the row (<see cref="ImportRowOutcomes"/>).</summary>
    public string Outcome { get; set; } = ImportRowOutcomes.Create;

    /// <summary>Preview only: every finding of the row with its column and the value as typed (errors and warnings).</summary>
    public List<ImportMessageDto> Messages { get; set; } = new();
}

public class ImportStudentsConfirmDto
{
    /// <summary>Every row of the file (OVR-13: all or nothing, so no row is left out).</summary>
    public List<ImportStudentRowDto> ValidRows { get; set; } = new();

    /// <summary><see cref="ImportModes"/>: New (default for older clients) or Update.</summary>
    public string Mode { get; set; } = ImportModes.New;
    public int? SchoolYearId { get; set; }

    /// <summary>OVR-23 (BR-79): Office Staff acknowledged every age warning of the preview.</summary>
    public bool AgeWarningsAcknowledged { get; set; } = false;

    /// <summary>UC-10 A6 (BR-77): Office Staff acknowledged every MSG336 and MSG337 warning of the update preview.</summary>
    public bool RecordWarningsAcknowledged { get; set; } = false;
}

public class ImportStudentsResultDto
{
    public int TotalRows { get; set; }
    public int SuccessCount { get; set; }
    public int SkippedCount { get; set; }
    public int ErrorCount { get; set; }
    public List<string> ImportedStudentCodes { get; set; } = new();
    public List<string> Errors { get; set; } = new();

    /// <summary>Update only: rows that matched the stored record, so nothing was changed.</summary>
    public int UnchangedCount { get; set; }

    /// <summary>Update only: guardian records the file changed (one record shared by siblings counts once).</summary>
    public int GuardiansUpdated { get; set; }

    /// <summary>Every row sent to the confirm step with what was done with it (for the result file).</summary>
    public List<ImportRowResultDto> RowResults { get; set; } = new();

    public int GuardiansCreated { get; set; }
    public int GuardiansReused { get; set; }

    /// <summary>Imported guardians without an email address: not eligible for an account (UC-10 A4).</summary>
    public int GuardiansWithoutEmail { get; set; }

    /// <summary>Guardian records from this import that have an email and no account (for an account request, UC-10 A5).</summary>
    public List<int> GuardiansEligibleForAccountIds { get; set; } = new();
}

/// <summary>A guardian record found by search (UC-11 step 2).</summary>
public class GuardianRecordDto
{
    public int Id { get; set; }
    [VietnameseText]
    public string FullName { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string? Email { get; set; }
    public bool HasAccount { get; set; }
    public int LinkedStudentCount { get; set; }
}

/// <summary>UC-11: link an existing guardian record (GuardianId) or a new one (NewGuardian) to a student.</summary>
public class LinkGuardianRequestDto
{
    public int? GuardianId { get; set; }
    public GuardianInputDto? NewGuardian { get; set; }
    public int Relationship { get; set; } = 3;
    public bool IsPrimaryContact { get; set; }
}

/// <summary>UC-11: change the relationship type or the primary contact of an existing link.</summary>
public class UpdateGuardianLinkRequestDto
{
    public int Relationship { get; set; } = 3;
    public bool IsPrimaryContact { get; set; }
}

/// <summary>UC-12: Office Staff updates contact info of a Guardian record.</summary>
public class UpdateGuardianContactDto
{
    [VietnameseText]
    public string FullName { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string? Email { get; set; }
    public string? Occupation { get; set; }
    [VietnameseText]
    public string? Address { get; set; }
}

/// <summary>GAP-02 (UC-13): Aggregated chronological student history timeline.</summary>
public class StudentHistoryDto
{
    public int StudentId { get; set; }
    public string StudentCode { get; set; } = string.Empty;
    [VietnameseText]
    public string FullName { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime EnrollmentDate { get; set; }
    public List<StudentEnrollmentHistoryItemDto> EnrollmentHistory { get; set; } = new();
    public StudentAttendanceHistorySummaryDto AttendanceSummary { get; set; } = new();
    public List<StudentRequestHistoryItemDto> Requests { get; set; } = new();
    public StudentLunchHistorySummaryDto LunchSummary { get; set; } = new();
    public List<StudentAuditHistoryItemDto> AuditLogs { get; set; } = new();
}

public class StudentEnrollmentHistoryItemDto
{
    public int AssignmentId { get; set; }
    public string AcademicYear { get; set; } = string.Empty;
    public int ClassId { get; set; }
    /// <summary>Preview only: active class name of an existing (duplicate) student in DB; never read from Excel or used to assign classes.</summary>
    public string ClassName { get; set; } = string.Empty;
    public int Grade { get; set; }
    public string? HomeroomTeacherName { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime? EndDate { get; set; }
    public bool IsActive { get; set; }
    public bool IsDraft { get; set; }
}

public class StudentAttendanceHistorySummaryDto
{
    public int TotalDays { get; set; }
    public int PresentCount { get; set; }
    public int AbsentExcusedCount { get; set; }
    public int AbsentUnexcusedCount { get; set; }
    public int LateCount { get; set; }
    public List<StudentAttendanceHistoryItemDto> RecentRecords { get; set; } = new();
}

public class StudentAttendanceHistoryItemDto
{
    public DateTime Date { get; set; }
    public string Session { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? ClassName { get; set; }
    public string? Remarks { get; set; }
}

public class StudentRequestHistoryItemDto
{
    public int RequestId { get; set; }
    public string RequestNumber { get; set; } = string.Empty;
    public string RequestType { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public DateTime SubmissionDate { get; set; }
    public DateTime? ProcessedDate { get; set; }
    public string? Summary { get; set; }
}

public class StudentLunchHistorySummaryDto
{
    public int ActiveRegistrationsCount { get; set; }
    public int CancelledCount { get; set; }
    public List<StudentLunchHistoryItemDto> RecentRegistrations { get; set; } = new();
}

public class StudentLunchHistoryItemDto
{
    public DateTime Date { get; set; }
    public bool IsActive { get; set; }
    public string? CancellationSource { get; set; }
}

public class StudentAuditHistoryItemDto
{
    public DateTime Timestamp { get; set; }
    public string Action { get; set; } = string.Empty;
    public string? ActorName { get; set; }
    public string? OldValues { get; set; }
    public string? NewValues { get; set; }
}
