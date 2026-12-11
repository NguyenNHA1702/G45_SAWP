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

    /// <summary>Refusal when a new Disabled account would use the email address of an enabled account (BR-64).</summary>
    private const string EmailUsedByEnabledAccountText = "Email đã được một tài khoản đang hoạt động khác sử dụng.";

    /// <summary>Refusal when the account to edit is not a staff account (UC-53 A8).</summary>
    private const string NotAStaffAccountText = "Chỉ sửa được hồ sơ nhân sự của tài khoản nhân sự.";

    /// <summary>Refusal when the staff code belongs to another staff profile (codes are unique, OVR-54).</summary>
    private const string StaffCodeTakenText = "Mã nhân viên '{0}' đã có trong hệ thống.";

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
                u.FullName.ToLower().Contains(q) ||
                u.Email.ToLower().Contains(q) ||
                (u.PhoneNumber != null && u.PhoneNumber.Contains(q)) ||
                (u.StaffProfile != null && (
                    (u.StaffProfile.StaffCode != null && u.StaffProfile.StaffCode.ToLower().Contains(q)) ||
                    (u.StaffProfile.Department != null && u.StaffProfile.Department.ToLower().Contains(q)) ||
                    (u.StaffProfile.Position != null && u.StaffProfile.Position.ToLower().Contains(q)))));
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
        var email = request.Email?.Trim() ?? string.Empty;
        var rawFullName = request.FullName?.Trim() ?? string.Empty;

        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(rawFullName))
        {
            return ApiResponse<AdminUserDto>.Fail(SystemMessages.MSG01, new List<string> { "Vui lòng nhập đầy đủ Email và Họ tên." });
        }

        var fullNameErr = StudentValidationHelper.ValidateFullName(rawFullName, "họ và tên");
        if (fullNameErr != null)
        {
            return ApiResponse<AdminUserDto>.Fail(SystemMessages.MSG01, new List<string> { fullNameErr });
        }
        // OVR-16: stored as typed, trimmed only; the check above refuses repeated spaces instead of collapsing them
        var fullName = rawFullName;

        if (!EmailAddressRules.IsValid(email))
        {
            return ApiResponse<AdminUserDto>.Fail(SystemMessages.MSG01, new List<string> { "Email không hợp lệ." });
        }

        if (!string.IsNullOrWhiteSpace(request.PhoneNumber) && !StudentValidationHelper.IsValidPhone(request.PhoneNumber))
        {
            return ApiResponse<AdminUserDto>.Fail(SystemMessages.MSG01, new List<string> { "Số điện thoại không hợp lệ (cần gồm 10 chữ số và bắt đầu bằng số 0)." });
        }


        // UC-53 step 3: the Administrator selects one initial role
        var requestedRoleNames = (request.Roles ?? new List<string>())
            .Where(r => !string.IsNullOrWhiteSpace(r))
            .Select(r => r.Trim().ToLower()).Distinct().ToList();
        if (requestedRoleNames.Count != 1)
        {
            return ApiResponse<AdminUserDto>.Fail(SystemMessages.MSG01, new List<string> { "Vui lòng chọn đúng một vai trò." });
        }

        // BR-64: an email address belongs to at most one enabled account; a Disabled account does not reserve it, so
        // an account disabled for a wrong role can be created again with the same address (UC-53 A5)
        var emailUsedByEnabledAccount = await _unitOfWork.Repository<User>()
            .Query()
            .AnyAsync(u => u.Status != AccountStatus.Deactivated && u.Email.ToLower() == email.ToLower(), ct);

        if (emailUsedByEnabledAccount)
        {
            if (request.EnableNow)
            {
                // UC-53 E2: enabling is refused while another enabled account uses the address
                return ApiResponse<AdminUserDto>.Fail(SystemMessages.MSG66);
            }
            return ApiResponse<AdminUserDto>.Fail(SystemMessages.MSG01, new List<string> { EmailUsedByEnabledAccountText });
        }

        var dbRoles = await _unitOfWork.Repository<Role>()
            .Query()
            .Where(r => requestedRoleNames.Contains(r.Name.ToLower()))
            .ToListAsync(ct);

        if (dbRoles.Count == 0)
        {
            return ApiResponse<AdminUserDto>.Fail(SystemMessages.MSG01, new List<string> { "Vai trò được chọn không hợp lệ." });
        }

        // UC-53 A3, BR-66: Office Staff create Parent accounts from guardian records (UC-67), not from here
        if (dbRoles.Any(r => r.Name.Equals(UserRoles.Parent.ToString(), StringComparison.OrdinalIgnoreCase)))
        {
            return ApiResponse<AdminUserDto>.Fail(SystemMessages.MSG01, new List<string> { "Tài khoản phụ huynh do Giáo vụ tạo từ hồ sơ người giám hộ." });
        }

        // OVR-24 (BR-80): within SAWP no one creates a System Administrator account; the deployment operator does
        if (IsSystemAdministratorRole(dbRoles))
        {
            return ApiResponse<AdminUserDto>.Fail(SystemMessages.MSG01, new List<string> { SystemAdministratorRoleRefused });
        }

        // OVR-54, OVR-66 (BR-83): the staff fields follow the same rules as the staff import (UC-53 A6); a Teacher
        // account needs a staff code
        var staffFieldError = await ValidateStaffProfileFieldsAsync(
            request.StaffCode, request.Position, request.Department, IsTeacherRole(dbRoles), null, ct);
        if (staffFieldError != null)
        {
            return ApiResponse<AdminUserDto>.Fail(SystemMessages.MSG01, new List<string> { staffFieldError });
        }

        var user = new User
        {
            Email = email,
            FullName = fullName,
            PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim(),
            // BR-63, UC-53 step 5: no password; starts Disabled (Deactivated) unless EnableNow is checked
            PasswordHash = string.Empty,
            Status = request.EnableNow ? AccountStatus.PendingActivation : AccountStatus.Deactivated,
            CreatedAt = DateTime.UtcNow
        };

        foreach (var role in dbRoles)
        {
            user.UserRoles.Add(new UserRole { RoleId = role.Id, Role = role });
        }

        if (dbRoles.Any(r => StaffRoleNames.Contains(r.Name, StringComparer.OrdinalIgnoreCase)))
        {
            // OVR-54: an empty field stays empty; SAWP invents no staff code, position or department
            user.StaffProfile = new StaffProfile
            {
                StaffCode = string.IsNullOrWhiteSpace(request.StaffCode) ? null : request.StaffCode.Trim(),
                Position = string.IsNullOrWhiteSpace(request.Position) ? null : request.Position.Trim(),
                Department = string.IsNullOrWhiteSpace(request.Department) ? null : request.Department.Trim(),
                // A new Teacher has no class yet; assigning a class sets this flag
                IsHomeroomTeacher = false,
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
            new { user.FullName, user.Email, Roles = dbRoles.Select(r => r.Name), request.EnableNow },
            null,
            ct);
        await _unitOfWork.SaveChangesAsync(ct);

        var result = ApiResponse<AdminUserDto>.Ok(MapToUserDto(user), SystemMessages.MSG38);
        if (request.EnableNow)
        {
            if (await _accountLinks.SendActivationLinkAsync(user, ct))
            {
                await _auditService.LogActionAsync(adminUserId, AuditActions.UserActivationLinkSent, nameof(User), user.Id.ToString(),
                    null, new { user.Email }, null, ct);
                await _unitOfWork.SaveChangesAsync(ct);
            }
            else
            {
                result.Errors = new List<string> { SystemMessages.MSG59.Content };
            }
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
            .Include(u => u.Guardian)
            .FirstOrDefaultAsync(u => u.Id == targetUserId, ct);

        if (user == null)
        {
            return ApiResponse<AdminUserDto>.Fail(SystemMessages.MSG01, new List<string> { "Không tìm thấy tài khoản người dùng." });
        }

        if (user.Id == adminUserId)
        {
            return ApiResponse<AdminUserDto>.Fail(SystemMessages.MSG10, new List<string> { "Không thể tự thay đổi vai trò của tài khoản đang đăng nhập." });
        }

        if (await HasAssociatedOperationalDataAsync(user, ct))
        {
            return ApiResponse<AdminUserDto>.Fail(SystemMessages.MSG64);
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

        // OVR-24 (BR-80): within SAWP no one grants the System Administrator role, and the role of a System Administrator
        // account is changed only by the deployment operator
        var targetIsSystemAdministrator = false;
        foreach (var userRole in user.UserRoles)
        {
            if (userRole.Role != null && userRole.Role.Name.Equals(UserRoles.Admin.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                targetIsSystemAdministrator = true;
            }
        }
        if (IsSystemAdministratorRole(dbRoles) || targetIsSystemAdministrator)
        {
            return ApiResponse<AdminUserDto>.Fail(SystemMessages.MSG01, new List<string> { SystemAdministratorRoleRefused });
        }

        // OVR-04 / BR-68: a staff account is never a Parent account, so Parent is never combined with another role
        if (dbRoles.Count > 1 && dbRoles.Any(r => r.Name.Equals(UserRoles.Parent.ToString(), StringComparison.OrdinalIgnoreCase)))
        {
            return ApiResponse<AdminUserDto>.Fail(SystemMessages.MSG01, new List<string> { "Không thể kết hợp vai trò Phụ huynh với vai trò khác." });
        }

        var oldRoles = user.UserRoles.Select(ur => ur.Role.Name).ToList();
        var wasParent = oldRoles.Any(r => r.Equals(UserRoles.Parent.ToString(), StringComparison.OrdinalIgnoreCase));
        var willBeParent = dbRoles.Any(r => r.Name.Equals(UserRoles.Parent.ToString(), StringComparison.OrdinalIgnoreCase));
        if (!wasParent && willBeParent)
        {
            return ApiResponse<AdminUserDto>.Fail(
                SystemMessages.MSG01,
                new List<string> { "Không thể gán thủ công vai trò Phụ huynh; tài khoản phụ huynh do Giáo vụ tạo từ hồ sơ người giám hộ." });
        }
        if (wasParent && !willBeParent)
        {
            return ApiResponse<AdminUserDto>.Fail(
                SystemMessages.MSG01,
                new List<string> { "Không thể chuyển đổi vai trò của tài khoản Phụ huynh sang vai trò nhân sự." });
        }

        if (user.Id == adminUserId && !dbRoles.Any(r => r.Name.Equals("Admin", StringComparison.OrdinalIgnoreCase)))
        {
            return ApiResponse<AdminUserDto>.Fail(SystemMessages.MSG09, new List<string> { "Không thể tự gỡ vai trò Admin của tài khoản đang đăng nhập." });
        }

        // OVR-66 (BR-83, UC-53 A5): an account becomes a Teacher only with a staff code; the Administrator adds it first
        // with the staff profile edit (UC-53 A8)
        if (IsTeacherRole(dbRoles))
        {
            var currentCode = user.StaffProfile?.StaffCode;
            if (string.IsNullOrWhiteSpace(currentCode))
            {
                return ApiResponse<AdminUserDto>.Fail(SystemMessages.MSG343);
            }
        }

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
                // OVR-54: no invented staff code, position or department; no class yet, so not a homeroom Teacher
                IsHomeroomTeacher = false,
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

        var now = DateTime.UtcNow;
        var oldStatus = user.Status;
        var sendActivation = false;

        if (isActive)
        {
            // BR-64 (UC-53 A4 E2): ensure no other non-deactivated account uses this email
            var emailTaken = await _unitOfWork.Repository<User>().Query()
                .AnyAsync(u => u.Id != user.Id && u.Status != AccountStatus.Deactivated && u.Email.ToLower() == user.Email.ToLower(), ct);
            if (emailTaken)
            {
                return ApiResponse<bool>.Fail(SystemMessages.MSG66);
            }

            // UC-53 A1 / A4: an account that never set a password becomes PendingActivation and receives an activation link
            if (string.IsNullOrEmpty(user.PasswordHash))
            {
                user.Status = AccountStatus.PendingActivation;
                sendActivation = true;
            }
            else
            {
                user.Status = AccountStatus.Active;
            }
        }
        else
        {
            user.Status = AccountStatus.Deactivated;
            user.SessionVersion++; // BR-48: existing sessions end now

            // UC-53 A4: disabling invalidates any unused links sent before
            var tokenRepo = _unitOfWork.Repository<VerificationToken>();
            if (tokenRepo != null)
            {
                var openTokens = await tokenRepo.Query()
                    .Where(t => t.UserId == user.Id && t.UsedAt == null && t.ExpiresAt > now)
                    .ToListAsync(ct);
                foreach (var t in openTokens)
                {
                    t.ExpiresAt = now;
                }
            }
        }
        user.UpdatedAt = now;

        await _auditService.LogActionAsync(
            adminUserId,
            isActive ? AuditActions.UserActivate : AuditActions.UserDeactivate,
            nameof(User),
            user.Id.ToString(),
            new { Status = oldStatus.ToString() },
            new { Status = user.Status.ToString() },
            null,
            ct);
        await _unitOfWork.SaveChangesAsync(ct);

        if (sendActivation)
        {
            var sent = await _accountLinks.SendActivationLinkAsync(user, ct);
            if (!sent)
            {
                return ApiResponse<bool>.Ok(true, SystemMessages.MSG59);
            }
            await _auditService.LogActionAsync(adminUserId, AuditActions.UserActivationLinkSent, nameof(User), user.Id.ToString(),
                null, new { user.Email }, null, ct);
            await _unitOfWork.SaveChangesAsync(ct);
        }

        return ApiResponse<bool>.Ok(true, isActive ? SystemMessages.MSG08 : SystemMessages.MSG39);
    }

    /// <summary>
    /// UC-53 A8 (OVR-66, BR-83): the System Administrator adds or corrects the staff code, position and department of a
    /// staff account, with the same checks as at creation. Parent and System Administrator accounts have no staff
    /// profile to edit. The audit entry holds the old and new values.
    /// </summary>
    public async Task<ApiResponse<AdminUserDto>> UpdateStaffProfileAsync(int adminUserId, int targetUserId,
        UpdateStaffProfileRequestDto request, CancellationToken ct = default)
    {
        var user = await _unitOfWork.Repository<User>()
            .Query()
            .Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
            .Include(u => u.StaffProfile)
            .FirstOrDefaultAsync(u => u.Id == targetUserId, ct);
        if (user == null)
        {
            return ApiResponse<AdminUserDto>.Fail(SystemMessages.MSG01, new List<string> { "Không tìm thấy tài khoản người dùng." });
        }

        var roles = new List<Role>();
        foreach (var userRole in user.UserRoles)
        {
            if (userRole.Role != null)
            {
                roles.Add(userRole.Role);
            }
        }
        var isStaffAccount = roles.Any(r => StaffRoleNames.Contains(r.Name, StringComparer.OrdinalIgnoreCase));
        if (!isStaffAccount)
        {
            return ApiResponse<AdminUserDto>.Fail(SystemMessages.MSG01, new List<string> { NotAStaffAccountText });
        }

        var ownStaffProfileId = user.StaffProfile?.Id;
        var fieldError = await ValidateStaffProfileFieldsAsync(
            request.StaffCode, request.Position, request.Department, IsTeacherRole(roles), ownStaffProfileId, ct);
        if (fieldError != null)
        {
            return ApiResponse<AdminUserDto>.Fail(SystemMessages.MSG01, new List<string> { fieldError });
        }

        if (user.StaffProfile == null)
        {
            user.StaffProfile = new StaffProfile { UserId = user.Id, IsHomeroomTeacher = false, CreatedAt = DateTime.UtcNow };
        }
        var profile = user.StaffProfile;
        var oldValues = new { profile.StaffCode, profile.Position, profile.Department };

        // Each field stored trimmed; an empty field becomes empty (OVR-54)
        profile.StaffCode = string.IsNullOrWhiteSpace(request.StaffCode) ? null : request.StaffCode.Trim();
        profile.Position = string.IsNullOrWhiteSpace(request.Position) ? null : request.Position.Trim();
        profile.Department = string.IsNullOrWhiteSpace(request.Department) ? null : request.Department.Trim();
        var newValues = new { profile.StaffCode, profile.Position, profile.Department };

        await _auditService.LogActionAsync(adminUserId, AuditActions.StaffProfileUpdate, nameof(StaffProfile),
            user.Id.ToString(), oldValues, newValues, null, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return ApiResponse<AdminUserDto>.Ok(MapToUserDto(user), SystemMessages.MSG47);
    }

    public async Task<ApiResponse<bool>> ChangeUserEmailAsync(int adminUserId, int targetUserId, string newEmail, CancellationToken ct = default)
    {
        if (targetUserId == adminUserId)
        {
            return ApiResponse<bool>.Fail(SystemMessages.MSG10, new List<string> { "Quản trị viên không thể tự đổi email của chính mình." });
        }

        var trimmed = newEmail?.Trim() ?? string.Empty;
        if (!EmailAddressRules.IsValid(trimmed))
        {
            return ApiResponse<bool>.Fail(SystemMessages.MSG01, new List<string> { "Địa chỉ email mới không hợp lệ." });
        }

        var user = await _unitOfWork.Repository<User>()
            .Query()
            .Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.Id == targetUserId, ct);

        if (user == null)
        {
            return ApiResponse<bool>.Fail(SystemMessages.MSG11);
        }

        if (user.Status == AccountStatus.Deactivated)
        {
            return ApiResponse<bool>.Fail(SystemMessages.MSG09, new List<string> { "Không thể đổi email của tài khoản đã bị vô hiệu hóa." });
        }

        if (user.UserRoles.Any(ur => ur.Role.Name.Equals(UserRoles.Parent.ToString(), StringComparison.OrdinalIgnoreCase)))
        {
            return ApiResponse<bool>.Fail(SystemMessages.MSG10, new List<string> { "Email của tài khoản Phụ huynh do Giáo vụ đổi, tại mục Tài khoản phụ huynh." });
        }

        if (string.Equals(user.Email, trimmed, StringComparison.OrdinalIgnoreCase))
        {
            return ApiResponse<bool>.Fail(SystemMessages.MSG01, new List<string> { "Email mới phải khác email hiện tại." });
        }

        var emailTaken = await _unitOfWork.Repository<User>().Query()
            .AnyAsync(u => u.Id != user.Id && u.Status != AccountStatus.Deactivated && u.Email.ToLower() == trimmed.ToLower(), ct);
        if (emailTaken)
        {
            return ApiResponse<bool>.Fail(SystemMessages.MSG09, new List<string> { "Địa chỉ email này đã được sử dụng bởi tài khoản khác." });
        }

        var sent = await _accountLinks.SendEmailChangeLinkAsync(user, trimmed, ct);
        await _auditService.LogActionAsync(
            adminUserId,
            AuditActions.UserChangeEmail,
            nameof(User),
            user.Id.ToString(),
            new { Email = user.Email },
            new { PendingNewEmail = trimmed, EmailSent = sent },
            null,
            ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return sent
            ? ApiResponse<bool>.Ok(true, $"Đã gửi liên kết xác nhận đổi email tới {trimmed}.")
            : ApiResponse<bool>.Fail(SystemMessages.MSG59);
    }

    private async Task<bool> HasAssociatedOperationalDataAsync(User user, CancellationToken ct)
    {
        if (user.EmailVerifiedAt != null || !string.IsNullOrEmpty(user.PasswordHash) || user.Status == AccountStatus.Active)
        {
            return true;
        }
        if (user.Guardian != null)
        {
            return true;
        }
        var guardianRepo = _unitOfWork.Repository<Guardian>();
        if (guardianRepo != null && await guardianRepo.Query().AnyAsync(g => g.UserId == user.Id, ct))
        {
            return true;
        }
        if (user.StaffProfile != null)
        {
            var classRepo = _unitOfWork.Repository<Class>();
            if (classRepo != null && await classRepo.Query().AnyAsync(c => c.HomeroomTeacherId == user.StaffProfile.Id, ct))
            {
                return true;
            }
        }
        var attRepo = _unitOfWork.Repository<AttendanceRecord>();
        if (attRepo != null && await attRepo.Query().AnyAsync(a => a.RecordedByUserId == user.Id || a.UpdatedByUserId == user.Id, ct))
        {
            return true;
        }
        var reqRepo = _unitOfWork.Repository<AdministrativeRequest>();
        if (reqRepo != null && await reqRepo.Query().AnyAsync(r => r.RequesterUserId == user.Id || r.ReviewerUserId == user.Id, ct))
        {
            return true;
        }
        return false;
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
            new { user.Email, user.FullName, Status = user.Status.ToString() },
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

        var lunchDayRepo = _unitOfWork.Repository<LunchServiceDay>();
        LunchServiceDay? existingLunchDay = lunchDayRepo != null
            ? await lunchDayRepo.Query().FirstOrDefaultAsync(d => d.Date.Date == date, ct)
            : null;

        if (!request.IsSchoolDay && existingLunchDay != null && existingLunchDay.IsLocked)
        {
            return ApiResponse<SchoolCalendarDayDto>.Fail(
                SystemMessages.MSG27,
                new List<string> { $"Ngày {date:dd-MM-yyyy} đã khóa sổ nấu bán trú, vui lòng mở khóa sổ trước khi chuyển sang ngày nghỉ." });
        }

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
        if (lunchDayRepo != null)
        {
            var isWeekend = date.DayOfWeek == DayOfWeek.Saturday || date.DayOfWeek == DayOfWeek.Sunday;
            var lunchDay = existingLunchDay;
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

                // Hủy các đăng ký bán trú đang hiệu lực vào ngày vừa đóng và thông báo Phụ huynh
                var lunchRegRepo = _unitOfWork.Repository<LunchRegistration>();
                if (lunchRegRepo != null)
                {
                    var regsOnDate = await lunchRegRepo.Query()
                        .Include(r => r.Student)
                            .ThenInclude(s => s.StudentGuardians)
                                .ThenInclude(sg => sg.Guardian)
                        .Where(r => r.Date.Date == date && r.IsActive)
                        .ToListAsync(ct);

                    var notifiedKeys = new HashSet<(int UserId, int StudentId)>();
                    var notifRepo = _unitOfWork.Repository<Notification>();

                    foreach (var reg in regsOnDate)
                    {
                        reg.IsActive = false;
                        reg.CancellationSource = LunchCancellationSource.Staff;
                        reg.CancelledAt = DateTime.UtcNow;
                        reg.CancelledByUserId = adminUserId;
                        reg.CancellationReason = string.IsNullOrWhiteSpace(request.Note)
                            ? "Đóng bán trú theo lịch nghỉ của trường"
                            : request.Note.Trim();

                        if (notifRepo != null && reg.Student?.StudentGuardians != null)
                        {
                            foreach (var sg in reg.Student.StudentGuardians.Where(sg => sg.ManagesInApp)) // OVR-12
                            {
                                var parentUserId = sg.Guardian?.UserId;
                                if (parentUserId.HasValue && notifiedKeys.Add((parentUserId.Value, reg.StudentId)))
                                {
                                    await notifRepo.AddAsync(new Notification
                                    {
                                        UserId = parentUserId.Value,
                                        Type = "LunchDayClosedBySchoolCalendar",
                                        Title = $"Nghỉ học & hủy suất ăn ngày {date:dd/MM/yyyy}",
                                        Content = $"Ngày {date:dd/MM/yyyy} được cấu hình là ngày nghỉ ({trimmedNote ?? "theo lịch nhà trường"}). Suất ăn trưa của học sinh {reg.Student.FullName} đã được hủy.",
                                        LinkUrl = "/parent/lunch",
                                        ReferenceKey = $"calendar_lunch_cancel:{date:yyyy-MM-dd}:{reg.StudentId}:{parentUserId.Value}",
                                        CreatedAt = DateTime.UtcNow,
                                        IsRead = false
                                    }, ct);
                                }
                            }
                        }
                    }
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

    // ---- OVR-61: the profile an account is linked to, read only ----

    /// <summary>
    /// The guardian record or staff profile an account is linked to. The link is made when the account is created
    /// (UC-53, UC-67) and never changes (OVR-61), so this is read only.
    /// </summary>
    public async Task<ApiResponse<AdminUserProfileLinkInfoDto>> GetUserProfileLinksAsync(int targetUserId, CancellationToken ct = default)
    {
        var user = await _unitOfWork.Repository<User>()
            .Query()
            .AsNoTracking()
            .Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
            .Include(u => u.StaffProfile)
            .FirstOrDefaultAsync(u => u.Id == targetUserId, ct);
        if (user == null)
        {
            return ApiResponse<AdminUserProfileLinkInfoDto>.Fail(SystemMessages.MSG43);
        }

        var linkedGuardian = await _unitOfWork.Repository<Guardian>()
            .Query()
            .AsNoTracking()
            .FirstOrDefaultAsync(g => g.UserId == targetUserId, ct);

        var info = new AdminUserProfileLinkInfoDto
        {
            UserId = user.Id,
            FullName = user.FullName,
            Email = user.Email,
            Roles = user.UserRoles.Select(ur => ur.Role.Name).ToList()
        };
        if (user.StaffProfile != null)
        {
            info.LinkedStaffProfileId = user.StaffProfile.Id;
            info.LinkedStaffLabel = $"{user.StaffProfile.StaffCode} - {user.StaffProfile.Position}";
        }
        if (linkedGuardian != null)
        {
            info.LinkedGuardianId = linkedGuardian.Id;
            info.LinkedGuardianLabel = $"{linkedGuardian.FullName} ({linkedGuardian.PhoneNumber ?? linkedGuardian.Email})";
        }
        return ApiResponse<AdminUserProfileLinkInfoDto>.Ok(info);
    }

    // ---- UC-54: role permissions ----

    public async Task<ApiResponse<RolePermissionMatrixDto>> GetRolePermissionsMatrixAsync(CancellationToken ct = default)
    {
        var roles = await _unitOfWork.Repository<Role>()
            .Query()
            .AsNoTracking()
            .OrderBy(r => r.Id)
            .ToListAsync(ct);

        var perms = await _unitOfWork.Repository<Permission>()
            .Query()
            .AsNoTracking()
            .OrderBy(p => p.Module)
            .ThenBy(p => p.Code)
            .ToListAsync(ct);

        var rolePerms = await _unitOfWork.Repository<RolePermission>()
            .Query()
            .AsNoTracking()
            .Where(rp => rp.IsGranted)
            .ToListAsync(ct);

        var permCodeById = perms.ToDictionary(p => p.Id, p => p.Code);
        var matrix = new RolePermissionMatrixDto
        {
            Permissions = perms.Select(p => new PermissionDto
            {
                Id = p.Id,
                Code = p.Code,
                Name = p.Name,
                Module = p.Module,
                Description = p.Description
            }).ToList(),
            Roles = roles.Select(r => new RolePermissionMatrixItemDto
            {
                RoleId = r.Id,
                RoleName = r.Name,
                RoleDescription = r.Description,
                GrantedPermissionCodes = rolePerms
                    .Where(rp => rp.RoleId == r.Id && permCodeById.ContainsKey(rp.PermissionId))
                    .Select(rp => permCodeById[rp.PermissionId])
                    .Distinct()
                    .OrderBy(c => c)
                    .ToList()
            }).ToList()
        };

        return ApiResponse<RolePermissionMatrixDto>.Ok(matrix);
    }

    public async Task<ApiResponse<bool>> UpdateRolePermissionsAsync(int adminUserId, int roleId, UpdateRolePermissionsDto request, CancellationToken ct = default)
    {
        var role = await _unitOfWork.Repository<Role>().GetByIdAsync(roleId, ct);
        if (role == null)
        {
            return ApiResponse<bool>.Fail(SystemMessages.MSG43);
        }

        var allPerms = await _unitOfWork.Repository<Permission>().GetAllAsync(ct);
        var permByCode = allPerms.ToDictionary(p => p.Code, p => p, StringComparer.OrdinalIgnoreCase);

        var requestedCodes = (request.GrantedPermissionCodes ?? new List<string>())
            .Select(c => c.Trim())
            .Where(c => !string.IsNullOrEmpty(c))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        foreach (var code in requestedCodes)
        {
            if (!permByCode.ContainsKey(code))
            {
                return ApiResponse<bool>.Fail(SystemMessages.MSG01, new List<string> { $"Mã quyền '{code}' không tồn tại." });
            }
        }

        var rpRepo = _unitOfWork.Repository<RolePermission>();
        var existing = await rpRepo.Query().Where(rp => rp.RoleId == roleId).ToListAsync(ct);
        var oldCodes = existing.Where(x => x.IsGranted)
            .Join(allPerms, x => x.PermissionId, p => p.Id, (_, p) => p.Code)
            .OrderBy(c => c)
            .ToList();

        var existingByPermId = existing.ToDictionary(x => x.PermissionId);
        var desiredPermIds = requestedCodes.Select(c => permByCode[c].Id).ToHashSet();

        foreach (var rp in existing)
        {
            rp.IsGranted = desiredPermIds.Contains(rp.PermissionId);
            rp.UpdatedAt = DateTime.UtcNow;
            await rpRepo.UpdateAsync(rp, ct);
        }

        foreach (var pid in desiredPermIds)
        {
            if (!existingByPermId.ContainsKey(pid))
            {
                await rpRepo.AddAsync(new RolePermission
                {
                    RoleId = roleId,
                    PermissionId = pid,
                    IsGranted = true,
                    UpdatedAt = DateTime.UtcNow
                }, ct);
            }
        }

        await _auditService.LogActionAsync(
            adminUserId,
            AuditActions.RolePermissionsUpdate,
            nameof(Role),
            role.Id.ToString(),
            new { Role = role.Name, Permissions = oldCodes },
            new { Role = role.Name, Permissions = requestedCodes.OrderBy(c => c).ToList() },
            null,
            ct);
        await _unitOfWork.SaveChangesAsync(ct);

        return ApiResponse<bool>.Ok(true, "Đã cập nhật ma trận phân quyền thành công.");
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

    /// <summary>
    /// Checks the staff fields as the staff import does (UC-53 A6, OVR-54, OVR-66): the staff code with the rule of
    /// BR-83 (required for a Teacher, fixed format) and unique among the other staff profiles, the position and
    /// department without HTML and at most their column length. Returns the first error, or null when all are valid.
    /// </summary>
    private async Task<string?> ValidateStaffProfileFieldsAsync(string? staffCode, string? position, string? department,
        bool isTeacher, int? ownStaffProfileId, CancellationToken ct)
    {
        var staffCodeError = StaffCodeValidation.Check(staffCode, isTeacher);
        if (staffCodeError != null)
        {
            return staffCodeError;
        }
        var positionError = TextValidationHelper.ValidateOptionalText(
            position, StaffProfileRules.PositionLabel, StaffProfileRules.MaxPositionLength);
        if (positionError != null)
        {
            return positionError;
        }
        var departmentError = TextValidationHelper.ValidateOptionalText(
            department, StaffProfileRules.DepartmentLabel, StaffProfileRules.MaxDepartmentLength);
        if (departmentError != null)
        {
            return departmentError;
        }

        if (string.IsNullOrWhiteSpace(staffCode))
        {
            return null;
        }
        var trimmedCode = staffCode.Trim();
        var staffCodeTaken = await _unitOfWork.Repository<StaffProfile>()
            .Query()
            .AnyAsync(sp => sp.StaffCode != null
                && sp.StaffCode.ToLower() == trimmedCode.ToLower()
                && (ownStaffProfileId == null || sp.Id != ownStaffProfileId), ct);
        if (staffCodeTaken)
        {
            return string.Format(StaffCodeTakenText, trimmedCode);
        }
        return null;
    }

    /// <summary>True when one of the roles is the Teacher role.</summary>
    private static bool IsTeacherRole(IEnumerable<Role> roles)
    {
        foreach (var role in roles)
        {
            if (role.Name.Equals(UserRoles.Teacher.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>The refusal of OVR-24 (BR-80): the System Administrator role is granted outside SAWP.</summary>
    private const string SystemAdministratorRoleRefused =
        "Vai trò Quản trị hệ thống chỉ do đơn vị vận hành SAWP cấp hoặc thu hồi, ngoài giao diện SAWP.";

    /// <summary>True when one of the roles is the System Administrator role.</summary>
    private static bool IsSystemAdministratorRole(IEnumerable<Role> roles)
    {
        foreach (var role in roles)
        {
            if (role.Name.Equals(UserRoles.Admin.ToString(), StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    private static AdminUserDto MapToUserDto(User u) => new()
    {
        Id = u.Id,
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
