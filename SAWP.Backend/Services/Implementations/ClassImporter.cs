using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using ClosedXML.Excel;
using Core.Common;
using Core.Constants;
using Core.DTOs;
using Core.Entities;
using Core.Enums;
using Core.Interfaces;
using Microsoft.EntityFrameworkCore;
using Services.Interfaces;

namespace Services.Implementations;

// Import workflow: planned redesign, see docs/import-workflow-redesign.md. Do not change the import flow, its
// validation messages or its result model unless the team agreed on the task; keep the rules listed there.
/// <summary>
/// UC-21 Import Class Assignments: creates the classes of a Draft school year, their homeroom teachers and the
/// students' class assignments from a school-provided Excel file (sheets "Lop" and "HocSinh"), with a preview.
/// The file replaces the Draft's classes and class assignments (A2, OVR-56). Values are checked as typed and the
/// file is imported whole or not at all (BR-77). Placement itself is decided by the school (BR-70).
/// </summary>
public class ClassImporter : IClassImporter
{
    // Sheet names of the template: Vietnamese words in ASCII letters, like the other import templates (OVR-73)
    public const string ClassesSheet = "Lop";
    public const string StudentsSheet = "HocSinh";
    public const string InstructionsSheet = "HuongDan";

    public const string ClassNameHeader = "Class name";
    public const string GradeHeader = "Grade";
    public const string TeacherCodeHeader = "Homeroom teacher code";
    public const string StudentCodeHeader = "Student code";
    public const string FullNameHeader = "Full name";

    /// <summary>Capacity of a class created by the import; Office Staff change it during review (UC-16).</summary>
    public const int DefaultCapacity = 35;

    private const int MaxRowsPerSheet = 5000;

    private readonly IUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;

    public ClassImporter(IUnitOfWork unitOfWork, IAuditService auditService)
    {
        _unitOfWork = unitOfWork;
        _auditService = auditService;
    }

    #region Parse (UC-21 step 2, E1)

    public ApiResponse<ClassImportRowsDto> ParseWorkbook(Stream fileStream)
    {
        // A file made to exhaust the server's memory is refused before and right after loading (ImportFileGuard)
        var file = ImportFileGuard.Rereadable(fileStream);
        var packageRefusal = ImportFileGuard.CheckPackage(file);
        if (packageRefusal != null)
        {
            return ApiResponse<ClassImportRowsDto>.Fail(SystemMessages.MSG41, new List<string> { packageRefusal });
        }
        XLWorkbook workbook;
        try
        {
            workbook = new XLWorkbook(file);
        }
        catch (Exception)
        {
            return ApiResponse<ClassImportRowsDto>.Fail(SystemMessages.MSG41, new List<string> { "Không đọc được Excel file (.xlsx)." });
        }

        using (workbook)
        {
            var cellRefusal = ImportFileGuard.FindOverlongCells(workbook);
            if (cellRefusal != null)
            {
                return ApiResponse<ClassImportRowsDto>.Fail(SystemMessages.MSG41, new List<string> { cellRefusal });
            }
            var errors = new List<string>();
            var classesSheet = FindSheet(workbook, ClassesSheet);
            var studentsSheet = FindSheet(workbook, StudentsSheet);
            if (classesSheet == null) errors.Add($"Excel file thiếu trang tính '{ClassesSheet}'.");
            if (studentsSheet == null) errors.Add($"Excel file thiếu trang tính '{StudentsSheet}'.");
            if (errors.Count > 0)
            {
                return ApiResponse<ClassImportRowsDto>.Fail(SystemMessages.MSG41, errors);
            }

            var classColumns = ReadHeader(classesSheet!, new[] { ClassNameHeader, GradeHeader }, new[] { TeacherCodeHeader }, errors);
            var studentColumns = ReadHeader(studentsSheet!, new[] { StudentCodeHeader, ClassNameHeader }, new[] { FullNameHeader }, errors);
            if (errors.Count > 0)
            {
                return ApiResponse<ClassImportRowsDto>.Fail(SystemMessages.MSG41, errors);
            }

            var result = new ClassImportRowsDto();
            foreach (var (rowNumber, cells) in ReadRows(classesSheet!, classColumns))
            {
                result.Classes.Add(new ClassImportClassRowDto
                {
                    RowNumber = rowNumber,
                    ClassName = cells[ClassNameHeader],
                    Grade = cells[GradeHeader],
                    HomeroomTeacherCode = NullIfEmpty(cells.GetValueOrDefault(TeacherCodeHeader))
                });
            }

            foreach (var (rowNumber, cells) in ReadRows(studentsSheet!, studentColumns))
            {
                result.Students.Add(new ClassImportStudentRowDto
                {
                    RowNumber = rowNumber,
                    StudentCode = cells[StudentCodeHeader],
                    FullName = UnicodeText.Nfc(NullIfEmpty(cells.GetValueOrDefault(FullNameHeader))), // OVR-16: NFC
                    ClassName = cells[ClassNameHeader]
                });
            }

            if (result.Classes.Count > MaxRowsPerSheet || result.Students.Count > MaxRowsPerSheet)
            {
                return ApiResponse<ClassImportRowsDto>.Fail(SystemMessages.MSG41, new List<string> { $"Mỗi trang tính được phép có tối đa {MaxRowsPerSheet} dòng dữ liệu." });
            }

            return ApiResponse<ClassImportRowsDto>.Ok(result);
        }
    }

    private static IXLWorksheet? FindSheet(XLWorkbook workbook, string name)
        => workbook.Worksheets.FirstOrDefault(ws => NormalizeKey(ws.Name) == NormalizeKey(name));

    private static Dictionary<string, int> ReadHeader(IXLWorksheet sheet, string[] required, string[] optional, List<string> errors)
    {
        var map = new Dictionary<string, int>();
        var lastColumn = sheet.LastColumnUsed()?.ColumnNumber() ?? 0;
        var wanted = required.Concat(optional).ToDictionary(NormalizeKey, h => h);
        for (var col = 1; col <= lastColumn; col++)
        {
            var key = NormalizeKey(sheet.Cell(1, col).GetFormattedString());
            if (wanted.TryGetValue(key, out var header) && !map.ContainsKey(header))
            {
                map[header] = col;
            }
        }

        var missing = required.Where(h => !map.ContainsKey(h)).ToList();
        if (missing.Count > 0)
        {
            errors.Add($"Trang {sheet.Name} thiếu cột bắt buộc: {string.Join(", ", missing)}.");
        }

        return map;
    }

