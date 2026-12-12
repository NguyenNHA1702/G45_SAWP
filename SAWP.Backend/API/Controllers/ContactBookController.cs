using API.Extensions;
using Core.Common;
using Core.Constants;
using Core.DTOs;
using Core.DTOs.ContactBook;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Services.Interfaces;

namespace API.Controllers;

[ApiController]
[Route("api/contact-book")]
[Authorize]
public class ContactBookController : BaseApiController
{
    private readonly IEContactBookService _contactBookService;

    public ContactBookController(IEContactBookService contactBookService)
    {
        _contactBookService = contactBookService;
    }

    #region 1. Bảng tin lớp học (UC-61 & UC-62)

    /// <summary>
    /// Lấy danh sách bài đăng bảng tin lớp học
    /// </summary>
    [HttpGet("classes/{classId}/posts")]
    [Authorize(Roles = "Teacher,Parent,OfficeStaff,SchoolBoard")]
    public async Task<IActionResult> GetClassPosts(int classId, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        if (!userId.HasValue) return Unauthorized();

        var result = await _contactBookService.GetClassPostsAsync(userId.Value, classId, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>
    /// Uploads an attachment (image or document) for a class feed post (UC-61, BR-50). Teachers only: only the
    /// homeroom Teacher posts to the class feed, and Office Staff read the contact book without changing it
    /// (OVR-44, BR-57), so an Office Staff upload would attach to nothing.
    /// </summary>
    [HttpPost("upload-attachment")]
    [Authorize(Roles = "Teacher")]
    public async Task<IActionResult> UploadAttachment(
        IFormFile file,
        [FromServices] Infrastructure.ExternalServices.IFileStorageService fileStorageService,
        CancellationToken cancellationToken)
    {
        if (file == null || file.Length == 0)
        {
            return BadRequest(ApiResponse<ContactAttachmentUploadResultDto>.Fail(SystemMessages.MSG01));
        }

        var allowedExtensions = new[] { ".jpg", ".jpeg", ".png", ".pdf", ".doc", ".docx", ".xls", ".xlsx" };
        using var stream = file.OpenReadStream();
        var validationError = await UploadValidationHelper.ValidateFileStreamAsync(
            stream,
            file.FileName,
            allowedExtensions,
            5 * 1024 * 1024,
            file.Length,
            cancellationToken);
        if (validationError != null)
        {
            return BadRequest(ApiResponse<ContactAttachmentUploadResultDto>.Fail(
                SystemMessages.MSG41,
                new List<string> { validationError }));
        }

        var sanitizedFileName = UploadValidationHelper.SanitizeFileName(file.FileName);
        var ext = Path.GetExtension(sanitizedFileName).ToLowerInvariant();
        var isImg = ext is ".jpg" or ".jpeg" or ".png";

        var relativePath = await fileStorageService.SaveFileAsync(stream, sanitizedFileName, "contact-book", cancellationToken);
        var normalizedPath = relativePath.Replace('\\', '/');
        var fileUrl = $"/api/contact-book/attachment-file?path={Uri.EscapeDataString(normalizedPath)}";

        return Ok(ApiResponse<ContactAttachmentUploadResultDto>.Ok(new ContactAttachmentUploadResultDto
        {
            Url = fileUrl,
            FileName = sanitizedFileName,
            FileType = isImg ? "Image" : "Document",
            FileSize = file.Length,
            SavedPath = normalizedPath
        }, SystemMessages.MSG08));
    }

    /// <summary>
    /// Tải / Xem tệp đính kèm bảng tin lớp
    /// </summary>
    [HttpGet("attachment-file")]
    [Authorize(Roles = "Teacher,Parent,OfficeStaff,SchoolBoard")]
    public async Task<IActionResult> GetAttachmentFile(
        [FromQuery] string path,
        [FromServices] Infrastructure.ExternalServices.IFileStorageService fileStorageService,
        CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        if (!userId.HasValue)
        {
            return Unauthorized();
        }

        if (string.IsNullOrWhiteSpace(path))
        {
            return BadRequest();
        }

        var decoded = Uri.UnescapeDataString(path).Replace('\\', '/').Trim();
        if (decoded.Contains("..", StringComparison.Ordinal)
            || decoded.Contains(':', StringComparison.Ordinal)
            || Path.IsPathRooted(decoded))
        {
            return Forbid();
        }

        var cleanPath = decoded.TrimStart('/');
        if (!cleanPath.StartsWith("contact-book/", StringComparison.OrdinalIgnoreCase))
        {
            return Forbid();
        }

        // BUG-08: Verify caller belongs to the class owning this attachment (or is privileged staff)
        var canAccess = await _contactBookService.CanAccessAttachmentAsync(userId.Value, cleanPath, cancellationToken);
        if (!canAccess)
        {
            return Forbid();
        }

        var stream = await fileStorageService.GetFileAsync(cleanPath, cancellationToken);
        if (stream == null)
        {
            return NotFound("Không tìm thấy tệp đính kèm.");
        }

        var ext = Path.GetExtension(cleanPath).ToLowerInvariant();
        var contentType = ext switch
        {
            ".pdf" => "application/pdf",
            ".png" => "image/png",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".webp" => "image/webp",
            ".doc" => "application/msword",
            ".docx" => "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            ".xls" => "application/vnd.ms-excel",
            ".xlsx" => "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            _ => "application/octet-stream"
        };

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return File(stream, contentType, Path.GetFileName(cleanPath));
    }

    /// <summary>
    /// GVCN đăng bài viết mới lên bảng tin lớp (UC-61)
    /// </summary>
    [HttpPost("posts")]
    [Authorize(Roles = "Teacher")]
    public async Task<IActionResult> CreateClassPost([FromBody] CreateClassPostDto request, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        if (!userId.HasValue) return Unauthorized();

        var result = await _contactBookService.CreateClassPostAsync(userId.Value, request, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>
    /// GVCN chỉnh sửa bài viết trên bảng tin lớp
    /// </summary>
    [HttpPut("posts/{postId}")]
    [Authorize(Roles = "Teacher")]
    public async Task<IActionResult> UpdateClassPost(int postId, [FromBody] UpdateClassPostDto request, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        if (!userId.HasValue) return Unauthorized();

        var result = await _contactBookService.UpdateClassPostAsync(userId.Value, postId, request, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>
    /// Ghim hoặc gỡ ghim bài viết lớp học
    /// </summary>
    [HttpPost("posts/{postId}/pin")]
    [Authorize(Roles = "Teacher")]
    public async Task<IActionResult> TogglePinPost(int postId, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        if (!userId.HasValue) return Unauthorized();

        var result = await _contactBookService.TogglePinPostAsync(userId.Value, postId, cancellationToken);
        return ToActionResult(result);
    }

    [HttpPatch("posts/{postId}/comments-lock")]
    [Authorize(Roles = "Teacher")]
    public async Task<IActionResult> ToggleCommentsLock(int postId, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        if (!userId.HasValue) return Unauthorized();

        var result = await _contactBookService.ToggleCommentsLockAsync(userId.Value, postId, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>
    /// Xóa bài viết lớp học
    /// </summary>
    [HttpDelete("posts/{postId}")]
    [Authorize(Roles = "Teacher")]
    public async Task<IActionResult> DeleteClassPost(int postId, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        if (!userId.HasValue) return Unauthorized();

        var result = await _contactBookService.DeleteClassPostAsync(userId.Value, postId, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>
    /// Thêm bình luận tương tác vào bài viết lớp (UC-62)
    /// </summary>
    [HttpPost("posts/{postId}/comments")]
    [Authorize(Roles = "Teacher,Parent")]
    public async Task<IActionResult> AddComment(int postId, [FromBody] CreatePostCommentDto request, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        if (!userId.HasValue) return Unauthorized();

        var result = await _contactBookService.AddCommentAsync(userId.Value, postId, request, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>
    /// Xóa bình luận bài viết
    /// </summary>
    [HttpDelete("comments/{commentId}")]
    [Authorize(Roles = "Teacher,Parent")]
    public async Task<IActionResult> DeleteComment(int commentId, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        if (!userId.HasValue) return Unauthorized();

        var result = await _contactBookService.DeleteCommentAsync(userId.Value, commentId, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>
    /// Thả cảm xúc / like bài viết
    /// </summary>
    [HttpPost("posts/{postId}/reactions")]
    [Authorize(Roles = "Teacher,Parent")]
    public async Task<IActionResult> ToggleReaction(int postId, [FromBody] ToggleReactionDto request, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        if (!userId.HasValue) return Unauthorized();

        var result = await _contactBookService.ToggleReactionAsync(userId.Value, postId, request.ReactionType, cancellationToken);
        return ToActionResult(result);
    }

    #endregion

    #region 2. Sổ nhận xét học sinh & Ký nhận điện tử (UC-63 & UC-64)

    /// <summary>
    /// GVCN lấy danh sách phiếu nhận xét của cả lớp theo tuần (UC-63)
    /// </summary>
    [HttpGet("classes/{classId}/evaluations/roster")]
    [Authorize(Roles = "Teacher,OfficeStaff,SchoolBoard")]
    public async Task<IActionResult> GetClassEvaluationsRoster(int classId, [FromQuery] int weekNumber = 1, CancellationToken cancellationToken = default)
    {
        var userId = User.GetUserId();
        if (!userId.HasValue) return Unauthorized();

        var result = await _contactBookService.GetClassEvaluationsRosterAsync(userId.Value, classId, weekNumber, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>
    /// Lấy lịch sử phiếu nhận xét của một học sinh cụ thể (UC-64)
    /// </summary>
    [HttpGet("students/{studentId}/evaluations")]
    [Authorize(Roles = "Teacher,Parent,OfficeStaff,SchoolBoard")]
    public async Task<IActionResult> GetStudentEvaluations(int studentId, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        if (!userId.HasValue) return Unauthorized();

        var result = await _contactBookService.GetStudentEvaluationsAsync(userId.Value, studentId, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>
    /// GVCN lưu hoặc cập nhật phiếu nhận xét rèn luyện nề nếp tuần (UC-63)
    /// </summary>
    [HttpPost("evaluations")]
    [Authorize(Roles = "Teacher")]
    public async Task<IActionResult> CreateOrUpdateEvaluation([FromBody] CreateStudentEvaluationDto request, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        if (!userId.HasValue) return Unauthorized();

        var result = await _contactBookService.CreateOrUpdateEvaluationAsync(userId.Value, request, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>
    /// Phụ huynh ký nhận "Đã đọc" và gửi phản hồi 2 chiều cho GVCN (UC-64)
    /// </summary>
    [HttpPost("evaluations/{id}/acknowledge")]
    [Authorize(Roles = "Parent")]
    public async Task<IActionResult> AcknowledgeEvaluation(int id, [FromBody] AcknowledgeEvaluationDto request, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        if (!userId.HasValue) return Unauthorized();

        var result = await _contactBookService.AcknowledgeEvaluationAsync(userId.Value, id, request, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>
    /// GVCN chốt phiếu nhận xét của học sinh (khóa không cho chỉnh sửa)
    /// </summary>
    [HttpPost("evaluations/{id}/finalize")]
    [Authorize(Roles = "Teacher")]
    public async Task<IActionResult> FinalizeEvaluation(int id, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        if (!userId.HasValue) return Unauthorized();

        var result = await _contactBookService.FinalizeEvaluationAsync(userId.Value, id, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>
    /// GVCN mở khóa phiếu nhận xét (khi đã hết tuần hoặc đã chốt nhưng cần chỉnh sửa sai sót)
    /// </summary>
    [HttpPost("evaluations/{id}/unlock")]
    [Authorize(Roles = "Teacher")]
    public async Task<IActionResult> UnlockEvaluation(int id, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        if (!userId.HasValue) return Unauthorized();

        var result = await _contactBookService.UnlockEvaluationAsync(userId.Value, id, cancellationToken);
        return ToActionResult(result);
    }

    /// <summary>
    /// GVCN chốt toàn bộ phiếu nhận xét của lớp trong tuần
    /// </summary>
    [HttpPost("classes/{classId}/evaluations/finalize-week")]
    [Authorize(Roles = "Teacher")]
    public async Task<IActionResult> FinalizeWeekEvaluations(int classId, [FromQuery] int weekNumber, CancellationToken cancellationToken)
    {
        var userId = User.GetUserId();
        if (!userId.HasValue) return Unauthorized();

        var result = await _contactBookService.FinalizeWeekEvaluationsAsync(userId.Value, classId, weekNumber, cancellationToken);
        return ToActionResult(result);
    }

    #endregion
}
