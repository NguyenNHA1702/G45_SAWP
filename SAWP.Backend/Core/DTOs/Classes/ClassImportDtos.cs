using System.Text.Json.Serialization;
using Core.Common;
namespace Core.DTOs;

// Import workflow: planned redesign, see docs/import-workflow-redesign.md. Do not change the import flow, its
// validation messages or its result model unless the team agreed on the task; keep the rules listed there.
// OVR-56 (UC-21 A2): the import has one mode. The file replaces the Draft school year's classes and class assignments;
// there is no merge.

/// <summary>A row of sheet "Lop": one class and its optional homeroom teacher (UC-21 step 1).</summary>
public class ClassImportClassRowDto
{
    public int RowNumber { get; set; }
    public string ClassName { get; set; } = string.Empty;

    /// <summary>Kept as text so that an invalid value can be shown back to the user.</summary>
    public string Grade { get; set; } = string.Empty;

    /// <summary>Staff code of the homeroom teacher (optional).</summary>
    public string? HomeroomTeacherCode { get; set; }

    public bool IsValid { get; set; } = true;
    // Not sent to the web client: the same texts are in Messages, with their column and value
    [JsonIgnore]
    public List<string> Errors { get; set; } = new();

    /// <summary>The same errors with the column and value each one is about (OVR-53), so the result file marks the cell.</summary>
    public List<ImportMessageDto> Messages { get; set; } = new();
}

/// <summary>A row of sheet "HocSinh": one student and the class the school placed them in (UC-21 step 1).</summary>
public class ClassImportStudentRowDto
{
    public int RowNumber { get; set; }
    public string StudentCode { get; set; } = string.Empty;

    /// <summary>Cross-check only; never written to the student record.</summary>
    [VietnameseText]
    public string? FullName { get; set; }

    public string ClassName { get; set; } = string.Empty;

    /// <summary>The student's age differs from the standard age of the class's grade (OVR-23, BR-79): a warning.</summary>
    public bool HasAgeWarning { get; set; }
    public bool IsValid { get; set; } = true;
    // Not sent to the web client: the same texts are in Messages, with their column and value
    [JsonIgnore]
    public List<string> Errors { get; set; } = new();

    /// <summary>The same errors with the column and value each one is about (OVR-53), so the result file marks the cell.</summary>
    public List<ImportMessageDto> Messages { get; set; } = new();
}

/// <summary>The parsed file contents, sent back to confirm.</summary>
public class ClassImportRowsDto
{
    /// <summary>
    /// UC-21 step 4 (OVR-23, OVR-53): Office Staff acknowledged every warning of the preview: the students' ages (BR-79), the
    /// classes larger than their capacity and the classes without students.
    /// </summary>
    public bool WarningsAcknowledged { get; set; }
    public List<ClassImportClassRowDto> Classes { get; set; } = new();
    public List<ClassImportStudentRowDto> Students { get; set; } = new();
}

public class ClassImportClassSummaryDto
{
    public string ClassName { get; set; } = string.Empty;
    public int Grade { get; set; }
    public bool IsNew { get; set; }
    public int StudentCount { get; set; }
    public int Capacity { get; set; }
    public string? HomeroomTeacherCode { get; set; }
    public string? HomeroomTeacherName { get; set; }

    /// <summary>The import changes this class, so it is (or returns to) Not reviewed (UC-21 A2, BR-72).</summary>
    public bool IsChanged { get; set; }

    /// <summary>The class is not in the file and is removed with its assignments (UC-21 A2).</summary>
    public bool IsRemoved { get; set; }

    public List<string> StudentCodes { get; set; } = new();
}

/// <summary>One student of the file whose age differs from the standard age of the class's grade (OVR-23, BR-79).</summary>
public class ClassImportAgeWarningDto
{
    public string StudentCode { get; set; } = string.Empty;
    [VietnameseText]
    public string FullName { get; set; } = string.Empty;
    public string ClassName { get; set; } = string.Empty;

