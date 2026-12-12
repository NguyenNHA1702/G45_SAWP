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
public class StudentImporter : IStudentImporter
{
    private readonly IUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;

    public StudentImporter(IUnitOfWork unitOfWork, IAuditService auditService)
    {
        _unitOfWork = unitOfWork;
        _auditService = auditService;
    }

    // Template columns in file order: the short label names a column in row messages, the header is the template text.
    // The parser reads the cells in this order; the invalid-row workbook writes them back in this order.
    internal const string ColCode = "Mã học sinh";
    internal const string ColFullName = "Họ và tên";
    internal const string ColDateOfBirth = "Ngày sinh";
    internal const string ColGender = "Giới tính";
    internal const string ColGuardianName = "Họ tên phụ huynh";
    internal const string ColGuardianPhone = "SĐT phụ huynh";
    internal const string ColRelationship = "Quan hệ";
    internal const string ColGuardianEmail = "Email phụ huynh";
    internal const string ColAddress = "Địa chỉ thường trú";

    internal static readonly (string Label, string Header)[] TemplateColumns =
    {
        (ColCode, "Mã học sinh (*)"),
        (ColFullName, "Họ và tên (*)"),
        (ColDateOfBirth, "Ngày sinh (dd/MM/yyyy) (*)"),
        (ColGender, "Giới tính (Nam/Nữ) (*)"),
        (ColGuardianName, "Họ tên phụ huynh (*)"),
        (ColGuardianPhone, "SĐT phụ huynh (10 số) (SĐT hoặc Email *)"),
        (ColRelationship, "Quan hệ (Bố/Mẹ/Người giám hộ) (*)"),
        (ColGuardianEmail, "Email phụ huynh (SĐT hoặc Email *)"),
        (ColAddress, "Địa chỉ thường trú (học sinh và phụ huynh) (*)"),
    };

    /// <summary>Headers of the template before OVR-15 (phone and email each required), still accepted.</summary>
    internal static readonly string?[] FormerHeaders =
    {
        null, null, null, null, null, "SĐT phụ huynh (10 số) (*)", null, "Email phụ huynh (*)", "Địa chỉ thường trú (*)",
    };

    public Task<ApiResponse<List<ImportStudentRowDto>>> ParseExcelAsync(Stream fileStream, CancellationToken cancellationToken = default)
        => ParseExcelAsync(fileStream, ImportModes.New, cancellationToken);