    private static IEnumerable<(int RowNumber, Dictionary<string, string> Cells)> ReadRows(IXLWorksheet sheet, Dictionary<string, int> columns)
    {
        var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 1;
        for (var r = 2; r <= lastRow; r++)
        {
            var cells = columns.ToDictionary(c => c.Key, c => sheet.Cell(r, c.Value).GetFormattedString().Trim());
            if (cells.Values.All(string.IsNullOrWhiteSpace))
            {
                continue;
            }

            yield return (r, cells);
        }
    }

    #endregion

    #region Preview (UC-21 step 3, A2)

    public async Task<ApiResponse<ClassImportPreviewDto>> PreviewAsync(int schoolYearId, ClassImportRowsDto rows, CancellationToken cancellationToken = default)
    {
        var (plan, failure) = await BuildPlanAsync(schoolYearId, rows, isPreview: true, cancellationToken);
        if (failure != null)
        {
            return ApiResponse<ClassImportPreviewDto>.Fail(failure.Value.Message, failure.Value.Errors);
        }

        var preview = ToPreview(plan!);
        // Long values are quoted shortened in the messages, so the answer stays small (ImportEcho)
        ImportEcho.ShortenMessages(preview);
        return ApiResponse<ClassImportPreviewDto>.Ok(preview);
    }

    #endregion

    #region Import (UC-21 steps 4-6)

    public async Task<ApiResponse<ClassImportResultDto>> ImportAsync(int schoolYearId, ClassImportRowsDto rows, int? actorUserId = null, CancellationToken cancellationToken = default)
    {
        var (plan, failure) = await BuildPlanAsync(schoolYearId, rows, isPreview: false, cancellationToken);
        if (failure != null)
        {
            return ApiResponse<ClassImportResultDto>.Fail(failure.Value.Message, failure.Value.Errors);
        }

        var p = plan!;

        // UC-21 step 4 (OVR-53): a class larger than its capacity or without students is a warning that Office Staff
        // acknowledge before confirming, like the age warnings
        if (p.ClassWarningCount > 0 && !p.Rows.WarningsAcknowledged)
        {
            return ApiResponse<ClassImportResultDto>.Fail(SystemMessages.MSG01, new List<string> { WarningsNotAcknowledgedText });
        }

        var refusedCount = p.Rows.Classes.Count(r => !r.IsValid) + p.Rows.Students.Count(r => !r.IsValid);
        if (refusedCount > 0 || (p.ValidClassRows.Count == 0 && p.ValidStudentRows.Count == 0))
        {
            // OVR-13 all or nothing (and E3 no valid rows): nothing is imported; the user fixes the file and imports it again
            var summary = refusedCount > 0 ? ImportTexts.NothingImported(refusedCount) : SystemMessages.MSG49.Content;
            return new ApiResponse<ClassImportResultDto>
            {
                Success = false,
                Code = SystemMessages.MSG49.Code,
                Message = summary,
                Errors = new List<string> { summary }.Concat(RowErrors(p)).ToList(),
                Data = new ClassImportResultDto { SkippedRows = refusedCount, Errors = RowErrors(p), Classes = p.Rows.Classes, Students = p.Rows.Students }
            };
        }

        var year = p.Year;
        var classRepo = _unitOfWork.Repository<Class>();
        var assignmentRepo = _unitOfWork.Repository<ClassAssignment>();
        var result = new ClassImportResultDto
        {
            SkippedRows = p.Rows.Classes.Count(r => !r.IsValid) + p.Rows.Students.Count(r => !r.IsValid),
            Errors = RowErrors(p),
            Warnings = p.Warnings.ToList(),
            Classes = p.Rows.Classes,
            Students = p.Rows.Students
        };

        await _unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            // Classes: create new ones, update homeroom teachers (UC-17 A2) and reset changed ones to Not reviewed
            var classByName = new Dictionary<string, Class>(p.ExistingClasses, StringComparer.OrdinalIgnoreCase);
            foreach (var target in p.FinalClasses.Values.Where(c => c.Existing == null))
            {
                var cls = new Class
                {
                    SchoolYearId = year.Id,
                    ClassName = target.Name,
                    Grade = target.Grade,
                    Capacity = DefaultCapacity,
                    Status = "Active",
                    HomeroomTeacherId = target.Teacher?.Id,
                    IsReviewed = false
                };
                await classRepo.AddAsync(cls, cancellationToken);
                classByName[target.Name] = cls;
                result.ClassesCreated++;
            }

            foreach (var target in p.FinalClasses.Values.Where(c => c.Existing != null))
            {
                var cls = target.Existing!;
                if (cls.HomeroomTeacherId != target.Teacher?.Id)
                {
                    cls.HomeroomTeacherId = target.Teacher?.Id;
                }

                if (target.IsChanged)
                {
                    ClassService.ResetReview(cls);
                }

                await classRepo.UpdateAsync(cls, cancellationToken);
            }

            var finalTeacherIds = p.FinalClasses.Values
                .Where(c => c.Teacher != null)
                .Select(c => c.Teacher!.Id)
                .ToHashSet();

            foreach (var teacher in p.FinalClasses.Values.Select(c => c.Teacher).Where(t => t != null && !t.IsHomeroomTeacher))
            {
                teacher!.IsHomeroomTeacher = true;
                await _unitOfWork.Repository<StaffProfile>().UpdateAsync(teacher, cancellationToken);
            }

            foreach (var oldTeacher in p.ExistingClasses.Values
                .Select(c => c.HomeroomTeacher)
                .Where(t => t != null && t.IsHomeroomTeacher && !finalTeacherIds.Contains(t.Id))
                .DistinctBy(t => t!.Id))
            {
                oldTeacher!.IsHomeroomTeacher = false;
                await _unitOfWork.Repository<StaffProfile>().UpdateAsync(oldTeacher, cancellationToken);
            }

            result.TeacherChanges = p.Diff.TeacherChanges.Count;

            // New classes need their ids before assignments refer to them
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            // Students: a moved or removed Draft assignment is deleted; nothing refers to it yet (BR-72)
            foreach (var current in p.AssignmentsToDelete)
            {
                await assignmentRepo.DeleteAsync(current, cancellationToken);
            }

            foreach (var (student, className) in p.AssignmentsToAdd)
            {
                await assignmentRepo.AddAsync(new ClassAssignment
                {
                    ClassId = classByName[className].Id,
                    StudentId = student.Id,
                    AcademicYear = year.YearName,
                    // Step 5: the school-year start date is the effective date
                    StartDate = year.StartDate.Date,
                    IsActive = false,
                    IsDraft = true
                }, cancellationToken);
            }

            result.StudentsAdded = p.Diff.StudentsAdded.Count;
            result.StudentsMoved = p.Diff.StudentsMoved.Count;
            result.StudentsRemoved = p.Diff.StudentsRemoved.Count;

            // A2: classes not in the file are removed with what belongs to them
            foreach (var removed in p.ClassesToRemove)
            {
                var leftovers = (await assignmentRepo.FindAsync(ca => ca.ClassId == removed.Id, cancellationToken))
                    .Where(ca => !p.AssignmentsToDelete.Contains(ca))
                    .ToList();
                foreach (var leftover in leftovers)
                {
                    await assignmentRepo.DeleteAsync(leftover, cancellationToken);
                }

                await classRepo.DeleteAsync(removed, cancellationToken);
                result.ClassesRemoved++;
            }

            result.ClassesToReview = p.FinalClasses.Values.Count(c => c.IsChanged);
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            await _auditService.LogActionAsync(
                actorUserId,
                AuditActions.ClassImportAssignments,
                nameof(SchoolYear),
                year.Id.ToString(),
                null,
                new
                {
                    year.YearName,
                    result.ClassesCreated,
                    result.ClassesRemoved,
                    result.StudentsAdded,
                    result.StudentsMoved,
                    result.StudentsRemoved,
                    result.TeacherChanges,
                    result.SkippedRows,
                    AcknowledgedAgeWarnings = p.AgeWarnings
                },
                null, // TODO: pass the client IP address; it is not recorded yet.
                cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);
            await _unitOfWork.CommitTransactionAsync(cancellationToken);
        }
        catch
        {
            await _unitOfWork.RollbackTransactionAsync(cancellationToken);
            throw;
        }

