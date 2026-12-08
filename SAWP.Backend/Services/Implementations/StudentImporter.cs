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
        (ColGuardianPhone, "SĐT phụ huynh (10 số) (*)"),
        (ColRelationship, "Quan hệ (Bố/Mẹ/Người giám hộ) (*)"),
        (ColGuardianEmail, "Email phụ huynh (*)"),
        (ColAddress, "Địa chỉ thường trú (*)"),
    };

    public async Task<ApiResponse<List<ImportStudentRowDto>>> ParseExcelAsync(Stream fileStream, CancellationToken cancellationToken = default)
    {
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
            var headerErrors = ImportTemplateHeader.Check(worksheet, TemplateColumns);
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
            var schoolYearStartYear = activeSchoolYear?.StartDate.Year ?? DateTime.UtcNow.Year;
            var classesInYear = activeSchoolYear != null
                ? await _unitOfWork.Classes!.GetClassesBySchoolYearAsync(activeSchoolYear.Id, null, null, cancellationToken)
                : new List<Class>();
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
                var studentCode = row.Cell(1).GetString()?.Trim() ?? string.Empty;
                var fullName = row.Cell(2).GetString()?.Trim() ?? string.Empty;
                var dobCell = row.Cell(3);
                var dobRaw = dobCell.GetString()?.Trim() ?? string.Empty;
                var rawGender = row.Cell(4).GetString()?.Trim() ?? string.Empty;
                var guardianName = row.Cell(5).GetString()?.Trim() ?? string.Empty;
                var guardianPhone = row.Cell(6).GetString()?.Trim() ?? string.Empty;
                var relationship = row.Cell(7).GetString()?.Trim() ?? string.Empty;
                var guardianEmail = row.Cell(8).GetString()?.Trim() ?? string.Empty;
                var residentialArea = row.Cell(9).GetString()?.Trim() ?? string.Empty;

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

                var rowErrors = ValidateRowFields(item, schoolYearStartYear, allowOverAge: true, out var previewDob, out var overAge,
                    phoneIsNumberCell: IsNumberCell(row.Cell(6)));
                item.AllowAgeException = overAge;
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

                if (overAge && item.Errors.Count == 0)
                {
                    item.Messages.Add(ImportMessageDto.Warning(ColDateOfBirth, dobText,
                        "Học sinh vượt quá độ tuổi tiểu học: chỉ được nhập khi xác nhận nhập theo diện ngoại lệ quá tuổi."));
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
                    var schoolYearStartYear = schoolYear?.StartDate.Year ?? DateTime.UtcNow.Year;
                    var rowErrors = ValidateRowFields(row, schoolYearStartYear, request.AllowAgeException, out var parsedDob, out _,
                        confirmStep: true);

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
                        continue;
                    }

                    StudentValidationHelper.TryNormalizeGender(row.Gender, out var normalizedGender);
                    existingCodesInDb.Add(code.ToUpperInvariant());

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
                        result.GuardiansReused++;
                    }
                    else if (match.Kind == GuardianMatchKind.New)
                    {
                        guardian = new Guardian
                        {
                            FullName = row.GuardianName.Trim(),
                            PhoneNumber = string.IsNullOrWhiteSpace(row.GuardianPhone) ? null : row.GuardianPhone.Trim(),
                            Email = string.IsNullOrWhiteSpace(row.GuardianEmail) ? null : row.GuardianEmail.Trim(),
                            CreatedAt = DateTime.UtcNow
                        };
                        await _unitOfWork.Repository<Guardian>().AddAsync(guardian, cancellationToken);
                        knownGuardians.Add(guardian);
                        result.GuardiansCreated++;
                    }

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
                            IsPrimaryContact = true
                        }, cancellationToken);
                    }

                    result.SuccessCount++;
                    result.ImportedStudentCodes.Add(student.StudentCode);
                }

                // Lưu các Assignment và StudentGuardian của chunk
                await _unitOfWork.SaveChangesAsync(cancellationToken);
            }

            await _auditService.LogActionAsync(
                actorUserId,
                AuditActions.StudentBulkImport,
                nameof(Student),
                null,
                null,
                new { result.SuccessCount, result.SkippedCount, result.GuardiansCreated, result.GuardiansReused, result.GuardiansWithoutEmail },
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
    /// first. <paramref name="allowOverAge"/>: an over-age student (BR-01 exception) is flagged in
    /// <paramref name="overAge"/> instead of reported. The number-cell flag comes from the preview, which sees the cells.
    /// The date of birth is dd/MM/yyyy in the file; at the confirm step it comes back as the preview's yyyy-MM-dd.
    /// </summary>
    private static List<ImportMessageDto> ValidateRowFields(
        ImportStudentRowDto row, int schoolYearStartYear, bool allowOverAge, out DateTime dob, out bool overAge,
        bool phoneIsNumberCell = false, bool confirmStep = false)
    {
        var errors = new List<ImportMessageDto>();
        dob = default;
        overAge = false;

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
            var ageError = StudentValidationHelper.ValidateBirthDateAndAge(dob, schoolYearStartYear, allowAgeException: false);
            if (ageError != null)
            {
                if (StudentValidationHelper.IsOverPrimaryAge(dob, schoolYearStartYear))
                {
                    overAge = true;
                    if (!allowOverAge) errors.Add(ImportMessageDto.Error(ColDateOfBirth, dobText, ageError));
                }
                else
                {
                    errors.Add(ImportMessageDto.Error(ColDateOfBirth, dobText, ageError));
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

        // Guardian (UC-09 A3): every import row has one guardian with all contact fields (one guardian per student)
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
        if (phone.Length == 0)
        {
            errors.Add(ImportMessageDto.Error(ColGuardianPhone, phone, $"Thiếu SĐT phụ huynh ({SystemMessages.MSG122.Content})",
                SystemMessages.MSG122.Code));
        }
        else if (!StudentValidationHelper.IsValidPhone(phone))
        {
            errors.Add(phoneIsNumberCell
                ? ImportMessageDto.Error(ColGuardianPhone, phone, NumberCellError("SĐT phụ huynh", phone))
                : ImportMessageDto.Error(ColGuardianPhone, phone, $"SĐT phụ huynh '{phone}': {SystemMessages.MSG122.Content}",
                    SystemMessages.MSG122.Code));
        }

        if (email.Length == 0)
        {
            errors.Add(ImportMessageDto.Error(ColGuardianEmail, email, "Thiếu Email phụ huynh."));
        }
        else if (!GuardianMatcher.IsValidEmail(email))
        {
            errors.Add(ImportMessageDto.Error(ColGuardianEmail, email, $"Email phụ huynh '{email}': {SystemMessages.MSG123.Content}",
                SystemMessages.MSG123.Code));
        }

        // Permanent address of the student (required in the import)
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
        ImportResultWorkbook.Build("DanhSachHocSinh", TemplateColumns, rows.Select(r => new ImportInvalidRowDto
        {
            RowNumber = r.RowNumber,
            Values = new List<string>
            {
                r.StudentCode, r.FullName, AsTypedDate(r.DateOfBirth), r.Gender, r.GuardianName, r.GuardianPhone,
                r.Relationship, r.GuardianEmail ?? string.Empty, r.ResidentialArea ?? string.Empty
            },
            // Rows from an older client without messages still get their error texts
            Messages = r.Messages.Count > 0
                ? r.Messages
                : r.Errors.Select(e => ImportMessageDto.Error(null, null, e)).ToList()
        }));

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
