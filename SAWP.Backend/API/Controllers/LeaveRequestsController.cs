using API.Extensions;
using Core.DTOs;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Services.Interfaces;

namespace API.Controllers;

[ApiController]
[Route("api/[controller]")]
[Authorize]
public class LeaveRequestsController : BaseApiController
{
    private readonly ILeaveRequestService _leaveRequestService;

    public LeaveRequestsController(ILeaveRequestService leaveRequestService)
    {
        _leaveRequestService = leaveRequestService;
    }

    /// <summary>
    /// Phụ huynh nộp đơn xin nghỉ học cho con
    /// </summary>
    [HttpPost]
    [Authorize(Roles = "Parent")]
    public async Task<IActionResult> SubmitLeaveRequest([FromBody] CreateLeaveRequestDto request, CancellationToken cancellationToken)
    {
        var userId = User.GetRequiredUserId();
        var result = await _leaveRequestService.SubmitLeaveRequestAsync(userId, request, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>
    /// Phụ huynh xem danh sách đơn xin nghỉ của con (phân trang)
    /// </summary>
    [HttpGet("my/paged")]
    [Authorize(Roles = "Parent")]
    public async Task<IActionResult> GetMyLeaveRequestsPaged(
        [FromQuery] int? studentId,
        [FromQuery] string? status,
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var userId = User.GetRequiredUserId();
        var result = await _leaveRequestService.GetMyLeaveRequestsPagedAsync(userId, studentId, status, pageIndex, pageSize, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>
    /// GVCN / BGH xem danh sách đơn xin nghỉ học của lớp (phân trang + thống kê)
    /// </summary>
    [HttpGet("class/paged")]
    [Authorize(Roles = "Teacher,SchoolBoard")]
    public async Task<IActionResult> GetClassLeaveRequestsPaged(
        [FromQuery] int? classId,
        [FromQuery] string? status,
        [FromQuery] DateTime? date,
        [FromQuery] string? search,
        [FromQuery] int pageIndex = 1,
        [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default)
    {
        var userId = User.GetRequiredUserId();
        var result = await _leaveRequestService.GetClassLeaveRequestsPagedAsync(userId, classId, status, date, search, pageIndex, pageSize, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>
    /// Xem chi tiết một đơn xin nghỉ
    /// </summary>
    [HttpGet("{id}")]
    public async Task<IActionResult> GetLeaveRequestDetails(int id, CancellationToken cancellationToken)
    {
        var userId = User.GetRequiredUserId();
        var roles = User.GetRoles();
        var result = await _leaveRequestService.GetLeaveRequestDetailsAsync(id, userId, roles, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>
    /// GVCN / BGH duyệt (Approve), từ chối (Reject), chuyển cấp hoặc yêu cầu bổ sung đơn xin nghỉ kèm đồng bộ bán trú & điểm danh
    /// </summary>
    [HttpPut("{id}/review")]
    [Authorize(Roles = "Teacher,SchoolBoard")]
    public async Task<IActionResult> ReviewLeaveRequest(int id, [FromBody] ReviewLeaveRequestDto review, CancellationToken cancellationToken)
    {
        var userId = User.GetRequiredUserId();
        var roles = User.GetRoles();
        var result = await _leaveRequestService.ReviewLeaveRequestAsync(id, userId, review, roles, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>
    /// Phụ huynh chỉnh sửa và gửi lại đơn khi ở trạng thái Chờ duyệt hoặc Yêu cầu bổ sung thông tin
    /// </summary>
    [HttpPut("{id}")]
    [Authorize(Roles = "Parent")]
    public async Task<IActionResult> UpdateLeaveRequest(int id, [FromBody] UpdateLeaveRequestDto request, CancellationToken cancellationToken)
    {
        var userId = User.GetRequiredUserId();
        var result = await _leaveRequestService.UpdateLeaveRequestAsync(id, userId, request, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>
    /// Phụ huynh hủy đơn khi còn ở trạng thái Chờ duyệt hoặc Yêu cầu bổ sung thông tin
    /// </summary>
    [HttpPost("{id}/cancel")]
    [Authorize(Roles = "Parent")]
    public async Task<IActionResult> CancelLeaveRequest(int id, CancellationToken cancellationToken)
    {
        var userId = User.GetRequiredUserId();
        var result = await _leaveRequestService.CancelLeaveRequestAsync(id, userId, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>
    /// Phụ huynh thu hồi đơn đã duyệt đối với các ngày chưa qua giờ chốt
    /// </summary>
    [HttpPost("{id}/withdraw")]
    [Authorize(Roles = "Parent")]
    public async Task<IActionResult> WithdrawLeaveRequest(int id, [FromBody] WithdrawLeaveRequestDto? request, CancellationToken cancellationToken)
    {
        var userId = User.GetRequiredUserId();
        var result = await _leaveRequestService.WithdrawLeaveRequestAsync(id, userId, request?.Reason, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>
    /// Phụ huynh tải lên tệp đính kèm (giấy khám bệnh, minh chứng)
    /// </summary>
    [HttpPost("upload-attachment")]
    [Authorize(Roles = "Parent")]
    public async Task<IActionResult> UploadAttachment(IFormFile file, CancellationToken cancellationToken)
    {
        if (file == null || file.Length == 0)
        {
            return BadRequest(ApiResponse<AttachmentUploadResultDto>.Fail("Vui lòng chọn tệp tin cần tải lên."));
        }

        using var stream = file.OpenReadStream();
        var result = await _leaveRequestService.UploadAttachmentAsync(stream, file.FileName, file.Length, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>
    /// Tải / Xem tệp đính kèm (bắt buộc đăng nhập và đúng phạm vi đơn)
    /// </summary>
    [HttpGet("attachment-file")]
    public async Task<IActionResult> GetAttachmentFile([FromQuery] string path, CancellationToken cancellationToken)
    {
        var userId = User.GetRequiredUserId();
        if (string.IsNullOrWhiteSpace(path))
        {
            return BadRequest();
        }

        var roles = User.GetRoles();
        var attachment = await _leaveRequestService.GetAttachmentAsync(path, userId, roles, cancellationToken);
        if (attachment == null)
        {
            return NotFound("Không tìm thấy tệp đính kèm hoặc bạn không có quyền xem.");
        }

        return File(attachment.Content, attachment.ContentType, attachment.FileName);
    }
}
