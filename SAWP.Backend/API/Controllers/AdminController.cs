using API.Extensions;
using Core.Constants;
using Core.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Services.Interfaces;

namespace API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class AdminController : BaseApiController
{
    private readonly IAdminService _adminService;
    private readonly IStaffImporter _staffImporter;

    public AdminController(IAdminService adminService, IStaffImporter staffImporter)
    {
        _adminService = adminService;
        _staffImporter = staffImporter;
    }

    [HttpGet("users")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetUsers(
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? role = null,
        [FromQuery] bool? isActive = null,
        [FromQuery] string? search = null,
        [FromQuery] string? status = null,
        CancellationToken ct = default)
    {
        var result = await _adminService.GetUsersPagedAsync(pageIndex, pageSize, role, isActive, search, ct, status);
        return ToActionResult(result);
    }

    [HttpGet("staff")]
    [Authorize(Roles = "Admin,SchoolBoard")]
    public async Task<IActionResult> GetStaff(
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 20,
        [FromQuery] string? role = null,
        [FromQuery] bool? isActive = null,
        [FromQuery] string? search = null,
        [FromQuery] string? status = null,
        CancellationToken ct = default)
    {
        var result = await _adminService.GetStaffPagedAsync(pageIndex, pageSize, role, isActive, search, ct, status);
        return ToActionResult(result);
    }

    [HttpGet("roles")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetRoles(CancellationToken ct = default)
    {
        var result = await _adminService.GetRolesAsync(ct);
        return ToActionResult(result);
    }

    [HttpPost("users")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> CreateUser([FromBody] CreateUserRequestDto request, CancellationToken ct = default)
    {
        var userId = User.GetUserId();
        if (!userId.HasValue) return Unauthorized();
        var result = await _adminService.CreateUserAsync(userId.Value, request, ct);
        return ToActionResult(result);
    }

    [HttpPut("users/{id}/roles")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateUserRoles(int id, [FromBody] UpdateUserRolesRequestDto request, CancellationToken ct = default)
    {
        var userId = User.GetUserId();
        if (!userId.HasValue) return Unauthorized();
        var result = await _adminService.UpdateUserRolesAsync(userId.Value, id, request, ct);
        return ToActionResult(result);
    }

    [HttpPatch("users/{id}/status")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateUserStatus(int id, [FromBody] UpdateUserStatusRequestDto request, CancellationToken ct = default)
    {
        var userId = User.GetUserId();
        if (!userId.HasValue) return Unauthorized();
        var result = await _adminService.UpdateUserStatusAsync(userId.Value, id, request.IsActive, ct);
        return ToActionResult(result);
    }

    [HttpDelete("users/{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteUser(int id, CancellationToken ct = default)
    {
        var userId = User.GetUserId();
        if (!userId.HasValue) return Unauthorized();
        var result = await _adminService.DeleteUserAsync(userId.Value, id, ct);
        return ToActionResult(result);
    }

    [HttpPost("users/{id:int}/resend-activation")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> ResendActivationLink(int id, CancellationToken ct = default)
    {
        var userId = User.GetUserId();
        if (!userId.HasValue) return Unauthorized();
        var result = await _adminService.ResendActivationLinkAsync(userId.Value, id, ct);
        return ToActionResult(result);
    }

    [HttpPost("users/{id:int}/change-email")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> ChangeUserEmail(int id, [FromBody] AdminChangeEmailRequestDto request, CancellationToken ct = default)
    {
        var userId = User.GetUserId();
        if (!userId.HasValue) return Unauthorized();
        var result = await _adminService.ChangeUserEmailAsync(userId.Value, id, request.NewEmail, ct);
        return ToActionResult(result);
    }

    [HttpPost("users/{id}/reset-password")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> ResetUserPassword(int id, [FromBody] ResetUserPasswordRequestDto request, CancellationToken ct = default)
    {
        var userId = User.GetUserId();
        if (!userId.HasValue) return Unauthorized();
        var result = await _adminService.ResetUserPasswordAsync(userId.Value, id, request.NewPassword, ct);
        return ToActionResult(result);
    }

    // Import workflow: planned redesign, see docs/import-workflow-redesign.md. Do not change the import flow, its
    // validation messages or its result model unless the team agreed on the task; keep the rules listed there.
    /// <summary>Staff import template (design C): 7 columns (no username, OVR-09) and a sheet listing the accepted role labels.</summary>
    [HttpGet("staff/import/template")]
    [Authorize(Roles = "Admin")]
    public IActionResult DownloadStaffImportTemplate()
        => File(_staffImporter.GenerateTemplate(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Mau_Nhan_Su_SAWP.xlsx");

    /// <summary>Reads and checks every row of the staff file; writes nothing.</summary>
    [HttpPost("staff/import/preview")]
    [Authorize(Roles = "Admin")]
    [RequestSizeLimit(10 * 1024 * 1024)]
    public async Task<IActionResult> PreviewStaffImport(IFormFile file, CancellationToken ct = default)
    {
        if (file == null || file.Length == 0 || !file.FileName.EndsWith(".xlsx", StringComparison.OrdinalIgnoreCase))
        {
            return BadRequest(ApiResponse<int>.Fail(SystemMessages.MSG41));
        }

        await using var stream = file.OpenReadStream();
        var result = await _staffImporter.PreviewAsync(stream, ct);
        return ToActionResult(result);
    }

    /// <summary>Checks every row again and creates the valid accounts (Disabled unless EnableNow, OVR-07).</summary>
    [HttpPost("staff/import/confirm")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> ConfirmStaffImport([FromBody] StaffImportConfirmDto request, CancellationToken ct = default)
    {
        var result = await _staffImporter.ImportAsync(request, User.GetUserId(), ct);
        return ToActionResult(result);
    }

    /// <summary>The refused rows as a workbook to fix and import again (design B); nothing is stored.</summary>
    [HttpPost("staff/import/invalid-rows")]
    [Authorize(Roles = "Admin")]
    public IActionResult DownloadStaffInvalidRows([FromBody] List<StaffImportRowDto> rows)
    {
        if (rows == null || rows.Count == 0)
        {
            return BadRequest(ApiResponse<object>.Fail(SystemMessages.MSG01, new List<string> { "Không có dòng lỗi nào để tải về." }));
        }
        return File(_staffImporter.BuildInvalidRowsWorkbook(rows),
            "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "Nhan_su_dong_loi.xlsx");
    }

    [HttpGet("calendar")]
    [Authorize(Roles = "Admin,OfficeStaff,Parent,Teacher,ServiceStaff,SchoolBoard")]
    public async Task<IActionResult> GetCalendarDays([FromQuery] int? schoolYearId = null, [FromQuery] string? month = null, CancellationToken ct = default)
    {
        var result = await _adminService.GetCalendarDaysAsync(schoolYearId, month, ct);
        return ToActionResult(result);
    }

    [HttpPut("calendar/day")]
    [Authorize(Roles = "Admin,OfficeStaff")]
    public async Task<IActionResult> UpsertCalendarDay([FromBody] UpdateCalendarDayDto request, CancellationToken ct = default)
    {
        var userId = User.GetUserId();
        if (!userId.HasValue) return Unauthorized();
        var result = await _adminService.UpsertCalendarDayAsync(userId.Value, request, ct);
        return ToActionResult(result);
    }

    [HttpPut("calendar/range")]
    [Authorize(Roles = "Admin,OfficeStaff")]
    public async Task<IActionResult> UpsertCalendarRange([FromBody] UpdateCalendarRangeDto request, CancellationToken ct = default)
    {
        var userId = User.GetUserId();
        if (!userId.HasValue) return Unauthorized();
        var result = await _adminService.UpsertCalendarRangeAsync(userId.Value, request, ct);
        return ToActionResult(result);
    }

    [HttpGet("lunch-cutoff")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetLunchServiceDays([FromQuery] string? month = null, CancellationToken ct = default)
    {
        var result = await _adminService.GetLunchServiceDaysAsync(month, ct);
        return ToActionResult(result);
    }

    [HttpPut("lunch-cutoff")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpsertLunchCutoff([FromBody] UpdateLunchCutoffDto request, CancellationToken ct = default)
    {
        var userId = User.GetUserId();
        if (!userId.HasValue) return Unauthorized();
        var result = await _adminService.UpsertLunchCutoffAsync(userId.Value, request, ct);
        return ToActionResult(result);
    }

    [HttpPut("lunch-cutoff/range")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpsertLunchCutoffRange([FromBody] UpdateLunchCutoffRangeDto request, CancellationToken ct = default)
    {
        var userId = User.GetUserId();
        if (!userId.HasValue) return Unauthorized();
        var result = await _adminService.UpsertLunchCutoffRangeAsync(userId.Value, request, ct);
        return ToActionResult(result);
    }

    // ---- UC-54: Phân quyền chi tiết theo vai trò ----

    [HttpGet("permissions")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetPermissionsMatrix(CancellationToken ct = default)
    {
        var result = await _adminService.GetRolePermissionsMatrixAsync(ct);
        return ToActionResult(result);
    }

    [HttpPut("roles/{roleId:int}/permissions")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateRolePermissions(int roleId, [FromBody] UpdateRolePermissionsDto request, CancellationToken ct = default)
    {
        var userId = User.GetUserId();
        if (!userId.HasValue) return Unauthorized();
        var result = await _adminService.UpdateRolePermissionsAsync(userId.Value, roleId, request, ct);
        return ToActionResult(result);
    }

    // ---- UC-55: Liên kết thủ công User <-> StaffProfile / Guardian ----

    [HttpGet("users/{id:int}/profile-links")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetUserProfileLinks(int id, [FromQuery] string? search = null, CancellationToken ct = default)
    {
        var result = await _adminService.GetUserProfileLinksAsync(id, search, ct);
        return ToActionResult(result);
    }

    [HttpPut("users/{id:int}/profile-link")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateUserProfileLink(int id, [FromBody] UpdateUserProfileLinkDto request, CancellationToken ct = default)
    {
        var userId = User.GetUserId();
        if (!userId.HasValue) return Unauthorized();
        var result = await _adminService.UpdateUserProfileLinkAsync(userId.Value, id, request, ct);
        return ToActionResult(result);
    }

    // ---- UC-56: Danh mục tham chiếu hệ thống ----

    [HttpGet("reference-items")]
    [Authorize(Roles = "Admin,OfficeStaff,Teacher,ServiceStaff,SchoolBoard,Parent")]
    public async Task<IActionResult> GetReferenceItems([FromQuery] string? category = null, [FromQuery] bool activeOnly = false, CancellationToken ct = default)
    {
        var result = await _adminService.GetReferenceItemsAsync(category, activeOnly, ct);
        return ToActionResult(result);
    }

    [HttpPost("reference-items")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> CreateReferenceItem([FromBody] UpsertReferenceItemDto request, CancellationToken ct = default)
    {
        var userId = User.GetUserId();
        if (!userId.HasValue) return Unauthorized();
        var result = await _adminService.UpsertReferenceItemAsync(userId.Value, null, request, ct);
        return ToActionResult(result);
    }

    [HttpPut("reference-items/{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateReferenceItem(int id, [FromBody] UpsertReferenceItemDto request, CancellationToken ct = default)
    {
        var userId = User.GetUserId();
        if (!userId.HasValue) return Unauthorized();
        var result = await _adminService.UpsertReferenceItemAsync(userId.Value, id, request, ct);
        return ToActionResult(result);
    }

    // ---- UC-57: Mẫu thông báo hệ thống ----

    [HttpGet("notification-templates")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> GetNotificationTemplates(CancellationToken ct = default)
    {
        var result = await _adminService.GetNotificationTemplatesAsync(ct);
        return ToActionResult(result);
    }

    [HttpPut("notification-templates/{id:int}")]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> UpdateNotificationTemplate(int id, [FromBody] UpdateNotificationTemplateDto request, CancellationToken ct = default)
    {
        var userId = User.GetUserId();
        if (!userId.HasValue) return Unauthorized();
        var result = await _adminService.UpdateNotificationTemplateAsync(userId.Value, id, request, ct);
        return ToActionResult(result);
    }
}
