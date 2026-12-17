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
/// Staff account import (design C): the System Administrator previews the file, sees every row's result, and confirms.
/// Every row follows the single-account rules (UC-54): checked as typed, one role, never Parent or System
/// Administrator, accounts Disabled until enabled (OVR-07) unless "Bật tài khoản ngay" is ticked. No row is skipped
/// without a reason.
/// </summary>
public class StaffImporter : IStaffImporter
{
    internal const string ColFullName = "Họ và tên";
    internal const string ColEmail = "Email";
    internal const string ColPhone = "SĐT";
    internal const string ColRole = "Vai trò";
    internal const string ColStaffCode = "Mã nhân viên";
    internal const string ColPosition = "Chức vụ";
    internal const string ColDepartment = "Tổ / Bộ phận";

    internal static readonly (string Label, string Header)[] TemplateColumns =
    {
        (ColFullName, "Họ và tên (*)"),
        (ColEmail, "Email (*)"),
        (ColPhone, "SĐT (10 số)"),
        (ColRole, "Vai trò (*)"),
        (ColStaffCode, "Mã nhân viên"),
        (ColPosition, "Chức vụ"),
        (ColDepartment, "Tổ / Bộ phận"),
    };

    /// <summary>
    /// The role labels a file may use, exactly as the app shows them on the staff pages. Office Staff create Parent accounts
    /// from guardian records (OVR-25) and only the deployment operator creates System Administrator accounts (OVR-24), so
    /// neither is importable.
    /// </summary>
    internal static readonly IReadOnlyDictionary<string, string> RoleLabels = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Giáo viên"] = nameof(UserRoles.Teacher),
        ["Giáo vụ / Văn phòng"] = nameof(UserRoles.OfficeStaff),
        ["Nhân viên Bếp / Bán trú"] = nameof(UserRoles.ServiceStaff),
        ["Ban Giám hiệu"] = nameof(UserRoles.SchoolBoard),
    };

    // Header of the column that older templates had first (OVR-09 removed the username). A file that still has it is
    // refused with its own reason, because every later column would be read one place off.
    private const string FormerUsernameHeader = "Tên đăng nhập";

    private const string SheetName = "NhanSu";

    // Refusal when the file has warnings that the Administrator has not acknowledged (BR-77)
    private const string WarningsNotAcknowledgedText =
        "Excel file có cảnh báo chưa được xác nhận: đọc các cảnh báo và đánh dấu đã đọc trước khi nhập.";
    private const int MaxRows = 1000;

    private readonly IUnitOfWork _unitOfWork;
    private readonly IAccountLinkService _accountLinks;
    private readonly IAuditService _auditService;

    public StaffImporter(IUnitOfWork unitOfWork, IAccountLinkService accountLinks, IAuditService auditService)
    {
        _unitOfWork = unitOfWork;
        _accountLinks = accountLinks;
        _auditService = auditService;
    }

    public async Task<ApiResponse<List<StaffImportRowDto>>> PreviewAsync(Stream fileStream, CancellationToken cancellationToken = default)
    {
        List<StaffImportRowDto> rows;
        try
        {
            if (fileStream == null || fileStream.Length == 0)
            {
                return ApiResponse<List<StaffImportRowDto>>.Fail(SystemMessages.MSG41);
            }
            // A file made to exhaust the server's memory is refused before and right after loading (ImportFileGuard)
            var file = ImportFileGuard.Rereadable(fileStream);
            var packageRefusal = ImportFileGuard.CheckPackage(file);
            if (packageRefusal != null)
            {
                return ApiResponse<List<StaffImportRowDto>>.Fail(SystemMessages.MSG41, new List<string> { packageRefusal });
            }
            using var workbook = new XLWorkbook(file);
            var cellRefusal = ImportFileGuard.FindOverlongCells(workbook);
            if (cellRefusal != null)
            {
                return ApiResponse<List<StaffImportRowDto>>.Fail(SystemMessages.MSG41, new List<string> { cellRefusal });
            }
            var worksheet = workbook.Worksheets.FirstOrDefault();
            if (worksheet == null)
            {
                return ApiResponse<List<StaffImportRowDto>>.Fail(SystemMessages.MSG41, new List<string> { "Tệp Excel không chứa trang tính (sheet) nào." });
            }
            if (HasFormerUsernameColumn(worksheet))
            {
                return ApiResponse<List<StaffImportRowDto>>.Fail(SystemMessages.MSG41, new List<string>
                {
                    "Excel file theo mẫu cũ (có cột Tên đăng nhập). Tài khoản đăng nhập bằng email, không còn tên đăng nhập: vui lòng tải Mẫu Excel mới và nhập lại dữ liệu."
                });
            }
            // The cells are read by position: the header row must name the template columns in order (IMP-F04)
            var headerErrors = ImportTemplateHeader.Check(worksheet, TemplateColumns);
            if (headerErrors.Count > 0)
            {
                return ApiResponse<List<StaffImportRowDto>>.Fail(SystemMessages.MSG41, headerErrors);
            }
            rows = ReadRows(worksheet);
        }
        catch (Exception)
        {
            return ApiResponse<List<StaffImportRowDto>>.Fail(SystemMessages.MSG41, new List<string> { "Không đọc được Excel file (.xlsx)." });
        }

        if (rows.Count == 0)
        {
            return ApiResponse<List<StaffImportRowDto>>.Fail(SystemMessages.MSG49, new List<string> { "Excel file không có dòng dữ liệu nào." });
        }
        if (rows.Count > MaxRows)
        {
            return ApiResponse<List<StaffImportRowDto>>.Fail(SystemMessages.MSG01,
                new List<string> { $"Excel file vượt quá giới hạn tối đa {MaxRows} dòng mỗi lần nhập." });
        }

        await CheckRowsAsync(rows, cancellationToken);
        // Long values are quoted shortened in the messages, so the answer stays small (ImportEcho)
        ImportEcho.ShortenMessages(rows);
        return ApiResponse<List<StaffImportRowDto>>.Ok(rows);
    }

    public async Task<ApiResponse<StaffImportResultDto>> ImportAsync(StaffImportConfirmDto request, int? actorUserId = null, CancellationToken cancellationToken = default)
    {
        var rows = request.Rows ?? new List<StaffImportRowDto>();
        if (rows.Count == 0)
        {
            return ApiResponse<StaffImportResultDto>.Fail(SystemMessages.MSG49, new List<string> { "Không có dòng nào để nhập." });
        }
        if (rows.Count > MaxRows)
        {
            return ApiResponse<StaffImportResultDto>.Fail(SystemMessages.MSG01,
                new List<string> { $"Tối đa {MaxRows} dòng mỗi lần nhập." });
        }

        // The preview sent by the client is not trusted: every row is checked again against the current data
        foreach (var row in rows)
        {
            row.Messages = new List<ImportMessageDto>();
            row.IsValid = true;
        }
        await CheckRowsAsync(rows, cancellationToken);

        // OVR-13 all or nothing: one refused row means no account is created; the user fixes the file and imports it again
        var refusedCount = rows.Count(r => !r.IsValid);
        if (refusedCount > 0)
        {
            foreach (var row in rows)
            {
                row.Messages.Add(ImportMessageDto.Info(row.IsValid ? ImportTexts.ValidButNotImported : ImportTexts.RowNotImported));
            }
            var summary = ImportTexts.NothingImported(refusedCount);
            return new ApiResponse<StaffImportResultDto>
            {
                Success = false,
                Code = SystemMessages.MSG49.Code,
                Message = summary,
                Errors = new List<string> { summary },
                Data = new StaffImportResultDto { CreatedCount = 0, SkippedCount = rows.Count, EnableNow = request.EnableNow, Rows = rows }
            };
        }

        // BR-77: warnings do not refuse a row, but the file is imported only after the Administrator acknowledged them
        var rowsWithWarnings = rows.Count(r => r.Messages.Any(message => message.Severity == ImportSeverities.Warning));
        if (rowsWithWarnings > 0 && !request.WarningsAcknowledged)
        {
            return new ApiResponse<StaffImportResultDto>
            {
                Success = false,
                Code = SystemMessages.MSG01.Code,
                Message = WarningsNotAcknowledgedText,
                Errors = new List<string> { WarningsNotAcknowledgedText },
                Data = new StaffImportResultDto { CreatedCount = 0, SkippedCount = rows.Count, EnableNow = request.EnableNow, Rows = rows }
            };
        }

        var roles = await _unitOfWork.Repository<Role>().Query().ToListAsync(cancellationToken);
        var stamp = DateTime.UtcNow;
        var created = new List<User>();
        foreach (var row in rows.Where(r => r.IsValid))
        {
            var role = roles.First(r => r.Name == RoleLabels[row.Role.Normalize(System.Text.NormalizationForm.FormC)]);
            var user = new User
            {
                FullName = row.FullName,
                Email = row.Email,
                PhoneNumber = string.IsNullOrWhiteSpace(row.PhoneNumber) ? null : row.PhoneNumber.Trim(),
                // BR-63, UC-54 step 5: no password; Disabled until enabled (OVR-07) unless "enable now"
                PasswordHash = string.Empty,
                Status = request.EnableNow ? AccountStatus.PendingActivation : AccountStatus.Deactivated,
                CreatedAt = stamp,
                UserRoles = new List<UserRole> { new() { RoleId = role.Id } },
                StaffProfile = new StaffProfile
                {
                    // OVR-54: an empty optional column stays empty
                    StaffCode = string.IsNullOrWhiteSpace(row.StaffCode) ? null : row.StaffCode.Trim(),
                    Position = string.IsNullOrWhiteSpace(row.Position) ? null : row.Position.Trim(),
                    Department = string.IsNullOrWhiteSpace(row.Department) ? null : row.Department.Trim(),
                    // A new Teacher has no class yet; assigning a class sets this flag
                    IsHomeroomTeacher = false,
                    CreatedAt = stamp
                }
            };
            await _unitOfWork.Repository<User>().AddAsync(user, cancellationToken);
            created.Add(user);
            row.Messages.Add(ImportMessageDto.Info(request.EnableNow
                ? "Đã tạo tài khoản; chờ kích hoạt qua email."
                : "Đã tạo tài khoản ở trạng thái Đã khóa."));
        }

        var result = new StaffImportResultDto
        {
            CreatedCount = created.Count,
            SkippedCount = rows.Count - created.Count,
            EnableNow = request.EnableNow,
            Rows = rows
        };
        if (created.Count == 0)
        {
            return ApiResponse<StaffImportResultDto>.Ok(result, SystemMessages.MSG49);
        }

        await _auditService.LogActionAsync(
            actorUserId,
            AuditActions.StaffBulkImport,
            nameof(User),
            null,
            null,
            new { result.CreatedCount, result.SkippedCount, request.EnableNow, Emails = created.Select(u => u.Email) },
            null,
            cancellationToken);
        // One save: every account of the file is created, or none is
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        if (request.EnableNow)
        {
            foreach (var user in created)
            {
                if (!await _accountLinks.SendActivationLinkAsync(user, cancellationToken))
                {
                    result.ActivationLinksNotSent.Add(user.Email);
                    rows.FirstOrDefault(r => r.Email == user.Email)?.Messages.Add(
                        ImportMessageDto.Warning(ColEmail, user.Email, SystemMessages.MSG59.Content, SystemMessages.MSG59.Code));
                }
            }
        }

        var response = ApiResponse<StaffImportResultDto>.Ok(result, result.SkippedCount == 0 ? SystemMessages.MSG48 : SystemMessages.MSG49);
        if (result.ActivationLinksNotSent.Count > 0)
        {
            // The accounts exist; each holder can ask for a new link with "Quên mật khẩu" (UC-06 A3)
            response.Errors = new List<string>
            {
                $"{SystemMessages.MSG59.Content} ({result.ActivationLinksNotSent.Count} tài khoản chưa nhận được email kích hoạt)"
            };
        }
        return response;
    }

    public byte[] GenerateTemplate()
    {
        using var workbook = new XLWorkbook();
        var ws = workbook.Worksheets.Add(SheetName);
        for (var c = 0; c < TemplateColumns.Length; c++)
        {
            ws.Cell(1, c + 1).Value = TemplateColumns[c].Header;
        }
        ws.Row(1).Style.Font.Bold = true;
        var samples = new[]
        {
            new[] { "Nguyễn Văn An", "nguyenvana@truong.edu.vn", "0912345678", "Giáo viên", "GV101", "Giáo viên chủ nhiệm", "Tổ 1" },
            new[] { "Trần Thị Bình", "tranthibinh@truong.edu.vn", "", "Giáo vụ / Văn phòng", "", "", "" },
        };
        for (var r = 0; r < samples.Length; r++)
        {
            for (var c = 0; c < samples[r].Length; c++)
            {
                ws.Cell(r + 2, c + 1).Value = samples[r][c];
            }
        }
        // Every column is text, so a phone number or staff code keeps its leading zeros
        ws.Columns(1, TemplateColumns.Length).Style.NumberFormat.Format = "@";
        ws.Columns().AdjustToContents();

        // A second sheet lists the accepted role labels; the import reads only the first sheet
        var help = workbook.Worksheets.Add("HuongDan");
        help.Cell(1, 1).Value = "Vai trò được chấp nhận (ghi đúng như sau)";
        help.Cell(1, 1).Style.Font.Bold = true;
        var line = 2;
        foreach (var label in RoleLabels.Keys)
        {
            help.Cell(line++, 1).Value = label;
        }
        help.Cell(line + 1, 1).Value = "Tài khoản phụ huynh do Giáo vụ tạo từ hồ sơ người giám hộ; tài khoản Quản trị hệ thống do đơn vị vận hành SAWP tạo, ngoài giao diện SAWP.";
        // OVR-66 (BR-83): the staff code rule, as the import checks it
        help.Cell(line + 3, 1).Value = "Mã nhân viên";
        help.Cell(line + 3, 1).Style.Font.Bold = true;
        help.Cell(line + 4, 1).Value = "Bắt buộc với vai trò Giáo viên; không bắt buộc với các vai trò khác. Không trùng với mã đã có.";
        help.Cell(line + 5, 1).Value = SystemMessages.MSG342.Content + " Ví dụ: GV001, NV-12.";
        help.Column(1).AdjustToContents();

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    public byte[] BuildInvalidRowsWorkbook(IEnumerable<StaffImportRowDto> rows) =>
        ImportResultWorkbook.Build(SheetName, TemplateColumns, rows.Select(r => new ImportInvalidRowDto
        {
            RowNumber = r.RowNumber,
            Values = new List<string>
            {
                r.FullName, r.Email, r.PhoneNumber ?? string.Empty, r.Role,
                r.StaffCode ?? string.Empty, r.Position ?? string.Empty, r.Department ?? string.Empty
            },
            Messages = r.Messages
        }));

    /// <summary>Every non-empty row of the first sheet, as typed (leading/trailing spaces removed).</summary>
    private static List<StaffImportRowDto> ReadRows(IXLWorksheet worksheet)
    {
        var rows = new List<StaffImportRowDto>();
        var last = worksheet.LastRowUsed()?.RowNumber() ?? 1;
        for (var r = 2; r <= last; r++)
        {
            var row = worksheet.Row(r);
            string Cell(int c) => row.Cell(c).GetString()?.Trim() ?? string.Empty;
            var values = Enumerable.Range(1, TemplateColumns.Length).Select(Cell).ToArray();
            if (values.All(string.IsNullOrEmpty)) continue;
            rows.Add(new StaffImportRowDto
            {
                RowNumber = r,
                FullName = UnicodeText.Nfc(values[0])!, // OVR-16: the name in the composed Unicode form (NFC)
                Email = values[1],
                PhoneNumber = values[2].Length == 0 ? null : values[2],
                Role = values[3],
                StaffCode = values[4].Length == 0 ? null : values[4],
                Position = values[5].Length == 0 ? null : values[5],
                Department = values[6].Length == 0 ? null : values[6],
            });
        }
        return rows;
    }

    /// <summary>
    /// The rules of one row (UC-54), checked as typed, every failure reported; then duplicates in the file and in the
    /// system. Sets each row's messages, validity and outcome.
    /// </summary>
    private async Task CheckRowsAsync(List<StaffImportRowDto> rows, CancellationToken ct)
    {
        // OVR-54 (BR-64): an email is taken only by an enabled account; a Disabled one does not block it
        var existing = await _unitOfWork.Repository<User>().Query()
            .Where(u => u.Status != AccountStatus.Deactivated)
            .Select(u => u.Email)
            .ToListAsync(ct);
        var emailsInSystem = existing.Select(email => email.ToLowerInvariant()).ToHashSet();
        var codesInSystem = (await _unitOfWork.Repository<StaffProfile>().Query()
                .Where(s => s.StaffCode != null)
                .Select(s => s.StaffCode!)
                .ToListAsync(ct))
            .Select(c => c.ToLowerInvariant()).ToHashSet();

        // OVR-54 (BR-68): the guardian records that use an email of the file, to warn about them (MSG338)
        var guardians = await _unitOfWork.Repository<Guardian>().Query()
            .Where(g => g.Email != null)
            .Select(g => new { g.Email, g.FullName })
            .ToListAsync(ct);
        var guardianNameByEmail = new Dictionary<string, string>();
        foreach (var guardian in guardians)
        {
            var key = guardian.Email!.Trim().ToLowerInvariant();
            if (!guardianNameByEmail.ContainsKey(key))
            {
                guardianNameByEmail[key] = guardian.FullName;
            }
        }

        var emailsInFile = new Dictionary<string, int>();
        var codesInFile = new Dictionary<string, int>();

        foreach (var row in rows)
        {
            var m = row.Messages;
            row.FullName = row.FullName?.Trim() ?? string.Empty;
            row.Email = row.Email?.Trim() ?? string.Empty;
            row.Role = row.Role?.Trim() ?? string.Empty;

            if (row.FullName.Length == 0)
            {
                m.Add(ImportMessageDto.Error(ColFullName, row.FullName, "Thiếu họ và tên."));
            }
            else if (StudentValidationHelper.ValidateFullName(row.FullName, "họ và tên") is { } nameError)
            {
                m.Add(ImportMessageDto.Error(ColFullName, row.FullName, nameError));
            }
            if (row.Email.Length == 0)
            {
                m.Add(ImportMessageDto.Error(ColEmail, row.Email, "Thiếu email."));
            }
            else if (!EmailAddressRules.IsValid(row.Email))
            {
                m.Add(ImportMessageDto.Error(ColEmail, row.Email, $"Email '{ImportText.Key(row.Email)}' không hợp lệ."));
            }
            else if (guardianNameByEmail.TryGetValue(row.Email.ToLowerInvariant(), out var guardianName))
            {
                // A warning, not an error: the row can still be imported
                var warning = SystemMessages.MSG338.Content.Replace("{họ tên}", guardianName);
                m.Add(ImportMessageDto.Warning(ColEmail, row.Email, warning, SystemMessages.MSG338.Code));
            }
            var phone = row.PhoneNumber?.Trim();
            if (!string.IsNullOrEmpty(phone) && !StudentValidationHelper.IsValidPhone(phone))
            {
                m.Add(ImportMessageDto.Error(ColPhone, phone, $"SĐT '{ImportText.Key(phone)}': {SystemMessages.MSG122.Content}", SystemMessages.MSG122.Code));
            }
            var role = row.Role.Normalize(System.Text.NormalizationForm.FormC);
            if (!RoleLabels.ContainsKey(role))
            {
                var allowed = string.Join("; ", RoleLabels.Keys);
                var text = row.Role.Length == 0
                    ? $"Thiếu vai trò (chấp nhận: {allowed})."
                    : row.Role.Contains("phụ huynh", StringComparison.OrdinalIgnoreCase)
                        ? $"Vai trò '{ImportText.Key(row.Role)}' không nhập được: tài khoản phụ huynh do Giáo vụ tạo từ hồ sơ người giám hộ."
                        : $"Vai trò '{ImportText.Key(row.Role)}' không hợp lệ (chấp nhận đúng một trong: {allowed}).";
                m.Add(ImportMessageDto.Error(ColRole, row.Role, text));
            }
            // OVR-66 (BR-83): a Teacher row needs a staff code; any code given has the fixed format
            var isTeacherRow = false;
            if (RoleLabels.TryGetValue(role, out var roleName))
            {
                isTeacherRow = roleName == nameof(UserRoles.Teacher);
            }
            var staffCodeError = StaffCodeValidation.Check(row.StaffCode, isTeacherRow);
            if (staffCodeError == SystemMessages.MSG343.Content)
            {
                m.Add(ImportMessageDto.Error(ColStaffCode, row.StaffCode, staffCodeError, SystemMessages.MSG343.Code));
            }
            else if (staffCodeError != null)
            {
                m.Add(ImportMessageDto.Error(ColStaffCode, row.StaffCode?.Trim(), staffCodeError, SystemMessages.MSG342.Code));
            }
            CheckOptionalText(m, ColPosition, row.Position, StaffProfileRules.PositionLabel, StaffProfileRules.MaxPositionLength);
            CheckOptionalText(m, ColDepartment, row.Department, StaffProfileRules.DepartmentLabel, StaffProfileRules.MaxDepartmentLength);

            // Duplicates: in the system, then earlier in the same file
            var fieldErrors = m.Count(x => x.Severity == ImportSeverities.Error);
            var duplicate = false;
            duplicate |= CheckUnique(m, ColEmail, row.Email, emailsInSystem, emailsInFile, row.RowNumber, "Email");
            if (!string.IsNullOrWhiteSpace(row.StaffCode))
            {
                duplicate |= CheckUnique(m, ColStaffCode, row.StaffCode.Trim(), codesInSystem, codesInFile, row.RowNumber, "Mã nhân viên");
            }

            var hasError = m.Any(x => x.Severity == ImportSeverities.Error);
            row.IsValid = !hasError;
            // Duplicate only when the row is otherwise valid; a row with field errors is an Error
            row.Outcome = !hasError ? ImportRowOutcomes.Create
                : duplicate && fieldErrors == 0 ? ImportRowOutcomes.Duplicate
                : ImportRowOutcomes.Error;
        }
    }

    /// <summary>True when a header cell of the first row is the former "Tên đăng nhập" column (with or without "(*)").</summary>
    private static bool HasFormerUsernameColumn(IXLWorksheet worksheet)
    {
        foreach (var cell in worksheet.Row(1).CellsUsed())
        {
            var header = cell.GetString().Trim().Normalize(System.Text.NormalizationForm.FormC);
            if (header.StartsWith(FormerUsernameHeader, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    private static void CheckOptionalText(List<ImportMessageDto> m, string column, string? value, string label, int max)
    {
        if (TextValidationHelper.ValidateOptionalText(value, label, max) is { } error)
        {
            m.Add(ImportMessageDto.Error(column, value?.Trim(), error));
        }
    }

    /// <summary>Adds an error when the value is already in the system or on an earlier row; returns whether it was.</summary>
    private static bool CheckUnique(List<ImportMessageDto> m, string column, string value, HashSet<string> inSystem,
        Dictionary<string, int> inFile, int rowNumber, string label)
    {
        if (string.IsNullOrWhiteSpace(value)) return false;
        var key = value.ToLowerInvariant();
        if (inSystem.Contains(key))
        {
            m.Add(ImportMessageDto.Error(column, value, $"{label} '{ImportText.Key(value)}' đã có trong hệ thống."));
            return true;
        }
        if (inFile.TryGetValue(key, out var firstRow))
        {
            m.Add(ImportMessageDto.Error(column, value, $"{label} '{ImportText.Key(value)}' đã có ở dòng {firstRow} của Excel file."));
            return true;
        }
        inFile[key] = rowNumber;
        return false;
    }
}
