using System.Security.Claims;
using API.Extensions;
using Core.Constants;
using Core.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Services.Interfaces;

namespace API.Controllers;

[ApiController]
[Route("api/[controller]")]
public class StudentsController : BaseApiController
{
    private readonly IStudentService _studentService;
    private readonly IStudentImporter _studentImporter;

    public StudentsController(IStudentService studentService, IStudentImporter studentImporter)
    {
        _studentService = studentService;
        _studentImporter = studentImporter;
    }

    [HttpPost]
    [Authorize(Roles = "OfficeStaff")]
    [ProducesResponseType(typeof(ApiResponse<StudentProfileDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<StudentProfileDto>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CreateStudent([FromBody] CreateStudentDto request, CancellationToken cancellationToken)
    {
        var result = await _studentService.CreateStudentAsync(request, User.GetUserId(), cancellationToken);
        if (!result.Success)
        {
            if (result.Code == SystemMessages.MSG12.Code)
            {
                return Conflict(result);
            }
            return BadRequest(result);
        }

        return Ok(result);
    }

    [HttpGet]
    [Authorize(Roles = "OfficeStaff,SchoolBoard")]
    [ProducesResponseType(typeof(ApiResponse<PaginatedResult<StudentProfileDto>>), StatusCodes.Status200OK)]
    public async Task<IActionResult> GetStudents([FromQuery] StudentFilterDto filter, CancellationToken cancellationToken)
    {
        var result = await _studentService.GetStudentsPagedAsync(filter, cancellationToken);
        return Ok(result);
    }

    [HttpGet("{id}")]
    [Authorize(Roles = "Parent,Teacher,OfficeStaff,SchoolBoard")]
    [ProducesResponseType(typeof(ApiResponse<StudentProfileDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<StudentProfileDto>), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ApiResponse<StudentProfileDto>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetStudentProfile(int id, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var roles = User.GetRoles();
        var userRole = roles.Contains(Core.Enums.UserRoles.OfficeStaff) ? nameof(Core.Enums.UserRoles.OfficeStaff)
            : roles.Contains(Core.Enums.UserRoles.SchoolBoard) ? nameof(Core.Enums.UserRoles.SchoolBoard)
            : roles.Contains(Core.Enums.UserRoles.Teacher) ? nameof(Core.Enums.UserRoles.Teacher)
            : roles.Contains(Core.Enums.UserRoles.Parent) ? nameof(Core.Enums.UserRoles.Parent)
            : User.Claims.FirstOrDefault(c => c.Type == ClaimTypes.Role)?.Value;

        var result = await _studentService.GetStudentProfileAsync(id, userId, userRole, cancellationToken);
        if (!result.Success)
        {
            if (result.Code == SystemMessages.MSG10.Code)
            {
                return StatusCode(StatusCodes.Status403Forbidden, result);
            }
            return NotFound(result);
        }

        return Ok(result);
    }

    [HttpPut("{id}")]
    [Authorize(Roles = "OfficeStaff")]
    [ProducesResponseType(typeof(ApiResponse<StudentProfileDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<StudentProfileDto>), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ApiResponse<StudentProfileDto>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> UpdateStudent(int id, [FromBody] UpdateStudentDto request, CancellationToken cancellationToken)
    {
        var result = await _studentService.UpdateStudentAsync(id, request, User.GetUserId(), cancellationToken);
        if (!result.Success)
        {
            if (result.Code == SystemMessages.MSG11.Code)
            {
                return NotFound(result);
            }
            return BadRequest(result);
        }

        return Ok(result);
    }

    [HttpPost("{id}/activate")]
    [Authorize(Roles = "OfficeStaff")]
    [ProducesResponseType(typeof(ApiResponse<bool>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<bool>), StatusCodes.Status404NotFound)]
    public async Task<IActionResult> ActivateStudent(int id, CancellationToken cancellationToken)
    {
        var result = await _studentService.ActivateStudentAsync(id, User.GetUserId(), cancellationToken);
        return result.Success ? Ok(result) : NotFound(result);
    }

    /// <summary>
    /// UC-09 A2 (OVR-30, BR-81): deletes a student created by mistake, only while it has no history (MSG327);
    /// otherwise nothing is deleted (MSG328).
    /// </summary>
    [HttpDelete("{id:int}")]
    [Authorize(Roles = "OfficeStaff")]
    public async Task<IActionResult> DeleteStudent(int id, CancellationToken cancellationToken)
        => ToActionResult(await _studentService.DeleteStudentAsync(id, User.GetUserId(), cancellationToken));

    [HttpGet("check-duplicate")]
    [Authorize(Roles = "OfficeStaff")]
    [ProducesResponseType(typeof(ApiResponse<DuplicateCheckResultDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<DuplicateCheckResultDto>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> CheckDuplicate([FromQuery] string studentCode, CancellationToken cancellationToken)
    {
        var result = await _studentService.CheckDuplicateAsync(studentCode, cancellationToken);
        return Ok(result);
    }

    [HttpPost("resolve-duplicate")]
    [Authorize(Roles = "OfficeStaff")]
    [ProducesResponseType(typeof(ApiResponse<StudentProfileDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<StudentProfileDto>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ResolveDuplicate([FromBody] ResolveDuplicateStudentDto request, CancellationToken cancellationToken)
    {
        var result = await _studentService.ResolveDuplicateAsync(request, User.GetUserId(), cancellationToken);
        return result.Success ? Ok(result) : BadRequest(result);
    }

    #region Excel Bulk Import (UC-10)

    // Import workflow: planned redesign, see docs/import-workflow-redesign.md. Do not change the import flow, its
    // validation messages or its result model unless the team agreed on the task; keep the rules listed there.
    // The file at most 5 MB; the request carrying it a little more, so the size check below answers with its message
    private const long MaxImportFileBytes = ImportTexts.MaxImportFileBytes;
    private const long MaxImportRequestBytes = ImportTexts.MaxImportRequestBytes;

    [HttpPost("import/parse")]
    [Authorize(Roles = "OfficeStaff")]
    [RequestSizeLimit(MaxImportRequestBytes)]
    [ProducesResponseType(typeof(ApiResponse<List<ImportStudentRowDto>>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<List<ImportStudentRowDto>>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ParseExcel(IFormFile file, [FromForm] string? mode, CancellationToken cancellationToken)
    {
        // OVR-13: the user picks the mode before uploading (new only or update only)
        mode ??= ImportModes.New;
        var uploadError = await CheckImportUploadAsync(file, mode, cancellationToken);
        if (uploadError != null)
        {
            return BadRequest(ApiResponse<List<ImportStudentRowDto>>.Fail(uploadError.Value.Message, new List<string> { uploadError.Value.Detail }));
        }

        using var stream = file.OpenReadStream();
        var result = await _studentImporter.ParseExcelAsync(stream, mode, cancellationToken);
        return result.Success ? Ok(result) : BadRequest(result);
    }

    /// <summary>
    /// OVR-17 option: the uploaded file with the student and guardian names re-cased where only the capital letters were
    /// wrong, checked, and written back with a "Kết quả" column (re-cased cells in blue). Nothing is stored; the user
    /// reviews the file and imports it again.
    /// </summary>
    [HttpPost("import/normalize-names")]
    [Authorize(Roles = "OfficeStaff")]
    [RequestSizeLimit(MaxImportRequestBytes)]
    public async Task<IActionResult> DownloadNameCaseReview(IFormFile file, [FromForm] string? mode, CancellationToken cancellationToken)
    {
        mode ??= ImportModes.New;
        var uploadError = await CheckImportUploadAsync(file, mode, cancellationToken);
        if (uploadError != null)
        {
            return BadRequest(ApiResponse<object>.Fail(uploadError.Value.Message, new List<string> { uploadError.Value.Detail }));
        }

        using var stream = file.OpenReadStream();
        var result = await _studentImporter.BuildNameCaseReviewWorkbookAsync(stream, mode, cancellationToken);
        if (!result.Success || result.Data == null)
        {
            return BadRequest(result);
        }
        return File(result.Data, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Hoc_sinh_chuan_hoa_ho_ten.xlsx");
    }

    /// <summary>
    /// The checks every student import upload passes before its rows are read: a known mode, a non-empty .xlsx file of at
    /// most 5 MB whose content really is a workbook. Returns null when the upload is fine, otherwise the message to show.
    /// </summary>
    private static async Task<(SystemMessage Message, string Detail)?> CheckImportUploadAsync(IFormFile? file, string mode, CancellationToken cancellationToken)
    {
        if (!ImportModes.IsValid(mode))
        {
            return (SystemMessages.MSG01, "Vui lòng chọn chế độ nhập: Chỉ thêm mới hoặc Chỉ cập nhật.");
        }

        if (file == null || file.Length == 0)
        {
            return (SystemMessages.MSG49, "Excel file không có row dữ liệu hợp lệ nào.");
        }

        if (file.Length > MaxImportFileBytes)
        {
            return (SystemMessages.MSG41, ImportTexts.FileTooLarge);
        }

        var extension = Path.GetExtension(file.FileName);
        if (!string.Equals(extension, ".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            return (SystemMessages.MSG41, "Chỉ hỗ trợ Excel file định dạng .xlsx.");
        }

        using var stream = file.OpenReadStream();
        var fileError = await Core.Common.UploadValidationHelper.ValidateFileStreamAsync(
            stream,
            file.FileName,
            new[] { ".xlsx" },
            MaxImportFileBytes,
            file.Length,
            cancellationToken);
        if (fileError != null)
        {
            return (SystemMessages.MSG41, fileError);
        }
        return null;
    }

    [HttpPost("import/confirm")]
    [Authorize(Roles = "OfficeStaff")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    [ProducesResponseType(typeof(ApiResponse<ImportStudentsResultDto>), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ApiResponse<ImportStudentsResultDto>), StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> ConfirmImport([FromBody] ImportStudentsConfirmDto request, CancellationToken cancellationToken)
    {
        var result = await _studentImporter.ImportStudentsAsync(request, User.GetUserId(), cancellationToken);
        return result.Success ? Ok(result) : BadRequest(result);
    }

    #region UC-11 Link or Unlink Guardian to Student (SSAWP-152)

    /// <summary>Guardian records by name, email, identity card number or phone, for linking (UC-11 step 2).</summary>
    [HttpGet("guardian-records")]
    [Authorize(Roles = "OfficeStaff")]
    public async Task<IActionResult> SearchGuardianRecords([FromQuery] string? search, CancellationToken cancellationToken)
        => ToActionResult(await _studentService.SearchGuardianRecordsAsync(search, cancellationToken));

    /// <summary>Links an existing guardian record or a new one (reused on an exact identity card / email match).</summary>
    [HttpPost("{id:int}/guardians")]
    [Authorize(Roles = "OfficeStaff")]
    public async Task<IActionResult> LinkGuardian(int id, [FromBody] LinkGuardianRequestDto request, CancellationToken cancellationToken)
        => ToActionResult(await _studentService.LinkGuardianAsync(id, request, User.GetUserId(), cancellationToken));

    /// <summary>Changes the relationship type or the primary contact of a link.</summary>
    [HttpPut("{id:int}/guardians/{guardianId:int}")]
    [Authorize(Roles = "OfficeStaff")]
    public async Task<IActionResult> UpdateGuardianLink(int id, int guardianId, [FromBody] UpdateGuardianLinkRequestDto request, CancellationToken cancellationToken)
        => ToActionResult(await _studentService.UpdateGuardianLinkAsync(id, guardianId, request, User.GetUserId(), cancellationToken));

    /// <summary>Removes a link (A1); the guardian record stays. The primary guardian of an active student cannot be removed (E1).</summary>
    [HttpDelete("{id:int}/guardians/{guardianId:int}")]
    [Authorize(Roles = "OfficeStaff")]
    public async Task<IActionResult> UnlinkGuardian(int id, int guardianId, CancellationToken cancellationToken)
        => ToActionResult(await _studentService.UnlinkGuardianAsync(id, guardianId, User.GetUserId(), cancellationToken));

    /// <summary>Updates a guardian record's contact details (UC-12).</summary>
    [HttpPut("guardians/{guardianId:int}")]
    [Authorize(Roles = "OfficeStaff")]
    public async Task<IActionResult> UpdateGuardianContact(int guardianId, [FromBody] UpdateGuardianContactDto request, CancellationToken cancellationToken)
        => ToActionResult(await _studentService.UpdateGuardianContactAsync(guardianId, request, User.GetUserId(), cancellationToken));

    /// <summary>Aggregated student history timeline (GAP-02, UC-13).</summary>
    [HttpGet("{id:int}/history")]
    [Authorize(Roles = "Parent,Teacher,OfficeStaff,SchoolBoard")]
    public async Task<IActionResult> GetStudentHistory(int id, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        var roles = User.GetRoles();
        var userRole = roles.Contains(Core.Enums.UserRoles.OfficeStaff) ? nameof(Core.Enums.UserRoles.OfficeStaff)
            : roles.Contains(Core.Enums.UserRoles.SchoolBoard) ? nameof(Core.Enums.UserRoles.SchoolBoard)
            : roles.Contains(Core.Enums.UserRoles.Teacher) ? nameof(Core.Enums.UserRoles.Teacher)
            : roles.Contains(Core.Enums.UserRoles.Parent) ? nameof(Core.Enums.UserRoles.Parent)
            : User.Claims.FirstOrDefault(c => c.Type == ClaimTypes.Role)?.Value;

        var result = await _studentService.GetStudentHistoryAsync(id, userId, userRole, cancellationToken);
        if (!result.Success)
        {
            if (result.Code == SystemMessages.MSG10.Code)
            {
                return StatusCode(StatusCodes.Status403Forbidden, result);
            }
            return NotFound(result);
        }

        return Ok(result);
    }

    #endregion

    // Import workflow: planned redesign, see docs/import-workflow-redesign.md. Do not change the import flow, its
    // validation messages or its result model unless the team agreed on the task; keep the rules listed there.
    /// <summary>The rows of the preview as a workbook with every message marked, to fix and import again (all or nothing, OVR-13); nothing is stored.</summary>
    [HttpPost("import/invalid-rows")]
    [Authorize(Roles = "OfficeStaff")]
    public IActionResult DownloadInvalidRows([FromBody] List<ImportStudentRowDto> rows)
    {
        if (rows == null || rows.Count == 0)
        {
            return BadRequest(ApiResponse<object>.Fail(SystemMessages.MSG01, new List<string> { "Không có row nào để tải về." }));
        }
        if (rows.Count > 5000)
        {
            return BadRequest(ApiResponse<object>.Fail(SystemMessages.MSG01, new List<string> { "Tối đa 5.000 rows mỗi lần tải." }));
        }
        return File(_studentImporter.BuildInvalidRowsWorkbook(rows),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Hoc_sinh_dong_loi.xlsx");
    }

    [HttpGet("import/template")]
    [Authorize(Roles = "OfficeStaff")]
    [ProducesResponseType(typeof(FileResult), StatusCodes.Status200OK)]
    public async Task<IActionResult> DownloadTemplate(CancellationToken cancellationToken)
    {
        var bytes = await _studentImporter.GenerateExcelTemplateAsync(cancellationToken);
        return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Mau_Danh_Sach_Hoc_Sinh_SAWP.xlsx");
    }

    #endregion
}