    public async Task<ApiResponse<List<ImportStudentRowDto>>> ParseExcelAsync(Stream fileStream, string mode, CancellationToken cancellationToken = default)
    {
        var updateOnly = mode == ImportModes.Update;
        try
        {
            var rows = new List<ImportStudentRowDto>();
            using var workbook = new XLWorkbook(fileStream);
            var worksheet = workbook.Worksheets.FirstOrDefault();

            if (worksheet == null)
            {
                return ApiResponse<List<ImportStudentRowDto>>.Fail(SystemMessages.MSG114, new List<string> { SystemMessages.MSG114.Content });
            }

            // Rows are read by their sheet number up to the last used row, so a sheet whose used range does not
            // start at row 1 is read in full
            var lastRow = worksheet.LastRowUsed()?.RowNumber() ?? 0;
            if (lastRow < 2)
            {
                return ApiResponse<List<ImportStudentRowDto>>.Fail(SystemMessages.MSG115, new List<string> { SystemMessages.MSG115.Content });
            }

            const int MaxRowsPerSheet = 5000;
            if (lastRow - 1 > MaxRowsPerSheet)
            {
                return ApiResponse<List<ImportStudentRowDto>>.Fail(
                    SystemMessages.MSG01,
                    new List<string> { $"Tệp Excel vượt quá giới hạn tối đa {MaxRowsPerSheet} dòng mỗi lần nhập." });
            }

            // The template no longer has the guardian ID number column (column 7 was "CCCD phụ huynh"); an old file
            // would shift every later column, so it is refused instead of misread
            if (worksheet.Row(1).CellsUsed().Any(c => c.GetString().Contains("CCCD", StringComparison.OrdinalIgnoreCase)
                                                   || c.GetString().Contains("CMND", StringComparison.OrdinalIgnoreCase)))
            {
                return ApiResponse<List<ImportStudentRowDto>>.Fail(SystemMessages.MSG41, new List<string>
                {
                    "Tệp Excel theo mẫu cũ (có cột CCCD phụ huynh). Hệ thống không còn lưu CCCD/CMND phụ huynh: vui lòng tải Mẫu Excel mới và nhập lại dữ liệu."
                });
            }

            // The cells are read by position: a file whose header row does not name the template columns in order
            // (swapped, missing or renamed columns) is refused before any row is read (IMP-F04)
            var headerErrors = ImportTemplateHeader.Check(worksheet, TemplateColumns, FormerHeaders);
            if (headerErrors.Count > 0)
            {
                return ApiResponse<List<ImportStudentRowDto>>.Fail(SystemMessages.MSG41, headerErrors);
            }

            var existingStudents = (await _unitOfWork.Repository<Student>().GetAllAsync(cancellationToken)).ToList();
            var existingStudentByCode = existingStudents
                .GroupBy(s => s.StudentCode.ToUpperInvariant())
                .ToDictionary(g => g.Key, g => g.First());
            var existingCodesInDb = existingStudentByCode.Keys.ToHashSet();

            var seenCodesInFile = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // Guardian preview (UC-09 step 3): existing records plus the ones earlier rows of this file would create
            var knownGuardians = (await _unitOfWork.Repository<Guardian>().GetAllAsync(cancellationToken)).ToList();

            // Load active school year for age-at-entry validation (BR-10) and read-only class display on duplicate rows
            var activeSchoolYear = _unitOfWork.Classes != null
                ? await _unitOfWork.Classes.GetActiveSchoolYearAsync(cancellationToken)
                : null;
            var schoolYearStartYear = StudentAgeRule.StartYearOf(activeSchoolYear?.StartDate, DateTime.UtcNow);
            var classesInYear = activeSchoolYear != null
                ? await _unitOfWork.Classes!.GetClassesBySchoolYearAsync(activeSchoolYear.Id, null, null, cancellationToken)
                : new List<Class>();
            // OVR-23 (BR-79), update only: a changed date of birth is compared with the grade of the student's class
            var placementsByStudentId = new Dictionary<int, List<StudentPlacements.Placement>>();
            if (updateOnly)
            {
                var existingStudentIds = new List<int>();
                foreach (var existingStudent in existingStudents)
                {
                    existingStudentIds.Add(existingStudent.Id);
                }
                placementsByStudentId = await StudentPlacements.LoadAsync(_unitOfWork, existingStudentIds, cancellationToken);
            }
            var activeClassNameByStudentId = new Dictionary<int, string>();
            foreach (var cls in classesInYear)
            {
                if (cls.ClassAssignments == null) continue;
                foreach (var ca in cls.ClassAssignments.Where(ca => ca.IsActive))
                {
                    activeClassNameByStudentId.TryAdd(ca.StudentId, cls.ClassName);
                }
            }

            for (int r = 2; r <= lastRow; r++)
            {
                var row = worksheet.Row(r);
                // Values are kept as typed, only leading/trailing spaces removed: a value that fails a check is
                // reported for the user to correct, never changed to pass it
                // OVR-16: the name and address cells are read in the composed Unicode form (NFC); every other cell
                // as typed (gender and relationship compare both forms)
                var studentCode = row.Cell(1).GetString()?.Trim() ?? string.Empty;
                var fullName = UnicodeText.Nfc(row.Cell(2).GetString()?.Trim()) ?? string.Empty;
                var dobCell = row.Cell(3);
                var dobRaw = dobCell.GetString()?.Trim() ?? string.Empty;
                var rawGender = row.Cell(4).GetString()?.Trim() ?? string.Empty;
                var guardianName = UnicodeText.Nfc(row.Cell(5).GetString()?.Trim()) ?? string.Empty;
                var guardianPhone = row.Cell(6).GetString()?.Trim() ?? string.Empty;
                var relationship = row.Cell(7).GetString()?.Trim() ?? string.Empty;
                var guardianEmail = row.Cell(8).GetString()?.Trim() ?? string.Empty;
                var residentialArea = UnicodeText.Nfc(row.Cell(9).GetString()?.Trim()) ?? string.Empty;

                // Check if row is entirely empty
                if (string.IsNullOrWhiteSpace(studentCode)
                    && string.IsNullOrWhiteSpace(fullName)
                    && string.IsNullOrWhiteSpace(dobRaw)
                    && string.IsNullOrWhiteSpace(rawGender)
                    && string.IsNullOrWhiteSpace(guardianName)
                    && string.IsNullOrWhiteSpace(guardianPhone)
                    && string.IsNullOrWhiteSpace(relationship)
                    && string.IsNullOrWhiteSpace(guardianEmail)
                    && string.IsNullOrWhiteSpace(residentialArea))
                {
                    continue;
                }

                // A date cell is read as its date; a text cell is checked as typed
                var dobText = dobCell.DataType == XLDataType.DateTime && TryParseExcelBirthDate(dobCell, out var cellDate)
                    ? cellDate.ToString("dd/MM/yyyy")
                    : dobRaw;

                var item = new ImportStudentRowDto
                {
                    RowNumber = r,
                    StudentCode = studentCode,
                    FullName = fullName,
                    DateOfBirth = dobText,
                    Gender = rawGender,
                    ClassName = string.Empty,
                    ResidentialArea = string.IsNullOrWhiteSpace(residentialArea) ? null : residentialArea,
                    GuardianName = guardianName,
                    GuardianPhone = guardianPhone,
                    GuardianEmail = string.IsNullOrWhiteSpace(guardianEmail) ? null : guardianEmail,
                    Relationship = relationship,
                    IsValid = true,
                    IsDuplicate = false
                };

                if (updateOnly)
                {
                    // OVR-13 update only: the row changes an existing student; empty cells mean "no change"
                    existingStudentByCode.TryGetValue(studentCode.ToUpperInvariant(), out var stored);
                    List<StudentPlacements.Placement>? storedPlacements = null;
                    if (stored != null)
                    {
                        placementsByStudentId.TryGetValue(stored.Id, out storedPlacements);
                    }
                    var updateMessages = CheckUpdateRow(item, stored, storedPlacements, schoolYearStartYear,
                        refuseUnacknowledgedAgeWarnings: false, confirmStep: false,
                        out var updateDob, out var updateAgeWarnings, out _);
                    if (StudentValidationHelper.IsValidStudentCode(studentCode) && !seenCodesInFile.Add(studentCode))
                    {
                        updateMessages.Insert(0, ImportMessageDto.Error(ColCode, studentCode, $"Mã học sinh '{studentCode}' bị trùng lặp trong tệp Excel."));
                    }
                    if (updateDob != default) item.DateOfBirth = updateDob.ToString("yyyy-MM-dd");
                    item.HasAgeWarning = updateAgeWarnings.Count > 0;
                    item.Messages.AddRange(updateMessages);
                    item.Errors = Texts(updateMessages);
                    item.IsValid = item.Errors.Count == 0;
                    item.ErrorMessage = item.IsValid ? null : string.Join(" ", item.Errors);
                    item.Outcome = UpdateOutcomeOf(item);
                    rows.Add(item);
                    continue;
                }

                var rowErrors = ValidateRowFields(item, schoolYearStartYear, refuseUnacknowledgedAgeWarning: false,
                    out var previewDob, out var previewAgeWarning, phoneIsNumberCell: IsNumberCell(row.Cell(6)));
                item.HasAgeWarning = previewAgeWarning != null;
                if (previewDob != default)
                {
                    // The same date in one unambiguous form for the preview table and the confirm step
                    item.DateOfBirth = previewDob.ToString("yyyy-MM-dd");
                }

                // Duplicates are checked only for a well-formed code
                if (StudentValidationHelper.IsValidStudentCode(studentCode))
                {
                    if (seenCodesInFile.Contains(studentCode))
                    {
                        item.IsDuplicate = true;
                        rowErrors.Add(ImportMessageDto.Error(ColCode, studentCode, $"Mã học sinh '{studentCode}' bị trùng lặp trong tệp Excel."));
                    }
                    else if (existingCodesInDb.Contains(studentCode.ToUpperInvariant()))
                    {
                        item.IsDuplicate = true;
                        if (existingStudentByCode.TryGetValue(studentCode.ToUpperInvariant(), out var existingStudent))
                        {
                            item.ClassName = activeClassNameByStudentId.TryGetValue(existingStudent.Id, out var activeClsName)
                                ? activeClsName
                                : existingStudent.ClassAssignments?.FirstOrDefault(ca => ca.IsActive)?.Class?.ClassName ?? string.Empty;
                        }
                        rowErrors.Add(ImportMessageDto.Error(ColCode, studentCode, $"Mã học sinh '{studentCode}' đã tồn tại trong cơ sở dữ liệu hệ thống."));
                    }
                }

                if (rowErrors.Count > 0)
                {
                    // Existing DB duplicate with no other errors keeps IsValid=true, IsDuplicate=true for duplicate resolution UI
                    if (item.IsDuplicate && rowErrors.Count == 1 && existingCodesInDb.Contains(studentCode.ToUpperInvariant()) && !seenCodesInFile.Contains(studentCode))
                    {
                        item.IsValid = true;
                    }
                    else
                    {
                        item.IsValid = false;
                    }
                    item.Messages.AddRange(rowErrors);
                    item.Errors = Texts(rowErrors);
                    item.ErrorMessage = string.Join(" ", item.Errors);
                }
                else
                {
                    seenCodesInFile.Add(studentCode);
                }

                if (item.IsValid && !item.IsDuplicate)
                {
                    PreviewGuardian(item, knownGuardians);
                }

                // OVR-23 (BR-79): the age warning (MSG98) is shown on a row without errors and acknowledged before the import
                if (previewAgeWarning != null && item.Errors.Count == 0)
                {
                    item.Messages.Add(ImportMessageDto.Warning(ColDateOfBirth, dobText, previewAgeWarning.Text, previewAgeWarning.MessageCode));
                }
                item.Outcome = OutcomeOf(item);

                rows.Add(item);
            }

            if (!rows.Any())
            {
                return ApiResponse<List<ImportStudentRowDto>>.Fail(SystemMessages.MSG115, new List<string> { SystemMessages.MSG115.Content });
            }

            return ApiResponse<List<ImportStudentRowDto>>.Ok(rows);
        }
        catch (Exception)
        {
            // The exception text is not shown: it is technical and may reveal internals
            return ApiResponse<List<ImportStudentRowDto>>.Fail(SystemMessages.MSG41,
                new List<string> { "Không đọc được tệp Excel (.xlsx). Hãy kiểm tra tệp được lưu từ Mẫu Excel và thử lại." });
        }
    }

