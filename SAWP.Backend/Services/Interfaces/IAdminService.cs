using Core.DTOs;

namespace Services.Interfaces;

public interface IAdminService
{
    Task<ApiResponse<PaginatedResult<AdminUserDto>>> GetUsersPagedAsync(
        int pageIndex, int pageSize, string? role, bool? isActive, string? search, CancellationToken ct = default, string? status = null);
    Task<ApiResponse<PaginatedResult<AdminUserDto>>> GetStaffPagedAsync(
        int pageIndex, int pageSize, string? role, bool? isActive, string? search, CancellationToken ct = default, string? status = null);
    Task<ApiResponse<List<RoleOptionDto>>> GetRolesAsync(CancellationToken ct = default);
    Task<ApiResponse<AdminUserDto>> CreateUserAsync(int adminUserId, CreateUserRequestDto request, CancellationToken ct = default);
    Task<ApiResponse<AdminUserDto>> UpdateStaffProfileAsync(int adminUserId, int targetUserId, UpdateStaffProfileRequestDto request, CancellationToken ct = default);
    Task<ApiResponse<AdminUserDto>> UpdateUserRolesAsync(int adminUserId, int targetUserId, UpdateUserRolesRequestDto request, CancellationToken ct = default);
    Task<ApiResponse<bool>> UpdateUserStatusAsync(int adminUserId, int targetUserId, bool isActive, CancellationToken ct = default);
    Task<ApiResponse<bool>> DeleteUserAsync(int adminUserId, int targetUserId, CancellationToken ct = default);
    Task<ApiResponse<bool>> ResendActivationLinkAsync(int adminUserId, int targetUserId, CancellationToken ct = default);
    Task<ApiResponse<bool>> ChangeUserEmailAsync(int adminUserId, int targetUserId, string newEmail, CancellationToken ct = default);

    Task<ApiResponse<List<SchoolCalendarDayDto>>> GetCalendarDaysAsync(int? schoolYearId, string? month, CancellationToken ct = default);
    Task<ApiResponse<SchoolCalendarDayDto>> UpsertCalendarDayAsync(int adminUserId, UpdateCalendarDayDto request, CancellationToken ct = default);
    Task<ApiResponse<List<SchoolCalendarDayDto>>> UpsertCalendarRangeAsync(int adminUserId, UpdateCalendarRangeDto request, CancellationToken ct = default);


    // GAP-05: UC-54..UC-57
    // OVR-61: an account is linked to its guardian record or staff profile at creation; the link is only shown
    Task<ApiResponse<AdminUserProfileLinkInfoDto>> GetUserProfileLinksAsync(int targetUserId, CancellationToken ct = default);
    Task<ApiResponse<RolePermissionMatrixDto>> GetRolePermissionsMatrixAsync(CancellationToken ct = default);
    Task<ApiResponse<bool>> UpdateRolePermissionsAsync(int adminUserId, int roleId, UpdateRolePermissionsDto request, CancellationToken ct = default);
}