        // Step 6: totals with MSG48; skipped rows are listed with MSG49
        return ApiResponse<ClassImportResultDto>.Ok(result, result.SkippedRows == 0 ? SystemMessages.MSG48 : SystemMessages.MSG49);
    }

    #endregion

    #region Template

    /// <summary>
    /// A result file in the layout of the template (sheets "Lop" and "HocSinh", same headers) with a "Kết quả" column:
    /// the check result before confirming, the refused rows, or the import result. The importer ignores "Kết quả", so
    /// the file can be fixed and imported again.
    /// </summary>
    public byte[] BuildResultWorkbook(ClassImportWorkbookDto rows)
    {
        static (string, string)[] Columns(params string[] headers) => headers.Select(h => (h, h)).ToArray();
        return ImportResultWorkbook.BuildSheets(new (string, IReadOnlyList<(string Label, string Header)>, IEnumerable<ImportInvalidRowDto>)[]
        {
            (ClassesSheet, Columns(ClassNameHeader, GradeHeader, TeacherCodeHeader), rows.Classes),
            (StudentsSheet, Columns(StudentCodeHeader, FullNameHeader, ClassNameHeader), rows.Students)
        });
    }

    public byte[] GenerateTemplate()
    {
        using var workbook = new XLWorkbook();

        var classes = workbook.Worksheets.Add(ClassesSheet);
        WriteSheet(classes, new[] { ClassNameHeader, GradeHeader, TeacherCodeHeader }, new[]
        {
            new[] { "1A", "1", "GV001" },
            new[] { "2A", "2", "GV002" },
            new[] { "2B", "2", "" }
        });

        var students = workbook.Worksheets.Add(StudentsSheet);
        WriteSheet(students, new[] { StudentCodeHeader, FullNameHeader, ClassNameHeader }, new[]
        {
            new[] { "HS001", "Trần Gia Bảo", "1A" },
            new[] { "HS002", "Nguyễn Minh Anh", "1A" },
            new[] { "HS010", "Lê Hoàng Nam", "2A" },
            new[] { "HS011", "", "2B" }
        });

        var help = workbook.Worksheets.Add(InstructionsSheet);
        var lines = new[]
        {
            "HƯỚNG DẪN NHẬP DỮ LIỆU XẾP LỚP",
            $"Excel file gồm 2 trang tính: {ClassesSheet} (danh sách lớp và giáo viên chủ nhiệm) và {StudentsSheet} (học sinh và lớp được xếp). Giữ nguyên tên trang tính.",
            "Dòng 1 của mỗi trang là tên cột, giữ nguyên tên cột tiếng Anh; thứ tự cột không bắt buộc.",
            "Giá trị được kiểm tra đúng như đã nhập (chỉ bỏ khoảng trắng ở đầu và cuối ô); SAWP không tự sửa chữ hoa, chữ thường.",
            $"Trang {ClassesSheet} – Class name (bắt buộc): tên lớp gồm số khối và một chữ cái in hoa, ví dụ 1A, 2B; mỗi lớp một dòng.",
            $"Trang {ClassesSheet} – Grade (bắt buộc): khối lớp, một chữ số từ 1 đến 5, khớp với tên lớp.",
            $"Trang {ClassesSheet} – Homeroom teacher code (không bắt buộc): mã nhân viên của giáo viên chủ nhiệm, đúng như trong hồ sơ, ví dụ GV001. Mỗi giáo viên chủ nhiệm một lớp.",
            $"Trang {StudentsSheet} – Student code (bắt buộc): mã học sinh đúng như trong SAWP, học sinh đang học; mỗi học sinh chỉ một dòng.",
            $"Trang {StudentsSheet} – Full name (không bắt buộc): họ và tên để đối chiếu, phải khớp với hồ sơ; không cập nhật hồ sơ học sinh.",
            $"Trang {StudentsSheet} – Class name (bắt buộc): lớp có ở trang {ClassesSheet}.",
            $"Excel file thay thế toàn bộ lớp và xếp lớp của năm học Bản nháp: lớp không có ở trang {ClassesSheet} bị xóa, học sinh không có ở trang {StudentsSheet} không còn được xếp lớp trong năm học này.",
            $"Lớp mới được tạo với sĩ số tối đa {DefaultCapacity}; có thể chỉnh khi rà soát lớp. Lớp vượt sĩ số, lớp chưa có học sinh và độ tuổi khác chuẩn là cảnh báo, cần đánh dấu đã kiểm tra trước khi nhập.",
            "Nếu có dòng lỗi, không dòng nào được nhập: sửa các dòng lỗi rồi nhập lại toàn bộ Excel file."
        };
        for (var i = 0; i < lines.Length; i++)
        {
            help.Cell(i + 1, 1).Value = lines[i];
        }
        help.Cell(1, 1).Style.Font.Bold = true;
        help.Column(1).Width = 120;

        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        return ms.ToArray();
    }

    private static void WriteSheet(IXLWorksheet sheet, string[] headers, string[][] rows)
    {
        for (var c = 0; c < headers.Length; c++)
        {
            var cell = sheet.Cell(1, c + 1);
            cell.Value = headers[c];
            cell.Style.Font.Bold = true;
        }

        for (var r = 0; r < rows.Length; r++)
        {
            for (var c = 0; c < rows[r].Length; c++)
            {
                // Text cells, so codes like "001" keep their leading zeros
                sheet.Cell(r + 2, c + 1).SetValue(rows[r][c]);
            }
        }

        sheet.Columns(1, headers.Length).Width = 24;
        sheet.Column(1).Style.NumberFormat.Format = "@";
        sheet.SheetView.FreezeRows(1);
    }

    #endregion

    #region Validation and plan

    private sealed class TargetClass
    {
        public string Name { get; init; } = string.Empty;
        public int Grade { get; init; }
        public Class? Existing { get; init; }
        public StaffProfile? Teacher { get; set; }
        public bool IsChanged { get; set; }
        public bool FromFile { get; init; }
        public List<string> StudentCodes { get; } = new();
    }

    private sealed class Plan
    {
        public SchoolYear Year { get; init; } = null!;
        public ClassImportRowsDto Rows { get; init; } = new();
        public bool IsReimport { get; init; }
        public Dictionary<string, Class> ExistingClasses { get; init; } = new(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, StaffProfile> TeachersByCode { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        public List<ClassImportClassRowDto> ValidClassRows { get; init; } = new();
        public List<ClassImportStudentRowDto> ValidStudentRows { get; init; } = new();
        public Dictionary<string, TargetClass> FinalClasses { get; } = new(StringComparer.OrdinalIgnoreCase);
        public List<Class> ClassesToRemove { get; } = new();
        public List<ClassAssignment> AssignmentsToDelete { get; } = new();
        public List<(Student Student, string ClassName)> AssignmentsToAdd { get; } = new();
        public ClassImportDiffDto Diff { get; } = new();
        public List<string> Warnings { get; } = new();

        /// <summary>The age warnings of the file (OVR-23, BR-79); the audit entry records the acknowledged ones.</summary>
        public List<StudentAgeWarning> AgeWarnings { get; } = new();

        /// <summary>The same age warnings with the student's name and class, for the preview screen.</summary>
        public List<ClassImportAgeWarningDto> AgeWarningRows { get; } = new();

        /// <summary>The class warnings: larger than their capacity, or without students (OVR-53).</summary>
        public List<string> ClassWarnings { get; } = new();

        /// <summary>How many of the warnings are about classes: larger than their capacity, or without students (OVR-53).</summary>
        public int ClassWarningCount { get; set; }
    }

    /// <summary>The answer to a confirm whose class warnings were not acknowledged (the screen does not allow it).</summary>
    private const string WarningsNotAcknowledgedText = "Vui lòng đánh dấu đã kiểm tra các cảnh báo trước khi nhập.";

    private async Task<(Plan? Plan, (SystemMessage Message, List<string> Errors)? Failure)> BuildPlanAsync(
        int schoolYearId, ClassImportRowsDto rows, bool isPreview, CancellationToken ct)
    {
        var year = await _unitOfWork.Repository<SchoolYear>().GetByIdAsync(schoolYearId, ct);
        if (year == null)
        {
            return (null, (SystemMessages.MSG01, new List<string> { "Không tìm thấy năm học." }));
        }

        // E2: only a Draft school year
        if (year.Status != SchoolYearStatuses.Draft)
        {
            return (null, (SystemMessages.MSG62, new List<string>()));
        }

        // BR-77 (OVR-53): every value is checked as typed. Only the spaces at the start and the end of a cell are
        // removed; the letter case is never changed to pass a check.
        foreach (var row in rows.Classes)
        {
            row.ClassName = (row.ClassName ?? string.Empty).Trim();
            row.Grade = (row.Grade ?? string.Empty).Trim();
            row.HomeroomTeacherCode = NullIfEmpty(row.HomeroomTeacherCode?.Trim());
            row.Errors = new List<string>();
            row.Messages = new List<ImportMessageDto>();
        }

        foreach (var row in rows.Students)
        {
            row.StudentCode = (row.StudentCode ?? string.Empty).Trim();
            row.FullName = NullIfEmpty(row.FullName?.Trim());
            row.ClassName = (row.ClassName ?? string.Empty).Trim();
            row.Errors = new List<string>();
            row.Messages = new List<ImportMessageDto>();
        }

        // Current Draft: classes of the year and their Draft assignments
        var existingClasses = await _unitOfWork.Repository<Class>().Query()
            .Include(c => c.HomeroomTeacher).ThenInclude(t => t!.User)
            .Where(c => c.SchoolYearId == year.Id)
            .ToListAsync(ct);
        var existingById = existingClasses.ToDictionary(c => c.Id);
        var existingClassIds = existingById.Keys.ToList();
        var currentAssignments = await _unitOfWork.Repository<ClassAssignment>().Query()
            .Include(ca => ca.Student)
            .Where(ca => ca.IsDraft && existingClassIds.Contains(ca.ClassId))
            .ToListAsync(ct);

        var plan = new Plan
        {
            Year = year,
            Rows = rows,
            IsReimport = existingClasses.Count > 0,
            ExistingClasses = existingClasses
                .GroupBy(c => c.ClassName, StringComparer.OrdinalIgnoreCase)
                .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase)
        };

        // Students and teachers named in the file. They are looked up whatever the letter case (UPPER in SQL), so that a
        // code typed in another case than the record gets its own message instead of "not found" (BR-77: the code is
        // still refused, see ValidateStudentRows and ValidateClassRows).
        var studentCodes = rows.Students.Select(r => r.StudentCode.ToUpperInvariant()).Where(c => c.Length > 0).Distinct().ToList();
        var students = (await _unitOfWork.Repository<Student>().Query()
                .Where(s => studentCodes.Contains(s.StudentCode.ToUpper()))
                .ToListAsync(ct))
            .GroupBy(s => s.StudentCode, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);
        var teacherCodes = rows.Classes.Select(r => r.HomeroomTeacherCode).OfType<string>().Select(c => c.ToUpperInvariant()).Distinct().ToList();
        var staff = (await _unitOfWork.Repository<StaffProfile>().Query()
                .Include(sp => sp.User).ThenInclude(u => u.UserRoles).ThenInclude(ur => ur.Role)
                .Where(sp => sp.StaffCode != null && teacherCodes.Contains(sp.StaffCode.ToUpper()))
                .ToListAsync(ct))
            .GroupBy(sp => sp.StaffCode!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.First(), StringComparer.OrdinalIgnoreCase);

        plan.TeachersByCode = staff;
        ValidateClassRows(plan, staff);
        ResolveTeachers(plan, staff);
        ValidateStudentRows(plan, students, isPreview);

        plan.ValidClassRows.AddRange(rows.Classes.Where(r => r.IsValid));
        plan.ValidStudentRows.AddRange(rows.Students.Where(r => r.IsValid));

        BuildFinalState(plan, students, currentAssignments, existingById);
        return (plan, null);
    }

    private static void ValidateClassRows(Plan plan, Dictionary<string, StaffProfile> staff)
    {
        // A class name or a teacher code on more than one row: none of these rows is imported
        var rowsByName = RowsByKey(plan.Rows.Classes, r => r.ClassName, r => r.RowNumber);
        var rowsByTeacher = RowsByKey(plan.Rows.Classes, r => r.HomeroomTeacherCode, r => r.RowNumber);
        foreach (var row in plan.Rows.Classes)
        {
            var gradeOk = IsGradeAsTyped(row.Grade);
            if (string.IsNullOrEmpty(row.ClassName))
            {
                AddError(row, ClassNameHeader, row.ClassName, "Thiếu tên lớp (Class name).");
            }
            else if (rowsByName[row.ClassName].Count > 1)
            {
                AddError(row, ClassNameHeader, row.ClassName,
                    $"Lớp {ImportText.Key(row.ClassName)} xuất hiện nhiều lần ở trang {ImportText.Key(ClassesSheet)} (dòng {string.Join(", ", rowsByName[row.ClassName])}).");
            }

            if (row.HomeroomTeacherCode != null && rowsByTeacher[row.HomeroomTeacherCode].Count > 1)
            {
                // BR-16: one class per homeroom teacher
                AddError(row, TeacherCodeHeader, row.HomeroomTeacherCode,
                    $"Mã giáo viên {ImportText.Key(row.HomeroomTeacherCode)} xuất hiện nhiều lần ở trang {ImportText.Key(ClassesSheet)} (dòng {string.Join(", ", rowsByTeacher[row.HomeroomTeacherCode])}).");
            }

            if (string.IsNullOrEmpty(row.Grade))
            {
                AddError(row, GradeHeader, row.Grade, "Thiếu khối lớp (Grade).");
            }
            else if (!gradeOk)
            {
                AddError(row, GradeHeader, row.Grade, $"Khối lớp '{ImportText.Key(row.Grade)}' không hợp lệ: phải là một chữ số từ 1 đến 5.");
            }

            if (gradeOk && !string.IsNullOrEmpty(row.ClassName))
            {
                var grade = int.Parse(row.Grade, CultureInfo.InvariantCulture);
                // BR-15: one class name carries one grade (the app's naming rule: grade digit + one letter)
                var nameError = StudentValidationHelper.ValidateClassNameForGrade(row.ClassName, grade);
                var caseError = ClassNameCaseError(row.ClassName);
                if (nameError != null)
                {
                    AddError(row, ClassNameHeader, row.ClassName, nameError);
                }
                else if (caseError != null)
                {
                    AddError(row, ClassNameHeader, row.ClassName, caseError);
                }
                else if (plan.ExistingClasses.TryGetValue(row.ClassName, out var existing) && existing.Grade != grade)
                {
                    AddError(row, GradeHeader, row.Grade, $"Lớp {ImportText.Key(row.ClassName)} đã có trong năm học với Khối {ImportText.Key(existing.Grade)}.");
                }
            }

            if (row.HomeroomTeacherCode != null && rowsByTeacher[row.HomeroomTeacherCode].Count == 1)
            {
                var code = row.HomeroomTeacherCode;
                if (!staff.TryGetValue(code, out var teacher))
                {
                    AddError(row, TeacherCodeHeader, code, $"Không tìm thấy giáo viên có mã nhân viên {ImportText.Key(code)}.");
                }
                else if (!string.Equals(teacher.StaffCode, code, StringComparison.Ordinal))
                {
                    // BR-77: the code is checked as typed; a code that differs only in letter case is not the same code
                    AddError(row, TeacherCodeHeader, code,
                        $"Mã nhân viên '{ImportText.Key(code)}' khác chữ hoa, chữ thường với mã trong hồ sơ: {ImportText.Key(teacher.StaffCode)}.");
                }
                else if (!IsTeacher(teacher))
                {
                    AddError(row, TeacherCodeHeader, code, $"Mã nhân viên {ImportText.Key(code)} không phải tài khoản Giáo viên.");
                }
                else if (teacher.User?.Status != AccountStatus.Active)
                {
                    AddError(row, TeacherCodeHeader, code, $"Tài khoản của giáo viên {ImportText.Key(code)} chưa được kích hoạt hoặc đã bị khóa.");
                }
            }

            row.IsValid = row.Errors.Count == 0;
        }
    }

    /// <summary>
    /// The grade as typed: exactly one digit from 1 to 5. "3" passes; " 3" is trimmed before; "03", "+3", "3.0" and "ba"
    /// do not.
    /// </summary>
    private static bool IsGradeAsTyped(string grade)
    {
        if (grade.Length != 1)
        {
            return false;
        }

        var digit = grade[0];
        return digit >= '1' && digit <= '5';
    }

    /// <summary>
    /// OVR-53: a class name whose section letter is lower case ("3a") is refused with the expected form ("3A"); it is
    /// not corrected silently. Null when the letter is upper case. Called only for a name that already has the form
    /// grade digit + one letter.
    /// </summary>
    private static string? ClassNameCaseError(string className)
    {
        var sectionLetter = className[className.Length - 1];
        var isLowerCaseLetter = sectionLetter >= 'a' && sectionLetter <= 'z';
        if (!isLowerCaseLetter)
        {
            return null;
        }

        var expected = className.Substring(0, className.Length - 1) + char.ToUpperInvariant(sectionLetter);
        return $"Tên lớp '{ImportText.Key(className)}' phải viết hoa chữ cái phân lớp: {ImportText.Key(expected)}.";
    }

    /// <summary>Records an error of a row of sheet "Lop" with the column and value it is about (OVR-53).</summary>
    private static void AddError(ClassImportClassRowDto row, string column, string? value, string text)
    {
        // The message takes the value marks out of the text (ImportText); the error list gets the plain text
        var message = ImportMessageDto.Error(column, value, text);
        row.Messages.Add(message);
        row.Errors.Add(message.Text);
    }

    /// <summary>Records an error of a row of sheet "HocSinh" with the column and value it is about (OVR-53).</summary>
    private static void AddError(ClassImportStudentRowDto row, string column, string? value, string text)
    {
        // The message takes the value marks out of the text (ImportText); the error list gets the plain text
        var message = ImportMessageDto.Error(column, value, text);
        row.Messages.Add(message);
        row.Errors.Add(message.Text);
    }

    /// <summary>BR-16: a teacher is homeroom teacher of one class of the year, in the state after the import.</summary>
    private static void ResolveTeachers(Plan plan, Dictionary<string, StaffProfile> staff)
    {
        var validNames = plan.Rows.Classes.Where(r => r.IsValid).Select(r => r.ClassName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var namedNames = plan.Rows.Classes.Select(r => r.ClassName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var claims = new Dictionary<int, string>();

        // The classes the import leaves alone keep their teacher: those named only on refused rows (a refused row
        // changes nothing; with any refused row nothing is imported anyway, BR-77)
        foreach (var cls in plan.ExistingClasses.Values.Where(c => c.HomeroomTeacherId.HasValue))
        {
            var namedOnlyOnRefusedRows = !validNames.Contains(cls.ClassName) && namedNames.Contains(cls.ClassName);
            if (namedOnlyOnRefusedRows)
            {
                claims.TryAdd(cls.HomeroomTeacherId!.Value, cls.ClassName);
            }
        }

        foreach (var row in plan.Rows.Classes.Where(r => r.IsValid && r.HomeroomTeacherCode != null))
        {
            var teacher = staff[row.HomeroomTeacherCode!];
            if (claims.TryGetValue(teacher.Id, out var other) && !other.Equals(row.ClassName, StringComparison.OrdinalIgnoreCase))
            {
                AddError(row, TeacherCodeHeader, row.HomeroomTeacherCode,
                    $"Giáo viên {ImportText.Key(row.HomeroomTeacherCode)} đã là giáo viên chủ nhiệm lớp {ImportText.Key(other)} trong năm học này.");
                row.IsValid = false;
                continue;
            }

            claims[teacher.Id] = row.ClassName;
        }
    }

    /// <summary>Row numbers per non-empty key (case-insensitive), to find values given on more than one row.</summary>
    private static Dictionary<string, List<int>> RowsByKey<T>(IEnumerable<T> rows, Func<T, string?> key, Func<T, int> rowNumber)
        => rows
            .Select(r => (Key: key(r), Row: rowNumber(r)))
            .Where(x => !string.IsNullOrEmpty(x.Key))
            .GroupBy(x => x.Key!, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Select(x => x.Row).ToList(), StringComparer.OrdinalIgnoreCase);

    private static void ValidateStudentRows(Plan plan, Dictionary<string, Student> students, bool isPreview)
    {
        var rowsByCode = RowsByKey(plan.Rows.Students, r => r.StudentCode, r => r.RowNumber);
        var classRows = plan.Rows.Classes
            .Where(r => r.ClassName.Length > 0)
            .GroupBy(r => r.ClassName, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(g => g.Key, g => g.Any(r => r.IsValid), StringComparer.OrdinalIgnoreCase);
        // The class names of sheet "Lop" exactly as typed
        var classRowWithSameCase = plan.Rows.Classes.Select(r => r.ClassName).ToHashSet(StringComparer.Ordinal);

        var classGrades = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in plan.ExistingClasses.Values)
        {
            classGrades[c.ClassName] = c.Grade;
        }
        foreach (var cr in plan.Rows.Classes.Where(r => r.IsValid))
        {
            if (int.TryParse(cr.Grade, NumberStyles.Integer, CultureInfo.InvariantCulture, out var g))
            {
                classGrades[cr.ClassName] = g;
            }
        }

        foreach (var row in plan.Rows.Students)
        {
            row.HasAgeWarning = false;
            Student? matchedStudent = null;
            if (row.StudentCode.Length == 0)
            {
                AddError(row, StudentCodeHeader, row.StudentCode, "Thiếu mã học sinh (Student code).");
            }
            else if (rowsByCode[row.StudentCode].Count > 1)
            {
                // BR-17: a student appears once in the file; every repeated row is refused
                AddError(row, StudentCodeHeader, row.StudentCode,
                    $"Mã học sinh {ImportText.Key(row.StudentCode)} xuất hiện nhiều lần ở trang {ImportText.Key(StudentsSheet)} (dòng {string.Join(", ", rowsByCode[row.StudentCode])}).");
            }
            else if (!students.TryGetValue(row.StudentCode, out var student))
            {
                // BR-10: students must already exist in SAWP (UC-08, UC-10)
                AddError(row, StudentCodeHeader, row.StudentCode, $"Không tìm thấy học sinh có mã {ImportText.Key(row.StudentCode)}.");
            }
            else if (!string.Equals(student.StudentCode, row.StudentCode, StringComparison.Ordinal))
            {
                // BR-77: the code is checked as typed; a code that differs only in letter case is not the same code
                AddError(row, StudentCodeHeader, row.StudentCode,
                    $"Mã học sinh '{ImportText.Key(row.StudentCode)}' khác chữ hoa, chữ thường với mã trong hồ sơ: {ImportText.Key(student.StudentCode)}.");
            }
            else if (!string.Equals(student.Status, "Active", StringComparison.OrdinalIgnoreCase))
            {
                AddError(row, StudentCodeHeader, row.StudentCode, $"Học sinh {ImportText.Key(row.StudentCode)} không ở trạng thái đang học.");
            }
            else if (row.FullName != null && NormalizeName(row.FullName) != NormalizeName(student.FullName))
            {
                AddError(row, FullNameHeader, row.FullName,
                    $"Họ và tên '{ImportText.Key(row.FullName)}' không khớp với hồ sơ học sinh {ImportText.Key(row.StudentCode)} ({student.FullName}).");
            }
            else
            {
                matchedStudent = student;
            }

            if (row.ClassName.Length == 0)
            {
                AddError(row, ClassNameHeader, row.ClassName, "Thiếu tên lớp (Class name).");
            }
            else if (!classRows.TryGetValue(row.ClassName, out var classRowValid))
            {
                // A2 (OVR-56): the file replaces the Draft, so a student's class must be on sheet "Lop"
                AddError(row, ClassNameHeader, row.ClassName, $"Lớp {ImportText.Key(row.ClassName)} không có ở trang {ImportText.Key(ClassesSheet)}.");
            }
            else if (!classRowValid)
            {
                AddError(row, ClassNameHeader, row.ClassName, $"Lớp {ImportText.Key(row.ClassName)} không hợp lệ ở trang {ImportText.Key(ClassesSheet)}.");
            }
            else if (!classRowWithSameCase.Contains(row.ClassName))
            {
                // BR-77: the class name is checked as typed, so "3a" on sheet "HocSinh" does not name class 3A
                AddError(row, ClassNameHeader, row.ClassName, $"Tên lớp '{ImportText.Key(row.ClassName)}' phải viết đúng như ở trang {ImportText.Key(ClassesSheet)}.");
            }

            // OVR-23 (BR-79): an age that differs from the standard age of the class's grade is a warning (MSG99
            // older, MSG324 younger), never a refusal. Office Staff acknowledge the file's age warnings once before
            // confirming; a confirm without the acknowledgement refuses the row, so nothing is imported (all or nothing).
            if (matchedStudent != null
                && matchedStudent.DateOfBirth != DateTime.MinValue
                && classGrades.TryGetValue(row.ClassName, out var targetGrade))
            {
                var startYear = StudentAgeRule.StartYearOf(plan.Year.StartDate, DateTime.UtcNow);
                var ageWarning = StudentAgeRule.WarningForGrade(matchedStudent.DateOfBirth, targetGrade, startYear);
                if (ageWarning != null)
                {
                    ageWarning.StudentCode = matchedStudent.StudentCode;
                    row.HasAgeWarning = true;
                    var warningText = $"Học sinh {matchedStudent.StudentCode} ({matchedStudent.FullName}), lớp {row.ClassName}: {ageWarning.Text}";
                    var refusedForMissingAcknowledgement = !isPreview && !plan.Rows.WarningsAcknowledged;
                    if (refusedForMissingAcknowledgement)
                    {
                        AddError(row, StudentCodeHeader, row.StudentCode, warningText);
                    }
                    else
                    {
                        plan.Warnings.Add(warningText);
                        plan.AgeWarnings.Add(ageWarning);
                        plan.AgeWarningRows.Add(new ClassImportAgeWarningDto
                        {
                            StudentCode = matchedStudent.StudentCode,
                            FullName = matchedStudent.FullName,
                            ClassName = row.ClassName,
                            MessageCode = ageWarning.MessageCode,
                            Text = ageWarning.Text
                        });
                    }
                }
            }

            row.IsValid = row.Errors.Count == 0;
        }
    }

    private static void BuildFinalState(Plan plan, Dictionary<string, Student> students, List<ClassAssignment> currentAssignments, Dictionary<int, Class> existingById)
    {
        // Classes after the import
        foreach (var row in plan.ValidClassRows)
        {
            plan.ExistingClasses.TryGetValue(row.ClassName, out var existing);
            plan.FinalClasses[row.ClassName] = new TargetClass
            {
                Name = row.ClassName,
                Grade = int.Parse(row.Grade, CultureInfo.InvariantCulture),
                Existing = existing,
                FromFile = true,
                IsChanged = existing == null
            };
        }

        // A2: a class the file does not name is removed; a class named only on refused rows is kept as it is (a refused
        // row changes nothing)
        var namedClasses = plan.Rows.Classes.Select(r => r.ClassName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var existing in plan.ExistingClasses.Values)
        {
            if (plan.FinalClasses.ContainsKey(existing.ClassName)) continue;
            if (!namedClasses.Contains(existing.ClassName))
            {
                plan.ClassesToRemove.Add(existing);
                plan.Diff.ClassesRemoved.Add(existing.ClassName);
                continue;
            }

            plan.FinalClasses[existing.ClassName] = new TargetClass { Name = existing.ClassName, Grade = existing.Grade, Existing = existing };
        }

        plan.Diff.ClassesAdded.AddRange(plan.FinalClasses.Values.Where(c => c.Existing == null).Select(c => c.Name));

        // Homeroom teachers
        var teacherRows = plan.ValidClassRows.ToDictionary(r => r.ClassName, r => r.HomeroomTeacherCode, StringComparer.OrdinalIgnoreCase);
        foreach (var target in plan.FinalClasses.Values)
        {
            var current = target.Existing?.HomeroomTeacher;
            StaffProfile? wanted;
            if (target.FromFile && teacherRows[target.Name] is { } code)
            {
                wanted = plan.TeachersByCode[code];
            }
            else
            {
                // A2: a file row without a teacher code leaves the class without one; a class not from the file keeps its own
                wanted = target.FromFile ? null : current;
            }

            target.Teacher = wanted;
            if (target.Existing != null && target.Existing.HomeroomTeacherId != wanted?.Id)
            {
                target.IsChanged = true;
                plan.Diff.TeacherChanges.Add(new ClassImportTeacherChangeDto
                {
                    ClassName = target.Name,
                    FromTeacher = TeacherLabel(current),
                    ToTeacher = TeacherLabel(wanted)
                });
            }
            else if (target.Existing == null && wanted != null)
            {
                plan.Diff.TeacherChanges.Add(new ClassImportTeacherChangeDto { ClassName = target.Name, ToTeacher = TeacherLabel(wanted) });
            }
        }

        // Students after the import
        var currentByStudent = currentAssignments
            .GroupBy(ca => ca.StudentId)
            .ToDictionary(g => g.Key, g => g.First());
        var desired = plan.ValidStudentRows.ToDictionary(r => students[r.StudentCode].Id, r => r);

        foreach (var row in plan.ValidStudentRows)
        {
            var student = students[row.StudentCode];
            var target = plan.FinalClasses[row.ClassName];
            target.StudentCodes.Add(student.StudentCode);

            if (!currentByStudent.TryGetValue(student.Id, out var current))
            {
                plan.AssignmentsToAdd.Add((student, target.Name));
                plan.Diff.StudentsAdded.Add(Change(student, null, target.Name));
                target.IsChanged = true;
                continue;
            }

            var fromName = existingById.TryGetValue(current.ClassId, out var fromClass) ? fromClass.ClassName : null;
            if (fromName != null && fromName.Equals(target.Name, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            plan.AssignmentsToDelete.Add(current);
            plan.AssignmentsToAdd.Add((student, target.Name));
            plan.Diff.StudentsMoved.Add(Change(student, fromName, target.Name));
            target.IsChanged = true;
            if (fromName != null && plan.FinalClasses.TryGetValue(fromName, out var source))
            {
                source.IsChanged = true;
            }
        }

        var namedStudents = plan.Rows.Students.Select(r => r.StudentCode).ToHashSet(StringComparer.OrdinalIgnoreCase);
        foreach (var current in currentAssignments.Where(ca => !desired.ContainsKey(ca.StudentId)))
        {
            var className = existingById.TryGetValue(current.ClassId, out var cls) ? cls.ClassName : null;
            var classStays = className != null && plan.FinalClasses.TryGetValue(className, out var stays) ? stays : null;
            // A2: a student the file does not name loses their class in this school year. A student named only on refused
            // rows, or in a class kept as it is, stays.
            var keep = classStays != null
                       && (namedStudents.Contains(current.Student?.StudentCode ?? string.Empty) || !classStays.FromFile);
            if (keep && classStays != null)
            {
                classStays.StudentCodes.Add(current.Student?.StudentCode ?? string.Empty);
                continue;
            }

            plan.AssignmentsToDelete.Add(current);
            plan.Diff.StudentsRemoved.Add(new ClassImportStudentChangeDto
            {
                StudentCode = current.Student?.StudentCode ?? string.Empty,
                FullName = current.Student?.FullName ?? string.Empty,
                FromClass = className
            });
            if (classStays != null)
            {
                classStays.IsChanged = true;
            }
        }

        // Warnings: class larger than its capacity (step 2), class without students
        foreach (var target in plan.FinalClasses.Values.OrderBy(c => c.Grade).ThenBy(c => c.Name))
        {
            var capacity = target.Existing?.Capacity ?? DefaultCapacity;
            if (target.StudentCodes.Count > capacity)
            {
                var capacityWarning = $"Lớp {target.Name} có {target.StudentCodes.Count} học sinh, vượt sĩ số tối đa {capacity}.";
                plan.Warnings.Add(capacityWarning);
                plan.ClassWarnings.Add(capacityWarning);
                plan.ClassWarningCount++;
            }

            if (target.FromFile && target.StudentCodes.Count == 0)
            {
                var emptyClassWarning = $"Lớp {target.Name} chưa có học sinh nào.";
                plan.Warnings.Add(emptyClassWarning);
                plan.ClassWarnings.Add(emptyClassWarning);
                plan.ClassWarningCount++;
            }
        }
    }

    #endregion

    #region Helpers

    private static ClassImportPreviewDto ToPreview(Plan p) => new()
    {
        SchoolYearId = p.Year.Id,
        SchoolYearName = p.Year.YearName,
        IsReimport = p.IsReimport,
        Classes = p.Rows.Classes,
        Students = p.Rows.Students,
        ClassSummaries = p.FinalClasses.Values
            .Select(c => new ClassImportClassSummaryDto
            {
                ClassName = c.Name,
                Grade = c.Grade,
                IsNew = c.Existing == null,
                StudentCount = c.StudentCodes.Count,
                Capacity = c.Existing?.Capacity ?? DefaultCapacity,
                HomeroomTeacherCode = c.Teacher?.StaffCode,
                HomeroomTeacherName = c.Teacher?.User?.FullName,
                IsChanged = c.IsChanged,
                StudentCodes = c.StudentCodes.OrderBy(s => s).ToList()
            })
            .Concat(p.ClassesToRemove.Select(c => new ClassImportClassSummaryDto
            {
                ClassName = c.ClassName,
                Grade = c.Grade,
                Capacity = c.Capacity,
                HomeroomTeacherCode = c.HomeroomTeacher?.StaffCode,
                HomeroomTeacherName = c.HomeroomTeacher?.User?.FullName,
                IsRemoved = true
            }))
            .OrderBy(c => c.Grade).ThenBy(c => c.ClassName)
            .ToList(),
        Diff = p.Diff,
        Warnings = p.Warnings,
        ClassWarnings = p.ClassWarnings,
        AgeWarnings = p.AgeWarningRows,
        ValidClassRows = p.Rows.Classes.Count(r => r.IsValid),
        InvalidClassRows = p.Rows.Classes.Count(r => !r.IsValid),
        ValidStudentRows = p.Rows.Students.Count(r => r.IsValid),
        InvalidStudentRows = p.Rows.Students.Count(r => !r.IsValid)
    };

    private static List<string> RowErrors(Plan p)
        => p.Rows.Classes.Where(r => !r.IsValid)
            .Select(r => $"Trang {ClassesSheet}, dòng {r.RowNumber}: {string.Join(" ", r.Errors)}")
            .Concat(p.Rows.Students.Where(r => !r.IsValid)
                .Select(r => $"Trang {StudentsSheet}, dòng {r.RowNumber}: {string.Join(" ", r.Errors)}"))
            .ToList();

    private static ClassImportStudentChangeDto Change(Student s, string? from, string? to) => new()
    {
        StudentCode = s.StudentCode,
        FullName = s.FullName,
        FromClass = from,
        ToClass = to
    };

    /// <summary>
    /// The teacher as the change list shows it: "Full name (code)", or only the name or only the code when the other
    /// is missing. The staff code is optional (OVR-54), so a teacher without one is shown by name alone.
    /// </summary>
    private static string? TeacherLabel(StaffProfile? teacher)
    {
        if (teacher == null)
        {
            return null;
        }

        var fullName = teacher.User?.FullName;
        var hasName = !string.IsNullOrEmpty(fullName);
        var hasCode = !string.IsNullOrEmpty(teacher.StaffCode);

        if (hasName && hasCode)
        {
            return $"{fullName} ({teacher.StaffCode})";
        }
        if (hasName)
        {
            return fullName;
        }
        return teacher.StaffCode;
    }

    private static bool IsTeacher(StaffProfile sp)
        => sp.User?.UserRoles?.Any(ur => ur.Role != null && ur.Role.Name == UserRoles.Teacher.ToString()) == true;

    private static string? NullIfEmpty(string? value) => string.IsNullOrWhiteSpace(value) ? null : value;

    /// <summary>Lower case, no accents, single spaces: header and sheet names are matched this way.</summary>
    internal static string NormalizeKey(string? value)
    {
        if (string.IsNullOrWhiteSpace(value)) return string.Empty;
        var decomposed = value.Trim().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(decomposed.Length);
        foreach (var ch in decomposed)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark)
            {
                sb.Append(ch);
            }
        }

        return Regex.Replace(sb.ToString().Normalize(NormalizationForm.FormC).Replace('đ', 'd').Replace('Đ', 'D'), @"\s+", " ").ToLowerInvariant();
    }

    /// <summary>Names are compared ignoring case and extra spaces, but not accents (different accents = different name).</summary>
    private static string NormalizeName(string? value)
        => Regex.Replace((value ?? string.Empty).Normalize(NormalizationForm.FormC).Trim(), @"\s+", " ").ToLowerInvariant();

    #endregion
}
