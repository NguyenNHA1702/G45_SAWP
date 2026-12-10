using Core.DTOs;

namespace Services.Interfaces;

/// <summary>
/// UC-67 Create Parent Accounts (Office Staff, OVR-25): no request and no approval; the System Administrator reads the
/// list of created accounts. Also the Parent email change requests (BR-69).
/// </summary>
public interface IAccountRequestService
{
    // Office Staff (UC-67)
    Task<ApiResponse<PaginatedResult<GuardianWithoutAccountDto>>> GetGuardiansWithoutAccountPagedAsync(string? search, int pageIndex = 1, int pageSize = 25, CancellationToken ct = default);
    Task<ApiResponse<List<AccountRequestRowCheckDto>>> CheckRowsAsync(List<int> guardianIds, CancellationToken ct = default);
    Task<ApiResponse<CreateParentAccountsResultDto>> CreateParentAccountsAsync(int officeStaffUserId, CreateParentAccountsDto request, CancellationToken ct = default);
    Task<ApiResponse<ParentAccountRowDto>> ResendActivationAsync(int userId, int itemId, ResendActivationDto request, CancellationToken ct = default);

    // Office Staff (their own rows) and the System Administrator (every row, read only)
    Task<ApiResponse<PaginatedResult<ParentAccountRowDto>>> GetCreatedAccountsPagedAsync(int? createdByUserId, string? search, int pageIndex = 1, int pageSize = 20, CancellationToken ct = default);

    // Parent Email Change Requests (Office Staff -> Admin review, BR-69)
    Task<ApiResponse<PaginatedResult<GuardianWithAccountDto>>> GetGuardiansWithAccountPagedAsync(string? search, int pageIndex = 1, int pageSize = 25, CancellationToken ct = default);
    Task<ApiResponse<EmailChangeRequestDto>> CreateEmailChangeRequestAsync(int staffUserId, CreateEmailChangeRequestDto request, CancellationToken ct = default);
    Task<ApiResponse<PaginatedResult<EmailChangeRequestDto>>> GetMyEmailChangeRequestsPagedAsync(int staffUserId, int pageIndex = 1, int pageSize = 20, CancellationToken ct = default);
    Task<ApiResponse<PaginatedResult<EmailChangeRequestDto>>> GetEmailChangeRequestsForReviewPagedAsync(string? status, string? search = null, int pageIndex = 1, int pageSize = 20, CancellationToken ct = default);
    Task<ApiResponse<EmailChangeRequestDto>> DecideEmailChangeRequestAsync(int adminUserId, int requestId, DecideEmailChangeRequestDto decision, CancellationToken ct = default);
    Task<ApiResponse<bool>> ResendEmailChangeLinkAsync(int actorUserId, int requestId, CancellationToken ct = default);
}
