using Core.Common;
using Core.Configuration;
using Core.Enums;
using Core.Constants;
using Core.DTOs;
using Core.Entities;
using Core.Interfaces;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Services.Interfaces;

namespace Services.Implementations;

public class AdminService : IAdminService
{
    private static readonly string[] StaffRoleNames = { "Teacher", "OfficeStaff", "ServiceStaff", "SchoolBoard" };

    private readonly IUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly IAccountLinkService _accountLinks;
    private readonly SchoolOptions _options;

    public AdminService(IUnitOfWork unitOfWork, IAuditService auditService, IAccountLinkService accountLinks, IOptions<SchoolOptions>? options = null)
    {
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _accountLinks = accountLinks;
        _options = options?.Value ?? new SchoolOptions();
    }

    public async Task<ApiResponse<PaginatedResult<AdminUserDto>>> GetUsersPagedAsync(
        int pageIndex, int pageSize, string? role, bool? isActive, string? search, CancellationToken ct = default, string? status = null)
    {
        var page = Math.Max(1, pageIndex);
        var size = Math.Clamp(pageSize, 1, 100);

        var query = _unitOfWork.Repository<User>()
            .Query()
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(role))
        {
            var r = role.Trim().ToLower();
            query = query.Where(u => u.UserRoles.Any(ur => ur.Role.Name.ToLower() == r));
        }

        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<AccountStatus>(status.Trim(), ignoreCase: true, out var parsedStatus))
        {
            query = query.Where(u => u.Status == parsedStatus);
        }
        else if (isActive.HasValue)
        {
            query = isActive.Value
                ? query.Where(u => u.Status == AccountStatus.Active)
                : query.Where(u => u.Status != AccountStatus.Active);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var q = search.Trim().ToLower();
            query = query.Where(u =>
                u.Username.ToLower().Contains(q) ||
                u.FullName.ToLower().Contains(q) ||
                u.Email.ToLower().Contains(q) ||
                (u.PhoneNumber != null && u.PhoneNumber.Contains(q)));
        }

        var total = await query.CountAsync(ct);
        if (total == 0 || (page - 1) * size >= total)
        {
            return ApiResponse<PaginatedResult<AdminUserDto>>.Ok(
                new PaginatedResult<AdminUserDto>(new List<AdminUserDto>(), total, page, size));
        }

        // Two-step projection avoids sorting NVARCHAR(MAX) PasswordHash (eliminates 52MB memory grants)
        var pageIds = await query
            .OrderByDescending(u => u.CreatedAt)
            .ThenBy(u => u.Id)
            .Skip((page - 1) * size)
            .Take(size)
            .Select(u => u.Id)
            .ToListAsync(ct);

        var rows = await _unitOfWork.Repository<User>()
            .Query()
            .AsNoTracking()
            .Where(u => pageIds.Contains(u.Id))
            .Select(u => new AdminUserDto
            {
                Id = u.Id,
                Username = u.Username,
                Email = u.Email,
                FullName = u.FullName,
                PhoneNumber = u.PhoneNumber,
                IsActive = u.Status == AccountStatus.Active,
                Status = u.Status.ToString(),
                CanDelete = (u.Status == AccountStatus.PendingActivation || (u.Status == AccountStatus.Deactivated && string.IsNullOrEmpty(u.PasswordHash)))
                    && !u.UserRoles.Any(ur => ur.Role.Name == "Admin"),
                CreatedAt = u.CreatedAt,
                Roles = u.UserRoles.Select(ur => ur.Role.Name).ToList(),
                StaffCode = u.StaffProfile != null ? u.StaffProfile.StaffCode : null,
                Position = u.StaffProfile != null ? u.StaffProfile.Position : null,
                Department = u.StaffProfile != null ? u.StaffProfile.Department : null
            })
            .ToListAsync(ct);

        foreach (var row in rows)
        {
            row.CreatedAt = UtcDateTimeHelper.Normalize(row.CreatedAt);
        }

        var orderMap = pageIds
            .Select((id, idx) => new { id, idx })
            .ToDictionary(x => x.id, x => x.idx);

        var items = rows.OrderBy(r => orderMap[r.Id]).ToList();
        return ApiResponse<PaginatedResult<AdminUserDto>>.Ok(new PaginatedResult<AdminUserDto>(items, total, page, size));
    }

    public async Task<ApiResponse<PaginatedResult<AdminUserDto>>> GetStaffPagedAsync(
        int pageIndex, int pageSize, string? role, bool? isActive, string? search, CancellationToken ct = default, string? status = null)
    {
        var page = Math.Max(1, pageIndex);
        var size = Math.Clamp(pageSize, 1, 100);

        var query = _unitOfWork.Repository<User>()
            .Query()
            .AsNoTracking()
            .Where(u =>
                u.StaffProfile != null ||
                u.UserRoles.Any(ur => StaffRoleNames.Contains(ur.Role.Name) || ur.Role.Name == "Admin"));

        if (!string.IsNullOrWhiteSpace(role))
        {
            var r = role.Trim().ToLower();
            query = query.Where(u => u.UserRoles.Any(ur => ur.Role.Name.ToLower() == r));
        }

        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<AccountStatus>(status.Trim(), ignoreCase: true, out var parsedStatus))
        {
            query = query.Where(u => u.Status == parsedStatus);
        }
        else if (isActive.HasValue)
        {
            query = isActive.Value
                ? query.Where(u => u.Status == AccountStatus.Active)
                : query.Where(u => u.Status != AccountStatus.Active);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var q = search.Trim().ToLower();
            query = query.Where(u =>
                u.Username.ToLower().Contains(q) ||
                u.FullName.ToLower().Contains(q) ||
                u.Email.ToLower().Contains(q) ||
                (u.PhoneNumber != null && u.PhoneNumber.Contains(q)) ||
                (u.StaffProfile != null && (
                    u.StaffProfile.StaffCode.ToLower().Contains(q) ||
                    u.StaffProfile.Department.ToLower().Contains(q) ||
                    u.StaffProfile.Position.ToLower().Contains(q))));
        }

        var total = await query.CountAsync(ct);
        if (total == 0 || (page - 1) * size >= total)
        {
            return ApiResponse<PaginatedResult<AdminUserDto>>.Ok(
                new PaginatedResult<AdminUserDto>(new List<AdminUserDto>(), total, page, size));
        }

        var pageIds = await query
            .OrderBy(u => u.FullName)
            .ThenBy(u => u.Id)
            .Skip((page - 1) * size)
            .Take(size)
            .Select(u => u.Id)
            .ToListAsync(ct);

        var rows = await _unitOfWork.Repository<User>()
            .Query()
            .AsNoTracking()
            .Where(u => pageIds.Contains(u.Id))
            .Select(u => new AdminUserDto
            {
                Id = u.Id,
                Username = u.Username,
                Email = u.Email,
                FullName = u.FullName,
                PhoneNumber = u.PhoneNumber,
                IsActive = u.Status == AccountStatus.Active,
                Status = u.Status.ToString(),
                CanDelete = (u.Status == AccountStatus.PendingActivation || (u.Status == AccountStatus.Deactivated && string.IsNullOrEmpty(u.PasswordHash)))
                    && !u.UserRoles.Any(ur => ur.Role.Name == "Admin"),
                CreatedAt = u.CreatedAt,
                Roles = u.UserRoles.Select(ur => ur.Role.Name).ToList(),
                StaffCode = u.StaffProfile != null ? u.StaffProfile.StaffCode : null,
                Position = u.StaffProfile != null ? u.StaffProfile.Position : null,
                Department = u.StaffProfile != null ? u.StaffProfile.Department : null,
                HomeroomClassName = u.StaffProfile != null
                    ? u.StaffProfile.HomeroomClasses
                        .OrderByDescending(c => c.Id)
                        .Select(c => c.ClassName)
                        .FirstOrDefault()
                    : null
            })
            .ToListAsync(ct);

        foreach (var row in rows)
        {
            row.CreatedAt = UtcDateTimeHelper.Normalize(row.CreatedAt);
        }

        var orderMap = pageIds
            .Select((id, idx) => new { id, idx })
            .ToDictionary(x => x.id, x => x.idx);

        var items = rows.OrderBy(r => orderMap[r.Id]).ToList();
        return ApiResponse<PaginatedResult<AdminUserDto>>.Ok(new PaginatedResult<AdminUserDto>(items, total, page, size));
    }

    public async Task<ApiResponse<List<RoleOptionDto>>> GetRolesAsync(CancellationToken ct = default)
    {
        var roles = await _unitOfWork.Repository<Role>()
            .Query()
            .AsNoTracking()
            .OrderBy(r => r.Id)
            .Select(r => new RoleOptionDto
            {
                Id = r.Id,
                Name = r.Name,
                Description = r.Description
            })
            .ToListAsync(ct);

        return ApiResponse<List<RoleOptionDto>>.Ok(roles);
    }

    public async Task<ApiResponse<AdminUserDto>> CreateUserAsync(int adminUserId, CreateUserRequestDto request, CancellationToken ct = default)
    {
        var username = request.Username?.Trim() ?? string.Empty;
        var email = request.Email?.Trim() ?? string.Empty;
        var rawFullName = request.FullName?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(rawFullName))
        {
            return ApiResponse<AdminUserDto>.Fail(SystemMessages.MSG01, new List<string> { "Vui lòng nhập đầy đủ Tên đăng nhập, Email và Họ tên." });
        }

        var usernameErr = StudentValidationHelper.ValidateUsername(username);
        if (usernameErr != null)
        {
            return ApiResponse<AdminUserDto>.Fail(SystemMessages.MSG01, new List<string> { usernameErr });
        }

        var fullNameErr = StudentValidationHelper.ValidateFullName(rawFullName, "họ và tên");
        if (fullNameErr != null)
        {
            return ApiResponse<AdminUserDto>.Fail(SystemMessages.MSG01, new List<string> { fullNameErr });
        }
        var fullName = StudentValidationHelper.NormalizeWhitespace(rawFullName);

        if (!StudentValidationHelper.IsValidEmail(email))
        {
            return ApiResponse<AdminUserDto>.Fail(SystemMessages.MSG01, new List<string> { "Email không hợp lệ." });
        }

        if (!string.IsNullOrWhiteSpace(request.PhoneNumber) && !StudentValidationHelper.IsValidPhone(request.PhoneNumber))
        {
            return ApiResponse<AdminUserDto>.Fail(SystemMessages.MSG01, new List<string> { "Số điện thoại không hợp lệ (cần gồm 10 chữ số và bắt đầu bằng số 0)." });
        }

        if (StudentValidationHelper.ContainsHtmlTags(request.StaffCode)
            || StudentValidationHelper.ContainsHtmlTags(request.Position)
            || StudentValidationHelper.ContainsHtmlTags(request.Department))
        {
            return ApiResponse<AdminUserDto>.Fail(SystemMessages.MSG01, new List<string> { "Thông tin nhân sự không được chứa thẻ HTML." });
        }

        // pub:UC-53 step 3: the Administrator selects one initial role
        var requestedRoleNames = (request.Roles ?? new List<string>())
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Select(r => r.Trim().ToLower()).Distinct().ToList();
        if (requestedRoleNames.Count != 1)
        {
            return ApiResponse<AdminUserDto>.Fail(SystemMessages.MSG01, new List<string> { "Vui lòng chọn đúng một vai trò." });
        }

        var exists = await _unitOfWork.Repository<User>()
            .Query()
            .AnyAsync(u => u.Username.ToLower() == username.ToLower() || u.Email.ToLower() == email.ToLower(), ct);

        if (exists)
        {
            return ApiResponse<AdminUserDto>.Fail(SystemMessages.MSG01, new List<string> { "Tên đăng nhập hoặc Email đã tồn tại trong hệ thống." });
        }

        var dbRoles = await _unitOfWork.Repository<Role>()
            .Query()
            .Where(r => requestedRoleNames.Contains(r.Name.ToLower()))
            .ToListAsync(ct);

        if (dbRoles.Count == 0)
        {
            return ApiResponse<AdminUserDto>.Fail(SystemMessages.MSG01, new List<string> { "Vai trò được chọn không hợp lệ." });
        }

        // UC-53 A3, BR-66: Parent accounts come from guardian records through account requests, not from here
        if (dbRoles.Any(r => r.Name.Equals(UserRoles.Parent.ToString(), StringComparison.OrdinalIgnoreCase)))
        {
            return ApiResponse<AdminUserDto>.Fail(SystemMessages.MSG01, new List<string> { "Tài khoản phụ huynh được tạo từ hồ sơ người giám hộ qua yêu cầu cấp tài khoản." });
        }

        var user = new User
        {
            Username = username,
            Email = email,
            FullName = fullName,
            PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim(),
            // BR-63, UC-53 step 5: no password; the holder sets it through the activation link
            PasswordHash = string.Empty,
            Status = AccountStatus.PendingActivation,
            CreatedAt = DateTime.UtcNow
        };

        foreach (var role in dbRoles)
        {
            user.UserRoles.Add(new UserRole { RoleId = role.Id, Role = role });
        }

        if (dbRoles.Any(r => StaffRoleNames.Contains(r.Name, StringComparer.OrdinalIgnoreCase)))
        {
            var code = string.IsNullOrWhiteSpace(request.StaffCode)
                ? $"STF{DateTime.UtcNow:yyMMddHHmmss}"
                : request.StaffCode.Trim();
            user.StaffProfile = new StaffProfile
            {
                StaffCode = code,
                Position = string.IsNullOrWhiteSpace(request.Position) ? dbRoles.First().Name : request.Position.Trim(),
                Department = string.IsNullOrWhiteSpace(request.Department) ? "Nhà trường" : request.Department.Trim(),
                IsHomeroomTeacher = dbRoles.Any(r => r.Name.Equals("Teacher", StringComparison.OrdinalIgnoreCase)),
                CreatedAt = DateTime.UtcNow
            };
        }

        await _unitOfWork.Repository<User>().AddAsync(user, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        await _auditService.LogActionAsync(
            adminUserId,
            AuditActions.UserCreate,
            nameof(User),
            user.Id.ToString(),
            null,
            new { user.Username, user.FullName, user.Email, Roles = dbRoles.Select(r => r.Name) },
            null, // TODO: pass the client IP address; it is not recorded yet.
            ct);
        await _unitOfWork.SaveChangesAsync(ct);

        var result = ApiResponse<AdminUserDto>.Ok(MapToUserDto(user), SystemMessages.MSG38);
        if (await _accountLinks.SendActivationLinkAsync(user, ct))
        {
            await _auditService.LogActionAsync(adminUserId, AuditActions.UserActivationLinkSent, nameof(User), user.Id.ToString(),
                null, new { user.Email }, null, ct);
            await _unitOfWork.SaveChangesAsync(ct);
        }
        else
        {
            // The account exists; the holder can ask for a new link with "Quên mật khẩu" once email works (UC-66 A3)
            result.Errors = new List<string> { SystemMessages.MSG59.Content };
        }
        return result;
    }

    public async Task<ApiResponse<AdminUserDto>> UpdateUserRolesAsync(int adminUserId, int targetUserId, UpdateUserRolesRequestDto request, CancellationToken ct = default)
    {
        if (request.Roles == null || request.Roles.Count == 0)
        {
            return ApiResponse<AdminUserDto>.Fail(SystemMessages.MSG01, new List<string> { "Người dùng phải có ít nhất một vai trò." });
        }

        var user = await _unitOfWork.Repository<User>()
            .Query()
            .Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
            .Include(u => u.StaffProfile)
            .FirstOrDefaultAsync(u => u.Id == targetUserId, ct);

        if (user == null)
        {
            return ApiResponse<AdminUserDto>.Fail(SystemMessages.MSG01, new List<string> { "Không tìm thấy tài khoản người dùng." });
        }

        var requestedNames = request.Roles.Select(r => r.Trim().ToLower()).Distinct().ToList();
        var dbRoles = await _unitOfWork.Repository<Role>()
            .Query()
            .Where(r => requestedNames.Contains(r.Name.ToLower()))
            .ToListAsync(ct);

        if (dbRoles.Count == 0)
        {
            return ApiResponse<AdminUserDto>.Fail(SystemMessages.MSG01, new List<string> { "Vai trò không hợp lệ." });
        }

        // OVR-04 / BR-68: a staff account is never a Parent account, so Parent is never combined with another role
        if (dbRoles.Count > 1 && dbRoles.Any(r => r.Name.Equals(UserRoles.Parent.ToString(), StringComparison.OrdinalIgnoreCase)))
        {
            return ApiResponse<AdminUserDto>.Fail(SystemMessages.MSG01, new List<string> { "Không thể kết hợp vai trò Phụ huynh với vai trò khác." });
        }

        if (user.Id == adminUserId && !dbRoles.Any(r => r.Name.Equals("Admin", StringComparison.OrdinalIgnoreCase)))
        {
            return ApiResponse<AdminUserDto>.Fail(SystemMessages.MSG09, new List<string> { "Không thể tự gỡ vai trò Admin của tài khoản đang đăng nhập." });
        }

        var oldRoles = user.UserRoles.Select(ur => ur.Role.Name).ToList();

        var existingUserRoles = user.UserRoles.ToList();
        foreach (var ur in existingUserRoles)
        {
            await _unitOfWork.Repository<UserRole>().DeleteAsync(ur, ct);
        }
        user.UserRoles.Clear();

        foreach (var role in dbRoles)
        {
            user.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = role.Id, Role = role });
        }

        if (user.StaffProfile == null && dbRoles.Any(r => StaffRoleNames.Contains(r.Name, StringComparer.OrdinalIgnoreCase)))
        {
            user.StaffProfile = new StaffProfile
            {
                UserId = user.Id,
                StaffCode = $"STF{user.Id:D4}",
                Position = dbRoles.First().Name,
                Department = "Nhà trường",
                IsHomeroomTeacher = dbRoles.Any(r => r.Name.Equals("Teacher", StringComparison.OrdinalIgnoreCase)),
                CreatedAt = DateTime.UtcNow
            };
        }

        user.UpdatedAt = DateTime.UtcNow;
        if (user.Id != adminUserId)
        {
            user.SessionVersion++; // roles live in the login token: the user signs in again to get the new ones
        }

        await _auditService.LogActionAsync(
            adminUserId,
            AuditActions.UserUpdateRoles,
            nameof(User),
            user.Id.ToString(),
            new { Roles = oldRoles },
            new { Roles = dbRoles.Select(r => r.Name) },
            null, // TODO: pass the client IP address; it is not recorded yet.
            ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return ApiResponse<AdminUserDto>.Ok(MapToUserDto(user), SystemMessages.MSG40);
    }

    public async Task<ApiResponse<bool>> UpdateUserStatusAsync(int adminUserId, int targetUserId, bool isActive, CancellationToken ct = default)
    {
        var user = await _unitOfWork.Repository<User>().GetByIdAsync(targetUserId, ct);
        if (user == null)
        {
            return ApiResponse<bool>.Fail(SystemMessages.MSG01, new List<string> { "Không tìm thấy tài khoản người dùng." });
        }

        if (user.Id == adminUserId && !isActive)
        {
            return ApiResponse<bool>.Fail(SystemMessages.MSG09, new List<string> { "Không thể tự vô hiệu hóa tài khoản đang đăng nhập." });
        }

        if (isActive && user.Status == AccountStatus.PendingActivation)
        {
            // Only the holder activates the account, by setting a password through the link (BR-63)
            return ApiResponse<bool>.Fail(SystemMessages.MSG09, new List<string> { "Tài khoản đang chờ kích hoạt qua email; người dùng có thể nhận liên kết mới bằng \"Quên mật khẩu\"." });
        }

        var oldStatus = user.Status;
        if (isActive)
        {
            // UC-53 A1: an account that never set a password goes back to waiting for activation
            user.Status = string.IsNullOrEmpty(user.PasswordHash) ? AccountStatus.PendingActivation : AccountStatus.Active;
        }
        else
        {
            user.Status = AccountStatus.Deactivated;
            user.SessionVersion++; // BR-48: existing sessions end now
        }
        user.UpdatedAt = DateTime.UtcNow;

        await _auditService.LogActionAsync(
            adminUserId,
            isActive ? AuditActions.UserActivate : AuditActions.UserDeactivate,
            nameof(User),
            user.Id.ToString(),
            new { Status = oldStatus.ToString() },
            new { Status = user.Status.ToString() },
            null, // TODO: pass the client IP address; it is not recorded yet.
            ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return ApiResponse<bool>.Ok(true, isActive ? SystemMessages.MSG08 : SystemMessages.MSG39);
    }

    public async Task<ApiResponse<bool>> DeleteUserAsync(int adminUserId, int targetUserId, CancellationToken ct = default)
    {
        var user = await _unitOfWork.Repository<User>()
            .Query()
            .Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
            .Include(u => u.StaffProfile)
            .Include(u => u.VerificationTokens)
            .FirstOrDefaultAsync(u => u.Id == targetUserId, ct);

        if (user == null)
        {
            return ApiResponse<bool>.Fail(SystemMessages.MSG01, new List<string> { "Không tìm thấy tài khoản người dùng." });
        }

        if (user.Id == adminUserId)
        {
            return ApiResponse<bool>.Fail(SystemMessages.MSG09, new List<string> { "Không thể xóa tài khoản đang đăng nhập." });
        }

        var isAdministrator = user.UserRoles.Any(ur => ur.Role != null && ur.Role.Name.Equals(UserRoles.Admin.ToString(), StringComparison.OrdinalIgnoreCase));
        if (isAdministrator)
        {
            return ApiResponse<bool>.Fail(SystemMessages.MSG09, new List<string> { "Không thể xóa tài khoản Quản trị viên hệ thống." });
        }

        var neverActivated = user.Status == AccountStatus.PendingActivation
            || (user.Status == AccountStatus.Deactivated && string.IsNullOrEmpty(user.PasswordHash));
        if (!neverActivated)
        {
            return ApiResponse<bool>.Fail(SystemMessages.MSG09, new List<string> { "Chỉ có thể xóa tài khoản chưa từng được kích hoạt sử dụng." });
        }

        // Unlink any AccountRequestItem created for this account (Restrict FK)
        var reqItemRepo = _unitOfWork.Repository<AccountRequestItem>();
        if (reqItemRepo != null)
        {
            var linkedItems = await reqItemRepo.Query()
                .Where(i => i.CreatedUserId == user.Id)
                .ToListAsync(ct);
            foreach (var item in linkedItems)
            {
                item.CreatedUserId = null;
            }
        }

        var guardianRepo = _unitOfWork.Repository<Guardian>();
        if (guardianRepo != null)
        {
            var linkedGuardians = await guardianRepo.Query()
                .Where(g => g.UserId == user.Id)
                .ToListAsync(ct);
            foreach (var g in linkedGuardians)
            {
                g.UserId = null;
            }
        }

        await _auditService.LogActionAsync(
            adminUserId,
            AuditActions.UserDelete,
            nameof(User),
            user.Id.ToString(),
            new { user.Username, user.Email, user.FullName, Status = user.Status.ToString() },
            null,
            null,
            ct);

        await _unitOfWork.Repository<User>().DeleteAsync(user, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return ApiResponse<bool>.Ok(true, SystemMessages.MSG08);
    }

    public async Task<ApiResponse<bool>> ResendActivationLinkAsync(int adminUserId, int targetUserId, CancellationToken ct = default)
    {
        var user = await _unitOfWork.Repository<User>()
            .Query()
            .Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.Id == targetUserId, ct);

        if (user == null)
        {
            return ApiResponse<bool>.Fail(SystemMessages.MSG01, new List<string> { "Không tìm thấy tài khoản người dùng." });
        }

        var isAdministrator = user.UserRoles.Any(ur => ur.Role != null && ur.Role.Name.Equals(UserRoles.Admin.ToString(), StringComparison.OrdinalIgnoreCase));
        if (isAdministrator)
        {
            return ApiResponse<bool>.Fail(SystemMessages.MSG09, new List<string> { "Không thể gửi liên kết kích hoạt cho tài khoản Quản trị viên." });
        }

        if (user.Status != AccountStatus.PendingActivation)
        {
            return ApiResponse<bool>.Fail(SystemMessages.MSG09, new List<string> { "Chỉ có thể gửi lại liên kết kích hoạt cho tài khoản đang ở trạng thái chờ kích hoạt." });
        }

        var sent = await _accountLinks.SendActivationLinkAsync(user, ct);
        if (!sent)
        {
            return ApiResponse<bool>.Fail(SystemMessages.MSG59);
        }

        await _auditService.LogActionAsync(
            adminUserId,
            AuditActions.UserActivationLinkSent,
            nameof(User),
            user.Id.ToString(),
            null,
            new { user.Email, ResentByAdmin = true },
            null,
            ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return ApiResponse<bool>.Ok(true, SystemMessages.MSG08);
    }

    public async Task<ApiResponse<bool>> ResetUserPasswordAsync(int adminUserId, int targetUserId, string newPassword, CancellationToken ct = default)
    {
        if (!PasswordPolicy.IsValid(newPassword))
        {
            return ApiResponse<bool>.Fail(SystemMessages.MSG04, new List<string> { "Mật khẩu mới chưa đáp ứng yêu cầu bảo mật (tối thiểu 8 ký tự, gồm hoa, thường, số, ký tự đặc biệt)." });
        }

        var user = await _unitOfWork.Users.GetByIdWithRolesAsync(targetUserId, ct);
        if (user == null)
        {
            return ApiResponse<bool>.Fail(SystemMessages.MSG01, new List<string> { "Không tìm thấy tài khoản người dùng." });
        }

        // UC-60 E1, BR-65: not for System Administrator accounts or accounts that are not Active
        var isAdministrator = user.UserRoles.Any(ur => ur.Role != null && ur.Role.Name.Equals(UserRoles.Admin.ToString(), StringComparison.OrdinalIgnoreCase));
        if (isAdministrator || user.Status != AccountStatus.Active)
        {
            return ApiResponse<bool>.Fail(SystemMessages.MSG10);
        }

        // Temporary password, communicated outside SAWP; it must be changed at the next sign-in (UC-60 A1, BR-02)
        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(newPassword);
        user.MustChangePassword = true;
        user.SessionVersion++; // UC-60 step 5, BR-03: active sessions end
        user.UpdatedAt = DateTime.UtcNow;

        await _auditService.LogActionAsync(
            adminUserId,
            AuditActions.UserResetPassword,
            nameof(User),
            user.Id.ToString(),
            null,
            new { user.Username, ResetAt = DateTime.UtcNow },
            null, // TODO: pass the client IP address; it is not recorded yet.
            ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return ApiResponse<bool>.Ok(true, SystemMessages.MSG46);
    }

    public async Task<ApiResponse<List<SchoolCalendarDayDto>>> GetCalendarDaysAsync(int? schoolYearId, string? month, CancellationToken ct = default)
    {
        int targetYearId;
        if (schoolYearId.HasValue && schoolYearId.Value > 0)
        {
            targetYearId = schoolYearId.Value;
        }
        else
        {
            var activeYear = await _unitOfWork.Repository<SchoolYear>()
                .Query()
                .AsNoTracking()
                .OrderByDescending(y => y.IsActive)
                .ThenByDescending(y => y.StartDate)
                .FirstOrDefaultAsync(ct);
            if (activeYear == null)
            {
                return ApiResponse<List<SchoolCalendarDayDto>>.Fail(SystemMessages.MSG14);
            }
            targetYearId = activeYear.Id;
        }

        var query = _unitOfWork.Repository<SchoolCalendarDay>()
            .Query()
            .Include(d => d.SchoolYear)
            .AsNoTracking()
            .Where(d => d.SchoolYearId == targetYearId);

        if (!string.IsNullOrWhiteSpace(month) && DateTime.TryParse($"{month}-01", out var mStart))
        {
            var mEnd = mStart.AddMonths(1);
            query = query.Where(d => d.Date >= mStart && d.Date < mEnd);
        }

        var items = await query
            .OrderBy(d => d.Date)
            .Select(d => new SchoolCalendarDayDto
            {
                Id = d.Id,
                SchoolYearId = d.SchoolYearId,
                SchoolYearName = d.SchoolYear.YearName,
                Date = d.Date,
                IsSchoolDay = d.IsSchoolDay,
                Note = d.Note
            })
            .ToListAsync(ct);

        return ApiResponse<List<SchoolCalendarDayDto>>.Ok(items);
    }

    public async Task<ApiResponse<SchoolCalendarDayDto>> UpsertCalendarDayAsync(int adminUserId, UpdateCalendarDayDto request, CancellationToken ct = default)
    {
        if (request.Date == default || request.Date.Year < 2000 || request.Date.Year > 2100)
        {
            return ApiResponse<SchoolCalendarDayDto>.Fail(
                SystemMessages.MSG01,
                new List<string> { "Ngày cấu hình lịch học không hợp lệ." });
        }

        var trimmedNote = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        if (trimmedNote != null && trimmedNote.Length > 250)
        {
            return ApiResponse<SchoolCalendarDayDto>.Fail(
                SystemMessages.MSG01,
                new List<string> { "Ghi chú không được vượt quá 250 ký tự." });
        }

        var date = request.Date.Date;
        SchoolYear? targetYear;
        if (request.SchoolYearId.HasValue && request.SchoolYearId.Value > 0)
        {
            targetYear = await _unitOfWork.Repository<SchoolYear>()
                .GetByIdAsync(request.SchoolYearId.Value, ct);
            if (targetYear == null)
            {
                return ApiResponse<SchoolCalendarDayDto>.Fail(
                    SystemMessages.MSG43,
                    new List<string> { "Không tìm thấy năm học được chọn." });
            }
        }
        else
        {
            targetYear = await _unitOfWork.Repository<SchoolYear>()
                .Query()
                .OrderByDescending(y => y.IsActive)
                .ThenByDescending(y => y.StartDate)
                .FirstOrDefaultAsync(ct);
            if (targetYear == null)
            {
                return ApiResponse<SchoolCalendarDayDto>.Fail(SystemMessages.MSG14);
            }
        }

        if (date < targetYear.StartDate.Date || date > targetYear.EndDate.Date)
        {
            return ApiResponse<SchoolCalendarDayDto>.Fail(
                SystemMessages.MSG01,
                new List<string> { $"Ngày {date:dd-MM-yyyy} nằm ngoài phạm vi năm học {targetYear.YearName} ({targetYear.StartDate:dd-MM-yyyy} – {targetYear.EndDate:dd-MM-yyyy})." });
        }

        var yearId = targetYear.Id;

        var existing = await _unitOfWork.Repository<SchoolCalendarDay>()
            .Query()
            .Include(d => d.SchoolYear)
            .FirstOrDefaultAsync(d => d.SchoolYearId == yearId && d.Date.Date == date, ct);

        object? oldValues = null;
        if (existing == null)
        {
            existing = new SchoolCalendarDay
            {
                SchoolYearId = yearId,
                Date = date,
                IsSchoolDay = request.IsSchoolDay,
                Note = trimmedNote
            };
            await _unitOfWork.Repository<SchoolCalendarDay>().AddAsync(existing, ct);
        }
        else
        {
            oldValues = new { existing.IsSchoolDay, existing.Note };
            existing.IsSchoolDay = request.IsSchoolDay;
            existing.Note = trimmedNote;
        }

        await _unitOfWork.SaveChangesAsync(ct);

        // Đồng bộ bán trú theo lịch trường: ngày nghỉ đóng bán trú, ngày học bù T7/CN mở bán trú
        var lunchDayRepo = _unitOfWork.Repository<LunchServiceDay>();
        if (lunchDayRepo != null)
        {
            var isWeekend = date.DayOfWeek == DayOfWeek.Saturday || date.DayOfWeek == DayOfWeek.Sunday;
            var lunchDay = await lunchDayRepo.Query().FirstOrDefaultAsync(d => d.Date.Date == date, ct);
            if (!request.IsSchoolDay)
            {
                if (lunchDay == null)
                {
                    await lunchDayRepo.AddAsync(new LunchServiceDay
                    {
                        Date = date,
                        IsServing = false,
                        CutoffTime = _options.LunchCutoff,
                        Remarks = string.IsNullOrWhiteSpace(request.Note) ? "Đóng bán trú theo lịch nghỉ của trường" : request.Note.Trim()
                    }, ct);
                }
                else
                {
                    lunchDay.IsServing = false;
                }
                await _unitOfWork.SaveChangesAsync(ct);
            }
            else if (isWeekend)
            {
                if (lunchDay == null)
                {
                    await lunchDayRepo.AddAsync(new LunchServiceDay
                    {
                        Date = date,
                        IsServing = true,
                        CutoffTime = _options.LunchCutoff,
                        Remarks = string.IsNullOrWhiteSpace(request.Note) ? "Mở bán trú ngày học bù" : request.Note.Trim()
                    }, ct);
                }
                else
                {
                    lunchDay.IsServing = true;
                }
                await _unitOfWork.SaveChangesAsync(ct);
            }
        }

        await _auditService.LogActionAsync(
            adminUserId,
            AuditActions.SchoolCalendarDayConfigure,
            nameof(SchoolCalendarDay),
            existing.Id.ToString(),
            oldValues,
            new { Date = date.ToString("yyyy-MM-dd"), existing.IsSchoolDay, existing.Note },
            null, // TODO: pass the client IP address; it is not recorded yet.
            ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return ApiResponse<SchoolCalendarDayDto>.Ok(new SchoolCalendarDayDto
        {
            Id = existing.Id,
            SchoolYearId = existing.SchoolYearId,
            SchoolYearName = existing.SchoolYear?.YearName ?? targetYear.YearName,
            Date = existing.Date,
            IsSchoolDay = existing.IsSchoolDay,
            Note = existing.Note
        }, SystemMessages.MSG44);
    }

    public async Task<ApiResponse<List<LunchCutoffDayDto>>> GetLunchServiceDaysAsync(string? month, CancellationToken ct = default)
    {
        var query = _unitOfWork.Repository<LunchServiceDay>().Query().AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(month) && DateTime.TryParse($"{month}-01", out var mStart))
        {
            var mEnd = mStart.AddMonths(1);
            query = query.Where(d => d.Date >= mStart && d.Date < mEnd);
        }

        var rows = await query.OrderBy(d => d.Date).Take(60).ToListAsync(ct);
        var items = rows.Select(d => new LunchCutoffDayDto
        {
            Id = d.Id,
            Date = d.Date,
            IsServing = d.IsServing,
            CutoffTime = d.CutoffTime.ToString(@"hh\:mm"),
            IsLocked = d.IsLocked,
            Remarks = d.Remarks
        }).ToList();

        return ApiResponse<List<LunchCutoffDayDto>>.Ok(items);
    }

    public async Task<ApiResponse<LunchCutoffDayDto>> UpsertLunchCutoffAsync(int adminUserId, UpdateLunchCutoffDto request, CancellationToken ct = default)
    {
        if (request.Date == default)
        {
            return ApiResponse<LunchCutoffDayDto>.Fail(SystemMessages.MSG01, new List<string> { "Ngày cấu hình bán trú là bắt buộc." });
        }

        var minCutoff = new TimeSpan(6, 0, 0);
        var maxCutoff = new TimeSpan(11, 0, 0);
        if (!TimeSpan.TryParse(request.CutoffTime, out var cutoff) || cutoff < minCutoff || cutoff > maxCutoff)
        {
            return ApiResponse<LunchCutoffDayDto>.Fail(SystemMessages.MSG01, new List<string> { "Giờ chốt suất ăn phải có định dạng HH:mm trong khoảng 06:00 đến 11:00 (trước giờ ăn trưa)." });
        }

        var trimmedRemarks = string.IsNullOrWhiteSpace(request.Remarks) ? null : request.Remarks.Trim();
        if (trimmedRemarks != null && trimmedRemarks.Length > 250)
        {
            return ApiResponse<LunchCutoffDayDto>.Fail(SystemMessages.MSG01, new List<string> { "Ghi chú không được vượt quá 250 ký tự." });
        }

        var date = request.Date.Date;
        var existing = await _unitOfWork.Repository<LunchServiceDay>()
            .Query()
            .FirstOrDefaultAsync(d => d.Date.Date == date, ct);

        if (existing != null && existing.IsLocked)
        {
            return ApiResponse<LunchCutoffDayDto>.Fail(
                SystemMessages.MSG19,
                new List<string> { $"Ngày {date:dd-MM-yyyy} đã chốt sổ bán trú. Vui lòng mở khóa trước khi thay đổi cấu hình." });
        }

        object? oldValues = null;
        if (existing == null)
        {
            existing = new LunchServiceDay
            {
                Date = date,
                IsServing = request.IsServing,
                CutoffTime = cutoff,
                Remarks = trimmedRemarks
            };
            await _unitOfWork.Repository<LunchServiceDay>().AddAsync(existing, ct);
        }
        else
        {
            oldValues = new { existing.IsServing, CutoffTime = existing.CutoffTime.ToString(@"hh\:mm"), existing.Remarks };
            existing.IsServing = request.IsServing;
            existing.CutoffTime = cutoff;
            existing.Remarks = trimmedRemarks;
        }

        // D-D: Khi đóng ngày phục vụ (IsServing = false), tự động hủy suất đã đăng ký của ngày đó
        var autoCancelledCount = 0;
        if (!request.IsServing)
        {
            var regRepo = _unitOfWork.Repository<LunchRegistration>();
            if (regRepo != null)
            {
                var activeRegs = await regRepo.Query()
                    .Include(r => r.Student)
                    .Where(r => r.Date == date && r.IsActive)
                    .ToListAsync(ct);

                if (activeRegs.Count > 0)
                {
                    var utcNow = DateTime.UtcNow;
                    foreach (var reg in activeRegs)
                    {
                        var reasonText = !string.IsNullOrWhiteSpace(trimmedRemarks)
                            ? $"Nhà trường đóng phục vụ bán trú ngày {date:dd-MM-yyyy}: {trimmedRemarks}"
                            : $"Nhà trường đóng phục vụ bán trú ngày {date:dd-MM-yyyy}";
                        reg.IsActive = false;
                        reg.IsWaitlisted = false;
                        reg.CancellationSource = LunchCancellationSource.Staff;
                        reg.CancelledAt = utcNow;
                        reg.CancelledByUserId = adminUserId;
                        reg.CancellationReason = reasonText.Length > 300 ? reasonText[..300] : reasonText;
                    }
                    autoCancelledCount = activeRegs.Count;

                    var notifRepo = _unitOfWork.Repository<Notification>();
                    if (notifRepo != null && _unitOfWork.Students != null)
                    {
                        var guardianMap = await _unitOfWork.Students.GetGuardianUserIdsAsync(activeRegs.Select(r => r.StudentId).Distinct(), ct);
                        foreach (var reg in activeRegs)
                        {
                            if (!guardianMap.TryGetValue(reg.StudentId, out var gIds)) continue;
                            foreach (var gId in gIds.Distinct())
                            {
                                await notifRepo.AddAsync(new Notification
                                {
                                    UserId = gId,
                                    Title = "Thông báo hủy suất ăn do đóng ngày phục vụ",
                                    Content = $"Suất ăn bán trú ngày {date:dd-MM-yyyy} của học sinh {reg.Student?.FullName ?? $"#{reg.StudentId}"} đã được tự động hủy do nhà trường không phục vụ bán trú ngày này.",
                                    LinkUrl = $"/parent/lunch?studentId={reg.StudentId}&month={date:yyyy-MM}",
                                    CreatedAt = utcNow,
                                    IsRead = false
                                }, ct);
                            }
                        }
                    }
                }
            }
        }

        await _unitOfWork.SaveChangesAsync(ct);

        await _auditService.LogActionAsync(
            adminUserId,
            AuditActions.LunchServiceDayConfigureCutoff,
            nameof(LunchServiceDay),
            existing.Id.ToString(),
            oldValues,
            new { Date = date.ToString("yyyy-MM-dd"), existing.IsServing, CutoffTime = existing.CutoffTime.ToString(@"hh\:mm"), existing.Remarks, AutoCancelledRegistrations = autoCancelledCount },
            null, // TODO: pass the client IP address; it is not recorded yet.
            ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return ApiResponse<LunchCutoffDayDto>.Ok(new LunchCutoffDayDto
        {
            Id = existing.Id,
            Date = existing.Date,
            IsServing = existing.IsServing,
            CutoffTime = existing.CutoffTime.ToString(@"hh\:mm"),
            IsLocked = existing.IsLocked,
            Remarks = existing.Remarks
        }, SystemMessages.MSG44);
    }

    public async Task<ApiResponse<List<SchoolCalendarDayDto>>> UpsertCalendarRangeAsync(
        int adminUserId, UpdateCalendarRangeDto request, CancellationToken ct = default)
    {
        if (request.StartDate == default || request.EndDate == default)
        {
            return ApiResponse<List<SchoolCalendarDayDto>>.Fail(
                SystemMessages.MSG01,
                new List<string> { "Vui lòng chọn đầy đủ Từ ngày và Đến ngày." });
        }

        var start = request.StartDate.Date;
        var end = request.EndDate.Date;
        if (end < start)
        {
            return ApiResponse<List<SchoolCalendarDayDto>>.Fail(
                SystemMessages.MSG01,
                new List<string> { "Đến ngày phải lớn hơn hoặc bằng Từ ngày." });
        }

        var inclusiveDays = (end - start).Days + 1;
        if (inclusiveDays > 90)
        {
            return ApiResponse<List<SchoolCalendarDayDto>>.Fail(
                SystemMessages.MSG01,
                new List<string> { "Chỉ hỗ trợ cập nhật tối đa 90 ngày mỗi lần." });
        }

        var trimmedNote = string.IsNullOrWhiteSpace(request.Note) ? null : request.Note.Trim();
        if (trimmedNote != null && trimmedNote.Length > 250)
        {
            return ApiResponse<List<SchoolCalendarDayDto>>.Fail(
                SystemMessages.MSG01,
                new List<string> { "Ghi chú không được vượt quá 250 ký tự." });
        }

        SchoolYear? targetYear;
        if (request.SchoolYearId.HasValue && request.SchoolYearId.Value > 0)
        {
            targetYear = await _unitOfWork.Repository<SchoolYear>()
                .GetByIdAsync(request.SchoolYearId.Value, ct);
            if (targetYear == null)
            {
                return ApiResponse<List<SchoolCalendarDayDto>>.Fail(
                    SystemMessages.MSG43,
                    new List<string> { "Không tìm thấy năm học được chọn." });
            }
        }
        else
        {
            targetYear = await _unitOfWork.Repository<SchoolYear>()
                .Query()
                .OrderByDescending(y => y.IsActive)
                .ThenByDescending(y => y.StartDate)
                .FirstOrDefaultAsync(ct);
            if (targetYear == null)
            {
                return ApiResponse<List<SchoolCalendarDayDto>>.Fail(SystemMessages.MSG14);
            }
        }

        if (start < targetYear.StartDate.Date || end > targetYear.EndDate.Date)
        {
            return ApiResponse<List<SchoolCalendarDayDto>>.Fail(
                SystemMessages.MSG01,
                new List<string> { $"Khoảng ngày {start:dd/MM/yyyy} – {end:dd/MM/yyyy} nằm ngoài phạm vi năm học {targetYear.YearName} ({targetYear.StartDate:dd/MM/yyyy} – {targetYear.EndDate:dd/MM/yyyy})." });
        }

        var yearId = targetYear.Id;
        var calendarRepo = _unitOfWork.Repository<SchoolCalendarDay>();
        var existingCalendarMap = (await calendarRepo.Query()
            .Where(d => d.SchoolYearId == yearId && d.Date >= start && d.Date <= end)
            .ToListAsync(ct))
            .ToDictionary(d => d.Date.Date);

        var lunchDayRepo = _unitOfWork.Repository<LunchServiceDay>();
        Dictionary<DateTime, LunchServiceDay> existingLunchMap = lunchDayRepo != null
            ? (await lunchDayRepo.Query()
                .Where(d => d.Date >= start && d.Date <= end)
                .ToListAsync(ct))
                .ToDictionary(d => d.Date.Date)
            : new Dictionary<DateTime, LunchServiceDay>();

        var resultEntities = new List<SchoolCalendarDay>(inclusiveDays);
        for (var date = start; date <= end; date = date.AddDays(1))
        {
            if (existingCalendarMap.TryGetValue(date, out var existing))
            {
                existing.IsSchoolDay = request.IsSchoolDay;
                existing.Note = trimmedNote;
                resultEntities.Add(existing);
            }
            else
            {
                var created = new SchoolCalendarDay
                {
                    SchoolYearId = yearId,
                    Date = date,
                    IsSchoolDay = request.IsSchoolDay,
                    Note = trimmedNote
                };
                await calendarRepo.AddAsync(created, ct);
                resultEntities.Add(created);
            }

            if (lunchDayRepo != null)
            {
                var isWeekend = date.DayOfWeek == DayOfWeek.Saturday || date.DayOfWeek == DayOfWeek.Sunday;
                existingLunchMap.TryGetValue(date, out var lunchDay);
                if (!request.IsSchoolDay)
                {
                    if (lunchDay == null)
                    {
                        var newLunch = new LunchServiceDay
                        {
                            Date = date,
                            IsServing = false,
                            CutoffTime = _options.LunchCutoff,
                            Remarks = trimmedNote ?? "Đóng bán trú theo lịch nghỉ của trường"
                        };
                        await lunchDayRepo.AddAsync(newLunch, ct);
                        existingLunchMap[date] = newLunch;
                    }
                    else
                    {
                        lunchDay.IsServing = false;
                    }
                }
                else if (isWeekend)
                {
                    if (lunchDay == null)
                    {
                        var newLunch = new LunchServiceDay
                        {
                            Date = date,
                            IsServing = true,
                            CutoffTime = _options.LunchCutoff,
                            Remarks = trimmedNote ?? "Mở bán trú ngày học bù"
                        };
                        await lunchDayRepo.AddAsync(newLunch, ct);
                        existingLunchMap[date] = newLunch;
                    }
                    else
                    {
                        lunchDay.IsServing = true;
                    }
                }
            }
        }

        await _auditService.LogActionAsync(
            adminUserId,
            AuditActions.SchoolCalendarDayConfigure,
            nameof(SchoolCalendarDay),
            $"{start:yyyy-MM-dd}..{end:yyyy-MM-dd}",
            null,
            new { SchoolYearId = yearId, StartDate = start.ToString("yyyy-MM-dd"), EndDate = end.ToString("yyyy-MM-dd"), DaysCount = inclusiveDays, request.IsSchoolDay, Note = trimmedNote },
            null,
            ct);

        await _unitOfWork.SaveChangesAsync(ct);

        var items = resultEntities.Select(e => new SchoolCalendarDayDto
        {
            Id = e.Id,
            SchoolYearId = e.SchoolYearId,
            SchoolYearName = targetYear.YearName,
            Date = e.Date,
            IsSchoolDay = e.IsSchoolDay,
            Note = e.Note
        }).ToList();

        return ApiResponse<List<SchoolCalendarDayDto>>.Ok(items, SystemMessages.MSG44);
    }

    public async Task<ApiResponse<List<LunchCutoffDayDto>>> UpsertLunchCutoffRangeAsync(
        int adminUserId, UpdateLunchCutoffRangeDto request, CancellationToken ct = default)
    {
        if (request.StartDate == default || request.EndDate == default)
        {
            return ApiResponse<List<LunchCutoffDayDto>>.Fail(
                SystemMessages.MSG01,
                new List<string> { "Vui lòng chọn đầy đủ Từ ngày và Đến ngày." });
        }

        var start = request.StartDate.Date;
        var end = request.EndDate.Date;
        if (end < start)
        {
            return ApiResponse<List<LunchCutoffDayDto>>.Fail(
                SystemMessages.MSG01,
                new List<string> { "Đến ngày phải lớn hơn hoặc bằng Từ ngày." });
        }

        var inclusiveDays = (end - start).Days + 1;
        if (inclusiveDays > 90)
        {
            return ApiResponse<List<LunchCutoffDayDto>>.Fail(
                SystemMessages.MSG01,
                new List<string> { "Chỉ hỗ trợ cập nhật tối đa 90 ngày mỗi lần." });
        }

        var minCutoff = new TimeSpan(6, 0, 0);
        var maxCutoff = new TimeSpan(11, 0, 0);
        if (!TimeSpan.TryParse(request.CutoffTime, out var cutoff) || cutoff < minCutoff || cutoff > maxCutoff)
        {
            return ApiResponse<List<LunchCutoffDayDto>>.Fail(
                SystemMessages.MSG01,
                new List<string> { "Giờ chốt suất ăn phải có định dạng HH:mm trong khoảng 06:00 đến 11:00 (trước giờ ăn trưa)." });
        }

        var trimmedRemarks = string.IsNullOrWhiteSpace(request.Remarks) ? null : request.Remarks.Trim();
        if (trimmedRemarks != null && trimmedRemarks.Length > 250)
        {
            return ApiResponse<List<LunchCutoffDayDto>>.Fail(
                SystemMessages.MSG01,
                new List<string> { "Ghi chú không được vượt quá 250 ký tự." });
        }

        var lunchRepo = _unitOfWork.Repository<LunchServiceDay>();
        var existingRows = await lunchRepo.Query()
            .Where(d => d.Date >= start && d.Date <= end)
            .ToListAsync(ct);

        var lockedDates = existingRows
            .Where(d => d.IsLocked)
            .OrderBy(d => d.Date)
            .Select(d => d.Date.ToString("dd/MM/yyyy"))
            .ToList();

        if (lockedDates.Count > 0)
        {
            return ApiResponse<List<LunchCutoffDayDto>>.Fail(
                SystemMessages.MSG19,
                new List<string> { $"Các ngày {string.Join(", ", lockedDates)} đã chốt sổ bán trú. Vui lòng mở khóa trước khi thay đổi cấu hình." });
        }

        var existingMap = existingRows.ToDictionary(d => d.Date.Date);
        var resultEntities = new List<LunchServiceDay>(inclusiveDays);

        for (var date = start; date <= end; date = date.AddDays(1))
        {
            if (existingMap.TryGetValue(date, out var existing))
            {
                existing.IsServing = request.IsServing;
                existing.CutoffTime = cutoff;
                existing.Remarks = trimmedRemarks;
                resultEntities.Add(existing);
            }
            else
            {
                var created = new LunchServiceDay
                {
                    Date = date,
                    IsServing = request.IsServing,
                    CutoffTime = cutoff,
                    Remarks = trimmedRemarks
                };
                await lunchRepo.AddAsync(created, ct);
                resultEntities.Add(created);
            }
        }

        var autoCancelledCount = 0;
        if (!request.IsServing)
        {
            var regRepo = _unitOfWork.Repository<LunchRegistration>();
            if (regRepo != null)
            {
                var activeRegs = await regRepo.Query()
                    .Include(r => r.Student)
                    .Where(r => r.Date >= start && r.Date <= end && r.IsActive)
                    .ToListAsync(ct);

                if (activeRegs.Count > 0)
                {
                    var utcNow = DateTime.UtcNow;
                    foreach (var reg in activeRegs)
                    {
                        var reasonText = !string.IsNullOrWhiteSpace(trimmedRemarks)
                            ? $"Nhà trường đóng phục vụ bán trú ngày {reg.Date:dd/MM/yyyy}: {trimmedRemarks}"
                            : $"Nhà trường đóng phục vụ bán trú ngày {reg.Date:dd/MM/yyyy}";
                        reg.IsActive = false;
                        reg.IsWaitlisted = false;
                        reg.CancellationSource = LunchCancellationSource.Staff;
                        reg.CancelledAt = utcNow;
                        reg.CancelledByUserId = adminUserId;
                        reg.CancellationReason = reasonText.Length > 300 ? reasonText[..300] : reasonText;
                    }
                    autoCancelledCount = activeRegs.Count;

                    var notifRepo = _unitOfWork.Repository<Notification>();
                    if (notifRepo != null && _unitOfWork.Students != null)
                    {
                        var guardianMap = await _unitOfWork.Students.GetGuardianUserIdsAsync(activeRegs.Select(r => r.StudentId).Distinct(), ct);
                        foreach (var reg in activeRegs)
                        {
                            if (!guardianMap.TryGetValue(reg.StudentId, out var gIds)) continue;
                            foreach (var gId in gIds.Distinct())
                            {
                                await notifRepo.AddAsync(new Notification
                                {
                                    UserId = gId,
                                    Title = "Thông báo hủy suất ăn do đóng ngày phục vụ",
                                    Content = $"Suất ăn bán trú ngày {reg.Date:dd/MM/yyyy} của học sinh {reg.Student?.FullName ?? $"#{reg.StudentId}"} đã được tự động hủy do nhà trường không phục vụ bán trú ngày này.",
                                    LinkUrl = $"/parent/lunch?studentId={reg.StudentId}&month={reg.Date:yyyy-MM}",
                                    CreatedAt = utcNow,
                                    IsRead = false
                                }, ct);
                            }
                        }
                    }
                }
            }
        }

        await _auditService.LogActionAsync(
            adminUserId,
            AuditActions.LunchServiceDayConfigureCutoff,
            nameof(LunchServiceDay),
            $"{start:yyyy-MM-dd}..{end:yyyy-MM-dd}",
            null,
            new { StartDate = start.ToString("yyyy-MM-dd"), EndDate = end.ToString("yyyy-MM-dd"), DaysCount = inclusiveDays, request.IsServing, CutoffTime = cutoff.ToString(@"hh\:mm"), Remarks = trimmedRemarks, AutoCancelledRegistrations = autoCancelledCount },
            null,
            ct);

        await _unitOfWork.SaveChangesAsync(ct);

        var items = resultEntities.Select(d => new LunchCutoffDayDto
        {
            Id = d.Id,
            Date = d.Date,
            IsServing = d.IsServing,
            CutoffTime = d.CutoffTime.ToString(@"hh\:mm"),
            IsLocked = d.IsLocked,
            Remarks = d.Remarks
        }).ToList();

        return ApiResponse<List<LunchCutoffDayDto>>.Ok(items, SystemMessages.MSG44);
    }

    private static AdminUserDto MapToUserDto(User u) => new()
    {
        Id = u.Id,
        Username = u.Username,
        Email = u.Email,
        FullName = u.FullName,
        PhoneNumber = u.PhoneNumber,
        IsActive = u.Status == AccountStatus.Active,
        Status = u.Status.ToString(),
        CanDelete = (u.Status == AccountStatus.PendingActivation || (u.Status == AccountStatus.Deactivated && string.IsNullOrEmpty(u.PasswordHash)))
            && !u.UserRoles.Any(ur => ur.Role != null && ur.Role.Name.Equals(UserRoles.Admin.ToString(), StringComparison.OrdinalIgnoreCase)),
        CreatedAt = UtcDateTimeHelper.Normalize(u.CreatedAt),
        Roles = u.UserRoles.Select(ur => ur.Role.Name).ToList(),
        StaffCode = u.StaffProfile?.StaffCode,
        Position = u.StaffProfile?.Position,
        Department = u.StaffProfile?.Department
    };
}