    /// <summary>MSG99 (older than the grade) or MSG324 (younger than the grade).</summary>
    public string MessageCode { get; set; } = string.Empty;

    /// <summary>The warning text with its values filled in; students with the same text are shown together.</summary>
    public string Text { get; set; } = string.Empty;
}

public class ClassImportStudentChangeDto
{
    public string StudentCode { get; set; } = string.Empty;
    [VietnameseText]
    public string FullName { get; set; } = string.Empty;
    public string? FromClass { get; set; }
    public string? ToClass { get; set; }
}

public class ClassImportTeacherChangeDto
{
    public string ClassName { get; set; } = string.Empty;
    public string? FromTeacher { get; set; }
    public string? ToTeacher { get; set; }
}

/// <summary>Differences between the file and the current Draft (UC-21 A2).</summary>
public class ClassImportDiffDto
{
    public List<string> ClassesAdded { get; set; } = new();
    public List<string> ClassesRemoved { get; set; } = new();
    public List<ClassImportStudentChangeDto> StudentsAdded { get; set; } = new();
    public List<ClassImportStudentChangeDto> StudentsRemoved { get; set; } = new();
    public List<ClassImportStudentChangeDto> StudentsMoved { get; set; } = new();
    public List<ClassImportTeacherChangeDto> TeacherChanges { get; set; } = new();
}

/// <summary>Preview of UC-21 step 3: classes, students per class, valid and invalid rows, warnings, differences.</summary>
public class ClassImportPreviewDto
{
    public int SchoolYearId { get; set; }
    public string SchoolYearName { get; set; } = string.Empty;

    /// <summary>The Draft already has classes, so the import is a re-import (UC-21 A2).</summary>
    public bool IsReimport { get; set; }

    public List<ClassImportClassRowDto> Classes { get; set; } = new();
    public List<ClassImportStudentRowDto> Students { get; set; } = new();
    public List<ClassImportClassSummaryDto> ClassSummaries { get; set; } = new();
    public ClassImportDiffDto Diff { get; set; } = new();

    /// <summary>Every warning of the preview as one sentence each: the class warnings, then the age warnings.</summary>
    public List<string> Warnings { get; set; } = new();

    /// <summary>The class warnings only: a class larger than its capacity, a class without students (OVR-53).</summary>
    public List<string> ClassWarnings { get; set; } = new();

    /// <summary>
    /// The age warnings (OVR-23, BR-79), one per student, so the screen can group the students under each warning text
    /// instead of repeating the text for every student of a whole school year.
    /// </summary>
    public List<ClassImportAgeWarningDto> AgeWarnings { get; set; } = new();

    public int ValidClassRows { get; set; }
    public int InvalidClassRows { get; set; }
    public int ValidStudentRows { get; set; }
    public int InvalidStudentRows { get; set; }
}

/// <summary>Import totals and error list (UC-21 step 6).</summary>
public class ClassImportResultDto
{
    public int ClassesCreated { get; set; }
    public int ClassesRemoved { get; set; }
    public int StudentsAdded { get; set; }
    public int StudentsMoved { get; set; }
    public int StudentsRemoved { get; set; }
    public int TeacherChanges { get; set; }

    /// <summary>Classes that are Not reviewed because of this import.</summary>
    public int ClassesToReview { get; set; }

    public int SkippedRows { get; set; }
    public List<string> Errors { get; set; } = new();
    public List<string> Warnings { get; set; } = new();

    /// <summary>Every row of both sheets as checked at the confirm step: valid rows were imported (for the result file).</summary>
    public List<ClassImportClassRowDto> Classes { get; set; } = new();
    public List<ClassImportStudentRowDto> Students { get; set; } = new();
}

/// <summary>
/// The rows to write into a class import result file (check result, refused rows or import result): the cell values in
/// the template's column order and the row's messages, per sheet.
/// </summary>
public class ClassImportWorkbookDto
{
    public List<ImportInvalidRowDto> Classes { get; set; } = new();
    public List<ImportInvalidRowDto> Students { get; set; } = new();
}