    public async Task<ApiResponse<ImportStudentsResultDto>> ImportStudentsAsync(
        ImportStudentsConfirmDto request,
        int? actorUserId = null,
        CancellationToken cancellationToken = default)
    {
        if (request.ValidRows == null || !request.ValidRows.Any())
        {
            return ApiResponse<ImportStudentsResultDto>.Fail(SystemMessages.MSG49, new List<string> { "Không có bản ghi hợp lệ nào để nhập." });
        }

        if (request.ValidRows.Count > 5000)
        {
            return ApiResponse<ImportStudentsResultDto>.Fail(SystemMessages.MSG01, new List<string> { "Số lượng bản ghi nhập tối đa mỗi lần là 5.000 học sinh." });
        }

        var result = new ImportStudentsResultDto
        {
            TotalRows = request.ValidRows.Count
        };

        if (!ImportModes.IsValid(request.Mode))
        {
            return ApiResponse<ImportStudentsResultDto>.Fail(SystemMessages.MSG01, new List<string> { "Vui lòng chọn chế độ nhập: Chỉ thêm mới hoặc Chỉ cập nhật." });
        }

        var schoolYear = request.SchoolYearId.HasValue
            ? await _unitOfWork.Repository<SchoolYear>().GetByIdAsync(request.SchoolYearId.Value, cancellationToken)
            : await _unitOfWork.Classes.GetActiveSchoolYearAsync(cancellationToken);

        if (schoolYear != null && string.Equals(schoolYear.Status, SchoolYearStatuses.Archived, StringComparison.OrdinalIgnoreCase))
        {
            return ApiResponse<ImportStudentsResultDto>.Fail(SystemMessages.MSG01, new List<string> { $"Không thể nhập học sinh vào năm học đã lưu trữ ({schoolYear.YearName})." });
        }

        var schoolYearName = schoolYear?.YearName ?? DateTime.UtcNow.Year.ToString();

        // Tối ưu hóa hiệu năng: Cache dữ liệu kiểm tra trùng lặp để xử lý mượt mà lên tới 5,000 học sinh
        var studentRepo = _unitOfWork.Repository<Student>();
        var existingStudents = studentRepo != null ? await studentRepo.GetAllAsync(cancellationToken) : null;
        var existingCodesInDb = existingStudents != null
            ? existingStudents.Select(s => s.StudentCode.ToUpperInvariant()).ToHashSet()
            : new HashSet<string>();
        bool checkCodeWithRepo = existingStudents == null;

        // UC-09: guardian records only, never user accounts. Existing records plus the ones created by this import,
        // so that siblings in one file share a record (matched by the guardian-record email, never phone).
        var knownGuardians = (await _unitOfWork.Repository<Guardian>().GetAllAsync(cancellationToken)).ToList();
        var eligibleIds = new HashSet<Guardian>(ReferenceEqualityComparer.Instance);

        if (request.Mode == ImportModes.Update)
        {
            return await ImportUpdatesAsync(request, schoolYear, result, actorUserId, cancellationToken);
        }

        // OVR-13 all or nothing: every row is checked first; one refused row means nothing is saved
        var refused = CheckNewRows(request, StudentAgeRule.StartYearOf(schoolYear?.StartDate, DateTime.UtcNow), existingCodesInDb, knownGuardians);
        // OVR-23 (BR-79): the age warnings Office Staff acknowledged, recorded in the audit entry
        var acknowledgedAgeWarnings = new List<StudentAgeWarning>();
        if (refused.Count > 0)
        {
            return Refuse(request.ValidRows, refused, result);
        }

        await _unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            const int chunkSize = 500;
            // Every row sent is checked again; the client's IsValid / IsDuplicate flags are not trusted, so a row is
            // never left out without a reason in the result
            var validRowsList = request.ValidRows.ToList();

            for (int i = 0; i < validRowsList.Count; i += chunkSize)
            {
                var chunk = validRowsList.Skip(i).Take(chunkSize).ToList();
                var createdStudents = new List<(ImportStudentRowDto Row, Student Student)>();
                var guardianOfStudent = new Dictionary<Student, Guardian>(ReferenceEqualityComparer.Instance);

                // 1. Thêm danh sách Student trong chunk
                foreach (var row in chunk)
                {
                    var code = (row.StudentCode ?? string.Empty).Trim();
                    var schoolYearStartYear = StudentAgeRule.StartYearOf(schoolYear?.StartDate, DateTime.UtcNow);
                    var rowErrors = ValidateRowFields(row, schoolYearStartYear,
                        refuseUnacknowledgedAgeWarning: !request.AgeWarningsAcknowledged,
                        out var parsedDob, out var rowAgeWarning, confirmStep: true);

                    if (rowErrors.Count == 0)
                    {
                        var isCodeExisting = existingCodesInDb.Contains(code.ToUpperInvariant())
                            || (checkCodeWithRepo && await _unitOfWork.Students.ExistsByStudentCodeAsync(code, null, cancellationToken));
                        if (isCodeExisting)
                        {
                            rowErrors.Add(ImportMessageDto.Error(ColCode, code, $"Mã {code} đã tồn tại trong hệ thống, bỏ qua."));
                        }
                    }

                    // Matching is recomputed here; the preview sent by the client is not trusted
                    var match = rowErrors.Count == 0
                        ? GuardianMatcher.Match(row.GuardianName, row.GuardianEmail, knownGuardians)
                        : new GuardianMatch(GuardianMatchKind.None, null, null);
                    if (match.Kind == GuardianMatchKind.Conflict)
                    {
                        rowErrors.Add(ImportMessageDto.Error(ColGuardianEmail, row.GuardianEmail, $"{match.Note} Học sinh {code} chưa được nhập.", SystemMessages.MSG112.Code));
                    }

                    if (rowErrors.Count > 0)
                    {
                        result.SkippedCount++;
                        result.Errors.Add($"Dòng {row.RowNumber}: {string.Join(" ", Texts(rowErrors))}");
                        rowErrors.Add(ImportMessageDto.Info("Không nhập dòng này."));
                        result.RowResults.Add(new ImportRowResultDto { RowNumber = row.RowNumber, Key = code, Imported = false, Messages = rowErrors });
                        continue;
                    }

                    StudentValidationHelper.TryNormalizeGender(row.Gender, out var normalizedGender);
                    existingCodesInDb.Add(code.ToUpperInvariant());
                    if (rowAgeWarning != null)
                    {
                        rowAgeWarning.StudentCode = code;
                        acknowledgedAgeWarnings.Add(rowAgeWarning);
                    }

                    var student = new Student
                    {
                        StudentCode = code,
                        FullName = row.FullName.Trim(),
                        DateOfBirth = parsedDob,
                        Gender = normalizedGender,
                        EnrollmentDate = DateTime.UtcNow,
                        Status = "Active", // Workflow step: Save Profiles & Set Student Status = 'Active'
                        ResidentialArea = row.ResidentialArea?.Trim(),
                        // The template has no special-needs columns: the flag is set only in the student form, never
                        // from values the client adds to the confirm request
                        IsSpecialNeeds = false,
                        SpecialNeedsNotes = null,
                        CreatedAt = DateTime.UtcNow
                    };

                    await _unitOfWork.Students.AddAsync(student, cancellationToken);
                    createdStudents.Add((row, student));

                    // Guardian record, no account (UC-09 step 5, A3, A4). The match above already includes records
                    // created by earlier rows of this import, so siblings share one record.
                    Guardian? guardian = null;
                    if (match.Kind == GuardianMatchKind.Reused)
                    {
                        guardian = match.Record!;
                        GuardianMatcher.FillEmptyFields(guardian, row.GuardianPhone, row.GuardianEmail);
                        if (string.IsNullOrWhiteSpace(guardian.Address)) guardian.Address = row.ResidentialArea?.Trim();
                        result.GuardiansReused++;
                    }
                    else if (match.Kind == GuardianMatchKind.New)
                    {
                        guardian = new Guardian
                        {
                            FullName = row.GuardianName.Trim(),
                            PhoneNumber = string.IsNullOrWhiteSpace(row.GuardianPhone) ? null : row.GuardianPhone.Trim(),
                            Email = string.IsNullOrWhiteSpace(row.GuardianEmail) ? null : row.GuardianEmail.Trim(),
                            Address = row.ResidentialArea?.Trim(),
                            CreatedAt = DateTime.UtcNow
                        };
                        await _unitOfWork.Repository<Guardian>().AddAsync(guardian, cancellationToken);
                        knownGuardians.Add(guardian);
                        result.GuardiansCreated++;
                    }

                    result.RowResults.Add(new ImportRowResultDto
                    {
                        RowNumber = row.RowNumber,
                        Key = code,
                        Imported = true,
                        Messages = new List<ImportMessageDto>
                        {
                            ImportMessageDto.Info(match.Kind == GuardianMatchKind.Reused
                                ? "Đã nhập học sinh; dùng hồ sơ phụ huynh có sẵn."
                                : "Đã nhập học sinh; tạo hồ sơ phụ huynh mới.")
                        }
                    });

                    if (guardian != null)
                    {
                        if (string.IsNullOrWhiteSpace(guardian.Email))
                        {
                            result.GuardiansWithoutEmail++; // A4: imported, not eligible for an account
                        }
                        else if (guardian.UserId == null)
                        {
                            eligibleIds.Add(guardian);
                        }
                        guardianOfStudent[student] = guardian;
                    }
                }

                if (!createdStudents.Any())
                {
                    continue;
                }

                // Save the students and new guardian records to get their ids
                await _unitOfWork.SaveChangesAsync(cancellationToken);

                // 3. Liên kết phụ huynh (StudentGuardian) với ID thực tế (xếp lớp thực hiện tại UC-69 / UC-16)
                foreach (var (row, student) in createdStudents)
                {
                    // StudentGuardian: linked as primary guardian (UC-09 step 5)
                    if (guardianOfStudent.TryGetValue(student, out var guardian))
                    {
                        await _unitOfWork.Repository<StudentGuardian>().AddAsync(new StudentGuardian
                        {
                            StudentId = student.Id,
                            GuardianId = guardian.Id,
                            Relationship = StudentValidationHelper.TryParseRelationship(row.Relationship, out var relationshipType)
                                ? relationshipType
                                : RelationshipTypes.Guardian,
                            IsPrimaryContact = true,
                            // OVR-12 (BR-12): a new student's only contact, and the guardian who manages the child
                            ContactOrder = 1,
                            ManagesInApp = true
                        }, cancellationToken);
                    }

                    result.SuccessCount++;
                    result.ImportedStudentCodes.Add(student.StudentCode);
                }

                // Lưu các Assignment và StudentGuardian của chunk
                await _unitOfWork.SaveChangesAsync(cancellationToken);
            }

            if (result.SkippedCount > 0)
            {
                // A row became invalid between the check above and the save (e.g. the same code created meanwhile):
                // all or nothing, so nothing of this import is kept
                await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
                var failed = result.RowResults.Where(r => !r.Imported).ToDictionary(r => r.RowNumber, r => r.Messages.Where(m => m.Severity != ImportSeverities.Info).ToList());
                return Refuse(request.ValidRows, failed, new ImportStudentsResultDto { TotalRows = result.TotalRows });
            }

            await _auditService.LogActionAsync(
                actorUserId,
                AuditActions.StudentBulkImport,
                nameof(Student),
                null,
                null,
                new { result.SuccessCount, result.SkippedCount, result.GuardiansCreated, result.GuardiansReused, result.GuardiansWithoutEmail, AcknowledgedAgeWarnings = acknowledgedAgeWarnings },
                null, // TODO: pass the client IP address; it is not recorded yet.
                cancellationToken);

            await _unitOfWork.SaveChangesAsync(cancellationToken);
            await _unitOfWork.CommitTransactionAsync(cancellationToken);

            result.GuardiansEligibleForAccountIds = eligibleIds.Select(g => g.Id).Distinct().OrderBy(id => id).ToList();
            return ApiResponse<ImportStudentsResultDto>.Ok(result, result.SuccessCount > 0 ? SystemMessages.MSG48 : SystemMessages.MSG49);
        }
        catch (Exception)
        {
            // Nothing was saved (one transaction). The exception text is not shown to the user.
            await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
            return ApiResponse<ImportStudentsResultDto>.Fail(SystemMessages.MSG50,
                new List<string> { "Không có học sinh nào được nhập: đã xảy ra lỗi hệ thống khi lưu. Vui lòng thử lại sau." });
        }
    }

    public async Task<byte[]> GenerateExcelTemplateAsync(CancellationToken cancellationToken = default)
    {
        await Task.CompletedTask;
        using var workbook = new XLWorkbook();
        var worksheet = workbook.Worksheets.Add("DanhSachHocSinh");

        // Headers (UC-09: Student & Guardian records only; class placement is handled in /classes via UC-69 / UC-16)
        var headers = TemplateColumns.Select(c => c.Header).ToArray();

        for (int i = 0; i < headers.Length; i++)
        {
            var cell = worksheet.Cell(1, i + 1);
            cell.Value = headers[i];
            cell.Style.Font.Bold = true;
            cell.Style.Fill.BackgroundColor = XLColor.FromHtml("#4F46E5");
            cell.Style.Font.FontColor = XLColor.White;
            cell.Style.Alignment.Horizontal = XLAlignmentHorizontalValues.Center;
        }

        // Sample Data Rows
        var sampleRows = new[]
        {
            new[] { "HS2026001", "Nguyễn Văn An", "15/05/2020", "Nam", "Nguyễn Văn Nam", "0912345678", "Bố", "nguyenvannam@example.com", "Số 12 Phố Huế, Hai Bà Trưng, Hà Nội" },
            new[] { "HS2026002", "Trần Thị Mai", "22/08/2020", "Nữ", "Trần Đình Khang", "0987654321", "Bố", "trandinhkhang@example.com", "Số 45 Cầu Giấy, Cầu Giấy, Hà Nội" },
            new[] { "HS2026003", "Lê Gia Bảo", "10/03/2020", "Nam", "Phạm Thu Hương", "0944556677", "Mẹ", "phamthuhuong@example.com", "Số 88 Nguyễn Trãi, Thanh Xuân, Hà Nội" }
        };

        for (int r = 0; r < sampleRows.Length; r++)
        {
            for (int c = 0; c < sampleRows[r].Length; c++)
            {
                worksheet.Cell(r + 2, c + 1).Value = sampleRows[r][c];
            }
        }

        // Code and phone columns are Text, so a typed "0912345678" keeps its leading zero
        foreach (var textColumn in new[] { 1, 6 })
        {
            worksheet.Column(textColumn).Style.NumberFormat.Format = "@";
        }

        worksheet.Columns().AdjustToContents();

        using var memoryStream = new MemoryStream();
        workbook.SaveAs(memoryStream);
        return memoryStream.ToArray();
    }

    /// <summary>
    /// The field checks of one import row, shared by the preview and the confirm step (one rule per field). Values are
    /// checked as typed, only leading/trailing spaces ignored, and every failing check is reported, not only the
    /// first. The age is never an error (OVR-23, BR-79): an age outside 6–10 is returned in <paramref name="ageWarning"/>
    /// (MSG98), and becomes an error only when <paramref name="refuseUnacknowledgedAgeWarning"/> is set (a confirm
    /// without the acknowledgement). The number-cell flag comes from the preview, which sees the cells.
    /// The date of birth is dd/MM/yyyy in the file; at the confirm step it comes back as the preview's yyyy-MM-dd.
    /// </summary>
    private static List<ImportMessageDto> ValidateRowFields(
        ImportStudentRowDto row, int schoolYearStartYear, bool refuseUnacknowledgedAgeWarning, out DateTime dob,
        out StudentAgeWarning? ageWarning, bool phoneIsNumberCell = false, bool confirmStep = false)
    {
        var errors = new List<ImportMessageDto>();
        dob = default;
        ageWarning = null;

        var code = row.StudentCode?.Trim() ?? string.Empty;
        if (code.Length == 0)
        {
            errors.Add(ImportMessageDto.Error(ColCode, code, "Thiếu mã học sinh."));
        }
        else if (!StudentValidationHelper.IsValidStudentCode(code))
        {
            errors.Add(ImportMessageDto.Error(ColCode, code, $"Mã học sinh '{code}' không hợp lệ ({StudentValidationHelper.StudentCodeRule})."));
        }

        var fullName = row.FullName?.Trim() ?? string.Empty;
        if (StudentValidationHelper.ValidateFullName(row.FullName, "họ và tên học sinh") is { } nameError)
        {
            errors.Add(ImportMessageDto.Error(ColFullName, fullName, nameError));
        }

        var dobText = row.DateOfBirth?.Trim() ?? string.Empty;
        if (dobText.Length == 0)
        {
            errors.Add(ImportMessageDto.Error(ColDateOfBirth, dobText, "Thiếu ngày sinh học sinh."));
        }
        else if (!StudentValidationHelper.TryParseExcelDateSlashOnly(dobText, out dob)
                 && !(confirmStep && DateTime.TryParseExact(dobText, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                     System.Globalization.DateTimeStyles.None, out dob)))
        {
            errors.Add(ImportMessageDto.Error(ColDateOfBirth, dobText,
                $"Ngày sinh '{dobText}' không đúng định dạng bắt buộc dd/MM/yyyy (không dùng dd-MM-yyyy hoặc chữ)."));
        }
        else
        {
            var birthDateError = StudentAgeRule.BirthDateError(dob, DateTime.UtcNow.Date);
            if (birthDateError != null)
            {
                errors.Add(ImportMessageDto.Error(ColDateOfBirth, dobText, birthDateError));
            }
            else
            {
                // A new student has no class yet: the age is compared with the standard primary-school ages
                ageWarning = StudentAgeRule.WarningWithoutGrade(dob, schoolYearStartYear);
                if (ageWarning != null && refuseUnacknowledgedAgeWarning)
                {
                    errors.Add(ImportMessageDto.Error(ColDateOfBirth, dobText, ageWarning.Text, ageWarning.MessageCode));
                }
            }
        }

        var gender = row.Gender?.Trim() ?? string.Empty;
        if (!StudentValidationHelper.TryNormalizeGender(gender, out _))
        {
            errors.Add(ImportMessageDto.Error(ColGender, gender, gender.Length == 0
                ? "Thiếu giới tính (chỉ chấp nhận 'Nam' hoặc 'Nữ')."
                : $"Giới tính '{gender}' không hợp lệ (chỉ chấp nhận đúng 'Nam' hoặc 'Nữ')."));
        }

        // Guardian (OVR-15): every row has one guardian with a name, a relationship, the address and a phone number or
        // an email (at least one)
        var guardianName = row.GuardianName?.Trim() ?? string.Empty;
        var phone = row.GuardianPhone?.Trim() ?? string.Empty;
        var email = row.GuardianEmail?.Trim() ?? string.Empty;
        var relationship = row.Relationship?.Trim() ?? string.Empty;

        if (guardianName.Length == 0)
        {
            errors.Add(ImportMessageDto.Error(ColGuardianName, guardianName, "Thiếu Họ tên phụ huynh."));
        }
        else if (StudentValidationHelper.ValidateFullName(guardianName, "họ tên phụ huynh") is { } guardianNameError)
        {
            errors.Add(ImportMessageDto.Error(ColGuardianName, guardianName, guardianNameError));
        }

        if (!StudentValidationHelper.TryParseRelationship(relationship, out _))
        {
            var allowed = string.Join(", ", StudentValidationHelper.ImportRelationships.Keys);
            errors.Add(ImportMessageDto.Error(ColRelationship, relationship, relationship.Length == 0
                ? $"Thiếu Quan hệ với học sinh (chấp nhận: {allowed})."
                : $"Quan hệ '{relationship}' không hợp lệ (chấp nhận: {allowed})."));
        }

        // An invalid phone from a cell Excel stored as a number has most likely lost its leading zero: say so
        // instead of the plain format message
        if (phone.Length == 0 && email.Length == 0)
        {
            errors.Add(ImportMessageDto.Error(ColGuardianPhone, phone, "Thiếu SĐT và Email phụ huynh: cần ít nhất một trong hai."));
        }
        else if (phone.Length > 0 && !StudentValidationHelper.IsValidPhone(phone))
        {
            errors.Add(phoneIsNumberCell
                ? ImportMessageDto.Error(ColGuardianPhone, phone, NumberCellError("SĐT phụ huynh", phone))
                : ImportMessageDto.Error(ColGuardianPhone, phone, $"SĐT phụ huynh '{phone}': {SystemMessages.MSG122.Content}",
                    SystemMessages.MSG122.Code));
        }

        if (email.Length > 0 && !EmailAddressRules.IsValid(email))
        {
            errors.Add(ImportMessageDto.Error(ColGuardianEmail, email, $"Email phụ huynh '{email}': {SystemMessages.MSG123.Content}",
                SystemMessages.MSG123.Code));
        }

        // Permanent address of the student, also stored as the guardian's address (required, OVR-15)
        var address = row.ResidentialArea?.Trim() ?? string.Empty;
        if (address.Length == 0)
        {
            errors.Add(ImportMessageDto.Error(ColAddress, address, "Thiếu địa chỉ thường trú."));
        }
        else if (TextValidationHelper.ValidateOptionalText(address, "địa chỉ thường trú", StudentValidationHelper.ResidentialAreaMaxLength) is { } addressError)
        {
            errors.Add(ImportMessageDto.Error(ColAddress, address, addressError));
        }

        return errors;
    }

    #region OVR-13: all or nothing, update only

    /// <summary>
    /// The confirm-step checks of every row in new-only mode, without saving: field rules, codes already in SAWP or
    /// earlier in the request, and guardian conflicts (with the records earlier rows would create). Rows with errors,
    /// keyed by row number.
    /// </summary>
    private static Dictionary<int, List<ImportMessageDto>> CheckNewRows(
        ImportStudentsConfirmDto request, int schoolYearStartYear, HashSet<string> existingCodes, List<Guardian> knownGuardians)
    {
        var refused = new Dictionary<int, List<ImportMessageDto>>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var guardians = knownGuardians.ToList();
        foreach (var row in request.ValidRows)
        {
            var code = row.StudentCode?.Trim() ?? string.Empty;
            var errors = ValidateRowFields(row, schoolYearStartYear, refuseUnacknowledgedAgeWarning: !request.AgeWarningsAcknowledged,
                out _, out _, confirmStep: true);
            if (errors.Count == 0)
            {
                if (existingCodes.Contains(code.ToUpperInvariant()))
                {
                    errors.Add(ImportMessageDto.Error(ColCode, code, $"Mã học sinh '{code}' đã tồn tại trong hệ thống (chế độ Chỉ thêm mới).", SystemMessages.MSG12.Code));
                }
                else if (!seen.Add(code))
                {
                    errors.Add(ImportMessageDto.Error(ColCode, code, $"Mã học sinh '{code}' bị trùng lặp trong tệp Excel."));
                }
            }
            if (errors.Count == 0)
            {
                var match = GuardianMatcher.Match(row.GuardianName, row.GuardianEmail, guardians);
                if (match.Kind == GuardianMatchKind.Conflict)
                {
                    errors.Add(ImportMessageDto.Error(ColGuardianEmail, row.GuardianEmail, match.Note!, SystemMessages.MSG112.Code));
                }
                else if (match.Kind == GuardianMatchKind.New)
                {
                    guardians.Add(new Guardian { FullName = row.GuardianName, Email = row.GuardianEmail });
                }
            }
            if (errors.Count > 0)
            {
                refused[row.RowNumber] = errors;
            }
        }
        return refused;
    }

    /// <summary>
    /// The refusal of a whole confirm (OVR-13): nothing is saved; every refused row is listed with its reasons, and the
    /// valid rows say why they were not imported, so the result file shows every row.
    /// </summary>
    private static ApiResponse<ImportStudentsResultDto> Refuse(
        List<ImportStudentRowDto> rows, Dictionary<int, List<ImportMessageDto>> refused, ImportStudentsResultDto result)
    {
        result.SuccessCount = 0;
        result.SkippedCount = rows.Count;
        result.ImportedStudentCodes.Clear();
        result.Errors = refused.OrderBy(kv => kv.Key).Select(kv => $"Dòng {kv.Key}: {string.Join(" ", Texts(kv.Value))}").ToList();
        result.RowResults = rows.Select(r => new ImportRowResultDto
        {
            RowNumber = r.RowNumber,
            Key = r.StudentCode?.Trim() ?? string.Empty,
            Imported = false,
            Messages = refused.TryGetValue(r.RowNumber, out var messages)
                ? messages.Append(ImportMessageDto.Info(ImportTexts.RowNotImported)).ToList()
                : new List<ImportMessageDto> { ImportMessageDto.Info(ImportTexts.ValidButNotImported) }
        }).ToList();
        result.GuardiansCreated = result.GuardiansReused = result.GuardiansWithoutEmail = 0;
        result.GuardiansEligibleForAccountIds.Clear();
        var summary = ImportTexts.NothingImported(refused.Count);
        return new ApiResponse<ImportStudentsResultDto>
        {
            Success = false,
            Code = SystemMessages.MSG49.Code,
            Message = summary,
            Errors = new List<string> { summary }.Concat(result.Errors).ToList(),
            Data = result
        };
    }

    /// <summary>
    /// The checks of one update-only row against the stored student. Empty cells mean "no change". A changed date of
    /// birth gets the age warnings of OVR-23 (BR-79, IMP-M16): against the grade of the student's class in the active
    /// and in a Draft school year (<paramref name="placements"/>), or against the standard primary-school ages when the
    /// student has no class. The warnings are returned in <paramref name="ageWarnings"/> and are errors only when
    /// <paramref name="refuseUnacknowledgedAgeWarnings"/> is set (a confirm without the acknowledgement).
    /// </summary>
    private static List<ImportMessageDto> CheckUpdateRow(
        ImportStudentRowDto row, Student? stored, List<StudentPlacements.Placement>? placements, int schoolYearStartYear,
        bool refuseUnacknowledgedAgeWarnings, bool confirmStep,
        out DateTime dob, out List<StudentAgeWarning> ageWarnings, out StudentUpdate changes)
    {
        var messages = new List<ImportMessageDto>();
        dob = default;
        ageWarnings = new List<StudentAgeWarning>();
        changes = new StudentUpdate();

        var code = row.StudentCode?.Trim() ?? string.Empty;
        if (code.Length == 0)
        {
            messages.Add(ImportMessageDto.Error(ColCode, code, "Thiếu mã học sinh."));
            return messages;
        }
        if (!StudentValidationHelper.IsValidStudentCode(code))
        {
            messages.Add(ImportMessageDto.Error(ColCode, code, $"Mã học sinh '{code}' không hợp lệ ({StudentValidationHelper.StudentCodeRule})."));
            return messages;
        }
        if (stored == null)
        {
            messages.Add(ImportMessageDto.Error(ColCode, code,
                $"Mã học sinh '{code}' chưa có trong SAWP: chế độ Chỉ cập nhật chỉ sửa học sinh đã có."));
            return messages;
        }

        var name = row.FullName?.Trim() ?? string.Empty;
        if (name.Length > 0)
        {
            if (StudentValidationHelper.ValidateFullName(name, "họ và tên học sinh") is { } nameError)
                messages.Add(ImportMessageDto.Error(ColFullName, name, nameError));
            else if (name != stored.FullName)
                changes.FullName = name;
        }

        var dobText = row.DateOfBirth?.Trim() ?? string.Empty;
        if (dobText.Length > 0)
        {
            var dobErrors = CheckBirthDate(dobText, confirmStep, out dob);
            messages.AddRange(dobErrors);
            if (dobErrors.Count == 0 && dob.Date != stored.DateOfBirth.Date)
            {
                changes.DateOfBirth = dob.Date;
                ageWarnings = StudentPlacements.WarningsFor(dob, placements, schoolYearStartYear, stored.StudentCode);
            }
        }

        var gender = row.Gender?.Trim() ?? string.Empty;
        if (gender.Length > 0)
        {
            if (!StudentValidationHelper.TryNormalizeGender(gender, out var normalizedGender))
                messages.Add(ImportMessageDto.Error(ColGender, gender, $"Giới tính '{gender}' không hợp lệ (chỉ chấp nhận đúng 'Nam' hoặc 'Nữ')."));
            else if (normalizedGender != stored.Gender)
                changes.Gender = normalizedGender;
        }

        var address = row.ResidentialArea?.Trim() ?? string.Empty;
        if (address.Length > 0)
        {
            if (TextValidationHelper.ValidateOptionalText(address, "địa chỉ thường trú", StudentValidationHelper.ResidentialAreaMaxLength) is { } addressError)
                messages.Add(ImportMessageDto.Error(ColAddress, address, addressError));
            else if (address != stored.ResidentialArea)
                changes.ResidentialArea = address;
        }

        if (messages.Count == 0)
        {
            if (changes.FullName != null) messages.Add(ImportMessageDto.Info(ColFullName, changes.FullName, $"'{stored.FullName}' → '{changes.FullName}'"));
            if (changes.DateOfBirth != null) messages.Add(ImportMessageDto.Info(ColDateOfBirth, dobText, $"'{stored.DateOfBirth:dd/MM/yyyy}' → '{changes.DateOfBirth:dd/MM/yyyy}'"));
            if (changes.Gender != null) messages.Add(ImportMessageDto.Info(ColGender, changes.Gender, $"'{stored.Gender}' → '{changes.Gender}'"));
            if (changes.ResidentialArea != null) messages.Add(ImportMessageDto.Info(ColAddress, changes.ResidentialArea, $"'{stored.ResidentialArea}' → '{changes.ResidentialArea}'"));
        }

        foreach (var ageWarning in ageWarnings)
        {
            if (refuseUnacknowledgedAgeWarnings)
            {
                messages.Add(ImportMessageDto.Error(ColDateOfBirth, dobText, ageWarning.Text, ageWarning.MessageCode));
            }
            else
            {
                messages.Add(ImportMessageDto.Warning(ColDateOfBirth, dobText, ageWarning.Text, ageWarning.MessageCode));
            }
        }

        // The guardian columns are not used in update only (guardians are changed in the guardian section)
        if (new[] { row.GuardianName, row.GuardianPhone, row.Relationship, row.GuardianEmail }.Any(v => !string.IsNullOrWhiteSpace(v)))
        {
            messages.Add(ImportMessageDto.Warning(ColGuardianName, row.GuardianName,
                "Chế độ Chỉ cập nhật không sửa thông tin phụ huynh: các cột phụ huynh của dòng này không được dùng."));
        }
        return messages;
    }

    /// <summary>The fields an update-only row changes (null = no change).</summary>
    private sealed class StudentUpdate
    {
        public string? FullName { get; set; }
        public DateTime? DateOfBirth { get; set; }
        public string? Gender { get; set; }
        public string? ResidentialArea { get; set; }
        public bool Any => FullName != null || DateOfBirth != null || Gender != null || ResidentialArea != null;
    }

    /// <summary>
    /// The date of birth as typed (dd/MM/yyyy; yyyy-MM-dd from the preview at confirm): an error only when it is not a
    /// real date or lies in the future (OVR-23, BR-79). The age is checked by the caller.
    /// </summary>
    private static List<ImportMessageDto> CheckBirthDate(string dobText, bool confirmStep, out DateTime dob)
    {
        var errors = new List<ImportMessageDto>();
        if (!StudentValidationHelper.TryParseExcelDateSlashOnly(dobText, out dob)
            && !(confirmStep && DateTime.TryParseExact(dobText, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
                System.Globalization.DateTimeStyles.None, out dob)))
        {
            errors.Add(ImportMessageDto.Error(ColDateOfBirth, dobText,
                $"Ngày sinh '{dobText}' không đúng định dạng bắt buộc dd/MM/yyyy (không dùng dd-MM-yyyy hoặc chữ)."));
            return errors;
        }
        var birthDateError = StudentAgeRule.BirthDateError(dob, DateTime.UtcNow.Date);
        if (birthDateError != null)
        {
            errors.Add(ImportMessageDto.Error(ColDateOfBirth, dobText, birthDateError));
        }
        return errors;
    }

    /// <summary>Update only: Error > Warning > Update > No change.</summary>
    private static string UpdateOutcomeOf(ImportStudentRowDto item)
    {
        if (item.Messages.Any(m => m.Severity == ImportSeverities.Error)) return ImportRowOutcomes.Error;
        if (item.Messages.Any(m => m.Severity == ImportSeverities.Warning)) return ImportRowOutcomes.Warning;
        return item.Messages.Any(m => m.Severity == ImportSeverities.Info && m.Column != null)
            ? ImportRowOutcomes.Update
            : ImportRowOutcomes.NoChange;
    }

    /// <summary>
    /// The confirm of an update-only import (OVR-13): every row is checked again against the stored students; one
    /// refused row means nothing is saved. Each changed student gets its own audit entry with the old and new values.
    /// </summary>
    private async Task<ApiResponse<ImportStudentsResultDto>> ImportUpdatesAsync(
        ImportStudentsConfirmDto request, SchoolYear? schoolYear, ImportStudentsResultDto result, int? actorUserId, CancellationToken ct)
    {
        var startYear = StudentAgeRule.StartYearOf(schoolYear?.StartDate, DateTime.UtcNow);
        var codes = request.ValidRows.Select(r => (r.StudentCode ?? string.Empty).Trim().ToUpperInvariant()).ToHashSet();
        var students = (await _unitOfWork.Repository<Student>().GetAllAsync(ct))
            .Where(s => codes.Contains(s.StudentCode.ToUpperInvariant()))
            .GroupBy(s => s.StudentCode.ToUpperInvariant())
            .ToDictionary(g => g.Key, g => g.First());

        // OVR-23 (BR-79): a changed date of birth is compared with the grade of the student's class
        var storedStudentIds = new List<int>();
        foreach (var storedStudent in students.Values)
        {
            storedStudentIds.Add(storedStudent.Id);
        }
        var placementsByStudentId = await StudentPlacements.LoadAsync(_unitOfWork, storedStudentIds, ct);

        var refused = new Dictionary<int, List<ImportMessageDto>>();
        var plans = new List<(ImportStudentRowDto Row, Student Student, StudentUpdate Changes, List<ImportMessageDto> Messages, List<StudentAgeWarning> AgeWarnings)>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var row in request.ValidRows)
        {
            var code = (row.StudentCode ?? string.Empty).Trim();
            students.TryGetValue(code.ToUpperInvariant(), out var stored);
            List<StudentPlacements.Placement>? storedPlacements = null;
            if (stored != null)
            {
                placementsByStudentId.TryGetValue(stored.Id, out storedPlacements);
            }
            var messages = CheckUpdateRow(row, stored, storedPlacements, startYear,
                refuseUnacknowledgedAgeWarnings: !request.AgeWarningsAcknowledged, confirmStep: true,
                out _, out var rowAgeWarnings, out var changes);
            if (code.Length > 0 && !seen.Add(code))
            {
                messages.Insert(0, ImportMessageDto.Error(ColCode, code, $"Mã học sinh '{code}' bị trùng lặp trong tệp Excel."));
            }
            var errors = messages.Where(m => m.Severity == ImportSeverities.Error).ToList();
            if (errors.Count > 0)
            {
                refused[row.RowNumber] = errors;
            }
            else
            {
                plans.Add((row, stored!, changes, messages, rowAgeWarnings));
            }
        }
        if (refused.Count > 0)
        {
            return Refuse(request.ValidRows, refused, result);
        }

        await _unitOfWork.BeginTransactionAsync(ct);
        try
        {
            foreach (var (row, student, changes, messages, rowAgeWarnings) in plans)
            {
                var notes = messages.Where(m => m.Severity == ImportSeverities.Info).ToList();
                if (!changes.Any)
                {
                    result.UnchangedCount++;
                    result.RowResults.Add(new ImportRowResultDto { RowNumber = row.RowNumber, Key = student.StudentCode, Imported = false,
                        Messages = new List<ImportMessageDto> { ImportMessageDto.Info("Không có thay đổi.") } });
                    continue;
                }

                var oldValues = new { student.FullName, student.DateOfBirth, student.Gender, student.ResidentialArea };
                if (changes.FullName != null) student.FullName = changes.FullName;
                if (changes.DateOfBirth != null) student.DateOfBirth = changes.DateOfBirth.Value;
                if (changes.Gender != null) student.Gender = changes.Gender;
                if (changes.ResidentialArea != null) student.ResidentialArea = changes.ResidentialArea;
                await _unitOfWork.Repository<Student>().UpdateAsync(student, ct);
                await _auditService.LogActionAsync(actorUserId, AuditActions.StudentUpdate, nameof(Student), student.Id.ToString(),
                    oldValues, new { student.FullName, student.DateOfBirth, student.Gender, student.ResidentialArea, Source = "Excel import (update only)", AcknowledgedAgeWarnings = rowAgeWarnings },
                    null, ct);

                result.SuccessCount++;
                result.ImportedStudentCodes.Add(student.StudentCode);
                result.RowResults.Add(new ImportRowResultDto { RowNumber = row.RowNumber, Key = student.StudentCode, Imported = true,
                    Messages = notes.Append(ImportMessageDto.Info("Đã cập nhật học sinh.")).ToList() });
            }

            await _auditService.LogActionAsync(actorUserId, AuditActions.StudentBulkImport, nameof(Student), null, null,
                new { Mode = ImportModes.Update, UpdatedCount = result.SuccessCount, result.UnchangedCount }, null, ct);
            await _unitOfWork.SaveChangesAsync(ct);
            await _unitOfWork.CommitTransactionAsync(ct);
        }
        catch (Exception)
        {
            await _unitOfWork.RollbackTransactionAsync(CancellationToken.None);
            return ApiResponse<ImportStudentsResultDto>.Fail(SystemMessages.MSG50,
                new List<string> { "Không có học sinh nào được cập nhật: đã xảy ra lỗi hệ thống khi lưu. Vui lòng thử lại sau." });
        }
        return ApiResponse<ImportStudentsResultDto>.Ok(result, SystemMessages.MSG48);
    }

    #endregion

    private static List<string> Texts(IEnumerable<ImportMessageDto> messages) =>
        messages.Where(m => m.Severity == ImportSeverities.Error).Select(m => m.Text).ToList();

    /// <summary>The row's outcome (design A): Error > Duplicate > Warning > Reuse > Create.</summary>
    private static string OutcomeOf(ImportStudentRowDto item)
    {
        if (item.IsDuplicate) return item.Messages.Any(m => m.Severity == ImportSeverities.Error && m.Column != ColCode)
            ? ImportRowOutcomes.Error
            : ImportRowOutcomes.Duplicate;
        if (!item.IsValid || item.Messages.Any(m => m.Severity == ImportSeverities.Error)) return ImportRowOutcomes.Error;
        if (item.Messages.Any(m => m.Severity == ImportSeverities.Warning)) return ImportRowOutcomes.Warning;
        return item.GuardianMatch == "Reused" ? ImportRowOutcomes.Reuse : ImportRowOutcomes.Create;
    }

    private static bool IsNumberCell(IXLCell cell) => cell.DataType == XLDataType.Number;

    private static string NumberCellError(string fieldLabel, string value) =>
        $"{fieldLabel} '{value}' được Excel lưu dạng số nên có thể đã mất số 0 ở đầu. Hãy định dạng cột là Văn bản (Text) và nhập lại.";

    public byte[] BuildInvalidRowsWorkbook(IEnumerable<ImportStudentRowDto> rows) =>
        ImportResultWorkbook.Build("DanhSachHocSinh", TemplateColumns, rows.Select(ToResultRow));

    /// <summary>A preview row in the result workbook: the values as typed and the row's messages.</summary>
    private static ImportInvalidRowDto ToResultRow(ImportStudentRowDto r) =>
        new ImportInvalidRowDto
        {
            RowNumber = r.RowNumber,
            Values = new List<string>
            {
                r.StudentCode, r.FullName, AsTypedDate(r.DateOfBirth), r.Gender, r.GuardianName, r.GuardianPhone,
                r.Relationship, r.GuardianEmail ?? string.Empty, r.ResidentialArea ?? string.Empty
            },
            // Rows from an older client without messages still get their error texts
            Messages = r.Messages.Count > 0
                ? new List<ImportMessageDto>(r.Messages)
                : r.Errors.Select(e => ImportMessageDto.Error(null, null, e)).ToList()
        };

    /// <summary>The two person-name columns the name-case option may re-case (OVR-17 option: student and guardian).</summary>
    private static readonly string[] NameColumnsToNormalise = { ColFullName, ColGuardianName };

    /// <summary>One name SAWP re-cased in the review file: the sheet row, the column label, the value before and after.</summary>
    private sealed record NameCaseChange(int RowNumber, string ColumnLabel, string Before, string After);

    public async Task<ApiResponse<byte[]>> BuildNameCaseReviewWorkbookAsync(Stream fileStream, string mode, CancellationToken cancellationToken = default)
    {
        // 1. Re-case the name cells in a copy of the uploaded workbook
        var changes = new List<NameCaseChange>();
        using var normalisedFile = new MemoryStream();
        using (var workbook = new XLWorkbook(fileStream))
        {
            var worksheet = workbook.Worksheets.FirstOrDefault();
            if (worksheet != null)
            {
                var lastRow = worksheet.LastRowUsed()?.RowNumber() ?? 0;
                foreach (var columnLabel in NameColumnsToNormalise)
                {
                    var columnNumber = ColumnNumberOf(columnLabel);
                    for (var rowNumber = 2; rowNumber <= lastRow; rowNumber++)
                    {
                        var cell = worksheet.Cell(rowNumber, columnNumber);
                        var typedName = cell.GetString().Trim();
                        var change = NormaliseNameCase(typedName);
                        if (change != null)
                        {
                            cell.Value = change;
                            changes.Add(new NameCaseChange(rowNumber, columnLabel, typedName, change));
                        }
                    }
                }
            }
            workbook.SaveAs(normalisedFile);
        }
        normalisedFile.Position = 0;

        // 2. Check the re-cased file exactly as an upload would be checked
        var parsed = await ParseExcelAsync(normalisedFile, mode, cancellationToken);
        if (!parsed.Success || parsed.Data == null)
        {
            // The file itself is wrong (template, size, no rows): the same answer as the preview gives
            return ApiResponse<byte[]>.Fail(parsed.Message, parsed.Errors, parsed.Code);
        }

        // 3. Every row of the file, with its check result and a note on each re-cased name
        var reviewRows = new List<ImportInvalidRowDto>();
        foreach (var row in parsed.Data)
        {
            var reviewRow = ToResultRow(row);
            foreach (var change in changes)
            {
                if (change.RowNumber != row.RowNumber) continue;
                reviewRow.NormalisedColumns.Add(change.ColumnLabel);
                reviewRow.Messages.Insert(0, ImportMessageDto.Info(change.ColumnLabel, change.After,
                    $"Đã tự động chuẩn hóa viết hoa từ '{change.Before}' thành '{change.After}'. Vui lòng kiểm tra lại trước khi nhập."));
            }
            if (reviewRow.Messages.Count == 0)
            {
                reviewRow.Messages.Add(ImportMessageDto.Info(null, null, "Không có lỗi."));
            }
            reviewRows.Add(reviewRow);
        }
        return ApiResponse<byte[]>.Ok(ImportResultWorkbook.Build("DanhSachHocSinh", TemplateColumns, reviewRows));
    }

    /// <summary>
    /// The name in the OVR-17 form when that is the only thing wrong with it; null when the name is empty, already right,
    /// or breaks another name rule (OVR-16), which the check then reports as usual.
    /// </summary>
    private static string? NormaliseNameCase(string typedName)
    {
        if (typedName.Length == 0) return null;
        var recasedName = StudentValidationHelper.SuggestNameCapitalisation(typedName);
        if (recasedName == typedName) return null;
        var recasedNameIsValid = StudentValidationHelper.ValidateFullName(recasedName) == null;
        if (!recasedNameIsValid) return null;
        return recasedName;
    }

    /// <summary>The 1-based sheet column of a template column.</summary>
    private static int ColumnNumberOf(string columnLabel)
    {
        for (var index = 0; index < TemplateColumns.Length; index++)
        {
            if (TemplateColumns[index].Label == columnLabel) return index + 1;
        }
        throw new ArgumentException($"Unknown import column '{columnLabel}'.", nameof(columnLabel));
    }

    /// <summary>The preview sends a valid date as yyyy-MM-dd; the file takes it back as dd/MM/yyyy, as the user typed it.</summary>
    private static string AsTypedDate(string? value) =>
        DateTime.TryParseExact(value, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.None, out var d)
            ? d.ToString("dd/MM/yyyy")
            : value ?? string.Empty;

    /// <summary>
    /// Fills the guardian columns of the preview: new / reused / conflict and account eligibility. A guardian that a
    /// previous row of the same file creates is added to <paramref name="knownGuardians"/>, so siblings show "Reused".
    /// </summary>
    private static void PreviewGuardian(ImportStudentRowDto item, List<Guardian> knownGuardians)
    {
        var match = GuardianMatcher.Match(item.GuardianName, item.GuardianEmail, knownGuardians);
        item.GuardianMatch = match.Kind.ToString();
        item.GuardianMatchNote = match.Note;
        switch (match.Kind)
        {
            case GuardianMatchKind.Conflict:
                item.IsValid = false;
                item.Messages.Add(ImportMessageDto.Error(ColGuardianEmail, item.GuardianEmail, match.Note!, SystemMessages.MSG112.Code));
                item.Errors = new List<string> { match.Note! };
                item.ErrorMessage = match.Note;
                break;
            case GuardianMatchKind.New:
                knownGuardians.Add(new Guardian
                {
                    FullName = item.GuardianName,
                    Email = item.GuardianEmail
                });
                item.GuardianEligibleForAccount = GuardianMatch.IsEligibleForAccount(item.GuardianEmail, null);
                break;
            case GuardianMatchKind.Reused:
                if (match.Note != null)
                {
                    // Same email, another name: imported with the existing record, worth a check (MSG111)
                    item.Messages.Add(ImportMessageDto.Warning(ColGuardianName, item.GuardianName, match.Note, SystemMessages.MSG111.Code));
                }
                item.GuardianEligibleForAccount = GuardianMatch.IsEligibleForAccount(item.GuardianEmail, match.Record);
                break;
        }
    }

    private static bool TryParseExcelBirthDate(IXLCell cell, out DateTime parsed)
    {
        parsed = default;
        if (cell.IsEmpty()) return false;

        if (cell.DataType == XLDataType.DateTime)
        {
            parsed = cell.GetDateTime().Date;
            return true;
        }

        var raw = cell.GetString()?.Trim();
        return StudentValidationHelper.TryParseExcelDateSlashOnly(raw, out parsed);
    }

}
