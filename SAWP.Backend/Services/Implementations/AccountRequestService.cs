using Core.Common;
using Core.Constants;
using Core.DTOs;
using Core.Entities;
using Core.Enums;
using Core.Interfaces;
using Infrastructure.ExternalServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Services.Interfaces;

namespace Services.Implementations;

/// <summary>
/// UC-67 Create Parent Accounts (OVR-25): Office Staff create Parent accounts directly from guardian records; there is
/// no request and no approval. Each row is checked and created on its own (BR-67), every account is linked to its
/// guardian record at creation (BR-66), and a staff account is never a Parent account (BR-68). The System
/// Administrator reads the list of created accounts.
/// Also: Parent email change requests (BR-69), in the last region.
/// </summary>
public class AccountRequestService : IAccountRequestService
{
    /// <summary>The placeholder for a number in MSG60.</summary>
    private const string CountPlaceholder = "{số lượng}";

    /// <summary>The placeholders for the guardian's name and the reason in MSG139.</summary>
    private const string NamePlaceholder = "{họ tên}";
    private const string ReasonPlaceholder = "{lý do}";

    /// <summary>Reason of a row whose guardian is not in the database any more (deleted between selection and save).</summary>
    private const string GuardianNotFoundReason = "Không tìm thấy hồ sơ người giám hộ.";

    private readonly IUnitOfWork _unitOfWork;
    private readonly IAuditService _auditService;
    private readonly IAccountLinkService _accountLinks;
    private readonly IEmailService _emailService;
    private readonly ILogger<AccountRequestService> _logger;

    public AccountRequestService(
        IUnitOfWork unitOfWork,
        IAuditService auditService,
        IAccountLinkService accountLinks,
        IEmailService emailService,
        ILogger<AccountRequestService> logger)
    {
        _unitOfWork = unitOfWork;
        _auditService = auditService;
        _accountLinks = accountLinks;
        _emailService = emailService;
        _logger = logger;
    }

    #region Office Staff: guardians without an account and the checks (UC-67 steps 1-3)

    public async Task<ApiResponse<PaginatedResult<GuardianWithoutAccountDto>>> GetGuardiansWithoutAccountPagedAsync(
        string? search,
        int pageIndex = 1,
        int pageSize = 25,
        CancellationToken ct = default)
    {
        pageIndex = Math.Max(1, pageIndex);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var q = search?.Trim().ToLower() ?? string.Empty;
        var baseQuery = _unitOfWork.Repository<Guardian>().Query().AsNoTracking().Where(g => g.UserId == null);
        if (q.Length > 0)
        {
            baseQuery = baseQuery.Where(g => g.FullName.ToLower().Contains(q)
                                             || (g.Email != null && g.Email.ToLower().Contains(q))
                                             || g.StudentGuardians.Any(sg => sg.Student.StudentCode.ToLower().Contains(q) || sg.Student.FullName.ToLower().Contains(q)));
        }

        var totalCount = await baseQuery.CountAsync(ct);
        if (totalCount == 0 || (pageIndex - 1) * pageSize >= totalCount)
        {
            return ApiResponse<PaginatedResult<GuardianWithoutAccountDto>>.Ok(
                new PaginatedResult<GuardianWithoutAccountDto>(new List<GuardianWithoutAccountDto>(), totalCount, pageIndex, pageSize));
        }

        var pageIds = await baseQuery
            .OrderBy(g => g.FullName)
            .ThenBy(g => g.Id)
            .Skip((pageIndex - 1) * pageSize)
            .Take(pageSize)
            .Select(g => g.Id)
            .ToListAsync(ct);

        var guardians = await GuardianQuery()
            .AsNoTracking()
            .AsSplitQuery()
            .Where(g => pageIds.Contains(g.Id))
            .ToListAsync(ct);

        guardians = OrderLike(guardians, pageIds);
        var checks = await CheckAsync(guardians, ct);
        var items = new List<GuardianWithoutAccountDto>();
        foreach (var guardian in guardians)
        {
            var check = checks[guardian.Id];
            items.Add(new GuardianWithoutAccountDto
            {
                GuardianId = guardian.Id,
                FullName = guardian.FullName,
                Email = guardian.Email,
                PhoneNumber = guardian.PhoneNumber,
                Students = StudentLabels(guardian),
                CheckResult = check.Result.ToString(),
                CheckMessage = check.Message,
                CanCreate = check.Result == AccountRequestCheckResult.Passed
            });
        }

        return ApiResponse<PaginatedResult<GuardianWithoutAccountDto>>.Ok(
            new PaginatedResult<GuardianWithoutAccountDto>(items, totalCount, pageIndex, pageSize));
    }

    /// <summary>UC-67 step 3: the result of the checks for the selected guardians, before Office Staff confirm.</summary>
    public async Task<ApiResponse<List<AccountRequestRowCheckDto>>> CheckRowsAsync(List<int> guardianIds, CancellationToken ct = default)
    {
        var ids = guardianIds.Distinct().ToList();
        var guardians = OrderLike(await GuardianQuery().Where(g => ids.Contains(g.Id)).ToListAsync(ct), ids);
        var checks = await CheckAsync(guardians, ct);

        var rows = new List<AccountRequestRowCheckDto>();
        foreach (var guardian in guardians)
        {
            rows.Add(ToCheckDto(guardian, checks[guardian.Id]));
        }
        return ApiResponse<List<AccountRequestRowCheckDto>>.Ok(rows);
    }

    #endregion

    #region Office Staff: create the accounts (UC-67 steps 4-6, E1-E3)

    public async Task<ApiResponse<CreateParentAccountsResultDto>> CreateParentAccountsAsync(
        int officeStaffUserId, CreateParentAccountsDto request, CancellationToken ct = default)
    {
        var ids = request.GuardianIds.Distinct().ToList();
        if (ids.Count == 0)
        {
            return ApiResponse<CreateParentAccountsResultDto>.Fail(SystemMessages.MSG131);
        }

        var guardians = OrderLike(await GuardianQuery().Where(g => ids.Contains(g.Id)).ToListAsync(ct), ids);
        if (guardians.Count != ids.Count)
        {
            return ApiResponse<CreateParentAccountsResultDto>.Fail(SystemMessages.MSG11,
                new List<string> { GuardianNotFoundReason });
        }

        // Step 3 again on the server: the data may have changed since Office Staff looked at the list
        var checks = await CheckAsync(guardians, ct);
        var rowsThatPass = new List<Guardian>();
        var rowsThatFail = new List<Guardian>();
        foreach (var guardian in guardians)
        {
            if (checks[guardian.Id].Result == AccountRequestCheckResult.Passed)
            {
                rowsThatPass.Add(guardian);
            }
            else
            {
                rowsThatFail.Add(guardian);
            }
        }

        // E1: when no row can be created nothing is saved; every row says why (MSG139)
        if (rowsThatPass.Count == 0)
        {
            var errors = new List<string>();
            foreach (var guardian in rowsThatFail)
            {
                errors.Add(NotCreatedMessage(guardian.FullName, checks[guardian.Id].Message));
            }
            return ApiResponse<CreateParentAccountsResultDto>.Fail(SystemMessages.MSG139, errors);
        }

        var source = AccountRequestSource.Manual;
        if (string.Equals(request.Source, AccountRequestSource.Import.ToString(), StringComparison.OrdinalIgnoreCase))
        {
            source = AccountRequestSource.Import;
        }

        // One record of this creation, with one row per selected guardian (who, when, source, email, check, outcome)
        var creation = new AccountRequest
        {
            CreatedByUserId = officeStaffUserId,
            CreatedAt = DateTime.UtcNow,
            Source = source,
            SourceReference = string.IsNullOrWhiteSpace(request.SourceReference) ? null : request.SourceReference.Trim()
        };
        foreach (var guardian in guardians)
        {
            var check = checks[guardian.Id];
            var row = new AccountRequestItem
            {
                AccountRequest = creation,
                GuardianId = guardian.Id,
                Guardian = guardian,
                Email = guardian.Email?.Trim(),
                CheckResult = check.Result,
                Status = AccountRequestItemStatus.NotCreated,
                Reason = check.Result == AccountRequestCheckResult.Passed ? null : check.Message
            };
            creation.Items.Add(row);
        }
        await _unitOfWork.Repository<AccountRequest>().AddAsync(creation, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        // E3: when the Email Service is down the accounts are still created and the rows marked Email failed
        var emailAvailable = await _emailService.IsAvailableAsync(ct);
        var parentRoleId = await _unitOfWork.Repository<Role>().Query()
            .Where(r => r.Name == UserRoles.Parent.ToString())
            .Select(r => r.Id)
            .FirstOrDefaultAsync(ct);

        // Step 5: each row that passed is created on its own (BR-67)
        foreach (var row in creation.Items)
        {
            if (row.CheckResult == AccountRequestCheckResult.Passed)
            {
                await CreateAccountForRowAsync(row, officeStaffUserId, parentRoleId, emailAvailable, ct);
            }
        }

        // Step 6: the result of every row, and MSG60 with the number of accounts created
        var result = new CreateParentAccountsResultDto { CreationId = creation.Id };
        foreach (var row in creation.Items)
        {
            result.Rows.Add(ToRowDto(row, creation, null));
            if (row.Status == AccountRequestItemStatus.AccountCreated)
            {
                result.Created++;
            }
            else if (row.Status == AccountRequestItemStatus.EmailFailed)
            {
                result.Created++;
                result.EmailFailed++;
            }
            else
            {
                result.NotCreated++;
            }
        }

        if (result.Created == 0)
        {
            // E2 for every row: other accounts took the emails in the meantime
            return ApiResponse<CreateParentAccountsResultDto>.Fail(SystemMessages.MSG291);
        }

        var message = SystemMessages.MSG60.Content.Replace(CountPlaceholder, result.Created.ToString());
        return ApiResponse<CreateParentAccountsResultDto>.Ok(result, message, SystemMessages.MSG60.Code);
    }

    /// <summary>
    /// Step 5 for one row (BR-67): an enabled Parent account in Pending Activation linked to the guardian record, saved
    /// on its own, its activation link and an audit entry. A failure only marks this row (E2, E3).
    /// </summary>
    private async Task CreateAccountForRowAsync(AccountRequestItem row, int officeStaffUserId, int parentRoleId,
        bool emailAvailable, CancellationToken ct)
    {
        var guardian = row.Guardian;
        var email = guardian.Email!.Trim();
        var user = new User
        {
            Email = email,          // the guardian's email address is the sign-in name (OVR-09)
            FullName = guardian.FullName,
            PhoneNumber = guardian.PhoneNumber,
            PasswordHash = string.Empty,
            Status = AccountStatus.PendingActivation,
            CreatedAt = DateTime.UtcNow
        };
        if (parentRoleId > 0)
        {
            user.UserRoles.Add(new UserRole { RoleId = parentRoleId, AssignedAt = DateTime.UtcNow });
        }

        try
        {
            await _unitOfWork.Repository<User>().AddAsync(user, ct);
            guardian.User = user; // linked to its guardian record at creation (BR-66)
            row.CreatedUser = user;
            row.Status = AccountRequestItemStatus.AccountCreated;
            row.Reason = null;
            await _unitOfWork.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex)
        {
            // E2: another account took the email in the meantime
            _logger.LogWarning(ex, "Parent account row {ItemId}: account could not be created", row.Id);
            // Discard the unsaved account and its role so that the next rows can still be saved
            foreach (var role in user.UserRoles.ToList())
            {
                await _unitOfWork.Repository<UserRole>().DeleteAsync(role, ct);
            }
            await _unitOfWork.Repository<User>().DeleteAsync(user, ct);
            guardian.User = null;
            guardian.UserId = null;
            row.CreatedUser = null;
            row.CreatedUserId = null;
            row.Status = AccountRequestItemStatus.NotCreated;
            row.Reason = SystemMessages.MSG291.Content;
            await _unitOfWork.SaveChangesAsync(ct);
            return;
        }

        await _auditService.LogActionAsync(officeStaffUserId, AuditActions.ParentAccountCreate, nameof(User), user.Id.ToString(),
            null, new { GuardianId = guardian.Id, user.Email, CreationId = row.AccountRequestId }, null, ct);

        var sent = false;
        if (emailAvailable)
        {
            sent = await _accountLinks.SendActivationLinkAsync(user, ct);
        }
        if (!sent)
        {
            row.Status = AccountRequestItemStatus.EmailFailed;
            row.Reason = SystemMessages.MSG292.Content;
        }
        await _unitOfWork.SaveChangesAsync(ct);
    }

    /// <summary>
    /// MSG139: "{họ tên}: {lý do} – không tạo tài khoản." The reason is a check message, which ends with a full stop;
    /// the stop is left out because MSG139 goes on after the reason.
    /// </summary>
    private static string NotCreatedMessage(string fullName, string? reason)
    {
        var reasonText = (reason ?? string.Empty).Trim();
        if (reasonText.EndsWith('.'))
        {
            reasonText = reasonText.Substring(0, reasonText.Length - 1);
        }
        return SystemMessages.MSG139.Content
            .Replace(NamePlaceholder, fullName)
            .Replace(ReasonPlaceholder, reasonText);
    }

    #endregion

    #region Office Staff and System Administrator: created accounts (UC-67 A1, A2; OVR-25 oversight)

    /// <summary>
    /// The Parent accounts created through UC-67, newest first. Office Staff see the rows they created
    /// (<paramref name="createdByUserId"/>); the System Administrator sees every row (null), read only.
    /// </summary>
    public async Task<ApiResponse<PaginatedResult<ParentAccountRowDto>>> GetCreatedAccountsPagedAsync(
        int? createdByUserId,
        string? search,
        int pageIndex = 1,
        int pageSize = 20,
        CancellationToken ct = default)
    {
        pageIndex = Math.Max(1, pageIndex);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var query = _unitOfWork.Repository<AccountRequestItem>().Query().AsNoTracking();
        if (createdByUserId != null)
        {
            query = query.Where(i => i.AccountRequest.CreatedByUserId == createdByUserId);
        }

        var q = search?.Trim().ToLower() ?? string.Empty;
        if (q.Length > 0)
        {
            query = query.Where(i => i.Guardian.FullName.ToLower().Contains(q)
                                     || (i.Email != null && i.Email.ToLower().Contains(q))
                                     || i.AccountRequest.CreatedByUser.FullName.ToLower().Contains(q));
        }

        var totalCount = await query.CountAsync(ct);
        if (totalCount == 0 || (pageIndex - 1) * pageSize >= totalCount)
        {
            return ApiResponse<PaginatedResult<ParentAccountRowDto>>.Ok(
                new PaginatedResult<ParentAccountRowDto>(new List<ParentAccountRowDto>(), totalCount, pageIndex, pageSize));
        }

        var pageRows = await query
            .Include(i => i.AccountRequest).ThenInclude(r => r.CreatedByUser)
            .Include(i => i.CreatedUser)
            .Include(i => i.Guardian).ThenInclude(g => g.StudentGuardians).ThenInclude(sg => sg.Student)
                .ThenInclude(s => s.ClassAssignments).ThenInclude(ca => ca.Class)
            .AsSplitQuery()
            .OrderByDescending(i => i.AccountRequest.CreatedAt)
            .ThenBy(i => i.Id)
            .Skip((pageIndex - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync(ct);

        var items = new List<ParentAccountRowDto>();
        foreach (var row in pageRows)
        {
            items.Add(ToRowDto(row, row.AccountRequest, row.CreatedUser));
        }
        return ApiResponse<PaginatedResult<ParentAccountRowDto>>.Ok(
            new PaginatedResult<ParentAccountRowDto>(items, totalCount, pageIndex, pageSize));
    }

    /// <summary>UC-67 A2: resends the activation link, optionally to a corrected email (UC-11 A1).</summary>
    public async Task<ApiResponse<ParentAccountRowDto>> ResendActivationAsync(int userId, int itemId, ResendActivationDto request, CancellationToken ct = default)
    {
        var item = await _unitOfWork.Repository<AccountRequestItem>().Query()
            .Include(i => i.AccountRequest).ThenInclude(r => r.CreatedByUser)
            .Include(i => i.Guardian).ThenInclude(g => g.StudentGuardians).ThenInclude(sg => sg.Student)
            .Include(i => i.CreatedUser).ThenInclude(u => u!.UserRoles).ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(i => i.Id == itemId, ct);
        if (item == null)
        {
            return ApiResponse<ParentAccountRowDto>.Fail(SystemMessages.MSG11);
        }
        var user = item.CreatedUser;
        var rowHasAccount = item.Status == AccountRequestItemStatus.AccountCreated || item.Status == AccountRequestItemStatus.EmailFailed;
        if (user == null || !rowHasAccount || user.Status != AccountStatus.PendingActivation)
        {
            return ApiResponse<ParentAccountRowDto>.Fail(SystemMessages.MSG127);
        }

        // UC-11 A1: Office Staff may correct the email of an account that is still waiting for activation
        var newEmail = request.Email?.Trim();
        var emailChanged = !string.IsNullOrEmpty(newEmail)
                           && !string.Equals(newEmail, user.Email, StringComparison.OrdinalIgnoreCase);
        if (emailChanged)
        {
            if (!EmailAddressRules.IsValid(newEmail))
            {
                return ApiResponse<ParentAccountRowDto>.Fail(SystemMessages.MSG01, new List<string> { SystemMessages.MSG134.Content });
            }
            var lower = newEmail!.ToLowerInvariant();
            var taken = await _unitOfWork.Users.Query()
                .Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
                .Where(u => u.Id != user.Id
                            && u.Status != AccountStatus.Deactivated
                            && u.Email.ToLower() == lower)
                .ToListAsync(ct);
            if (taken.Count > 0)
            {
                var message = taken.Any(IsStaff) ? SystemMessages.MSG135.Content : SystemMessages.MSG136.Content;
                return ApiResponse<ParentAccountRowDto>.Fail(SystemMessages.MSG01, new List<string> { message });
            }

            var oldEmail = user.Email;
            user.Email = newEmail; // the email address is the sign-in name (OVR-09)
            user.UpdatedAt = DateTime.UtcNow;
            item.Guardian.Email = newEmail;
            await _auditService.LogActionAsync(userId, AuditActions.AccountRequestResendActivation, nameof(User), user.Id.ToString(),
                new { Email = oldEmail }, new { Email = newEmail }, null, ct);
        }
        else
        {
            await _auditService.LogActionAsync(userId, AuditActions.AccountRequestResendActivation, nameof(User), user.Id.ToString(),
                null, new { user.Email }, null, ct);
        }
        await _unitOfWork.SaveChangesAsync(ct);

        var sent = await _accountLinks.SendActivationLinkAsync(user, ct);
        if (sent)
        {
            item.Status = AccountRequestItemStatus.AccountCreated;
            item.Reason = null;
        }
        else
        {
            item.Status = AccountRequestItemStatus.EmailFailed;
            item.Reason = SystemMessages.MSG292.Content;
        }
        await _unitOfWork.SaveChangesAsync(ct);

        var dto = ToRowDto(item, item.AccountRequest, user);
        if (sent)
        {
            return ApiResponse<ParentAccountRowDto>.Ok(dto, SystemMessages.MSG08);
        }
        return ApiResponse<ParentAccountRowDto>.Fail(SystemMessages.MSG59);
    }

    #endregion

    #region Checks (UC-67 step 3, E1; BR-64, BR-68, BR-76)

    private sealed record RowCheck(AccountRequestCheckResult Result, string? Message);

    /// <summary>
    /// Checks each guardian in order: an account already linked, the email (missing, invalid, used by an account that
    /// is not deactivated, a staff account under BR-68), a managed student (BR-76), and the same email selected twice.
    /// </summary>
    private async Task<Dictionary<int, RowCheck>> CheckAsync(IReadOnlyCollection<Guardian> guardians, CancellationToken ct)
    {
        var emails = new List<string>();
        foreach (var guardian in guardians)
        {
            var normalized = GuardianMatcher.NormalizeEmail(guardian.Email);
            if (normalized.Length > 0 && !emails.Contains(normalized))
            {
                emails.Add(normalized);
            }
        }

        var accounts = new List<User>();
        if (emails.Count > 0)
        {
            accounts = await _unitOfWork.Users.Query()
                .Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
                .Where(u => u.Status != AccountStatus.Deactivated
                            && emails.Contains(u.Email.ToLower()))
                .ToListAsync(ct);
        }

        var emailsSeen = new HashSet<string>();
        var result = new Dictionary<int, RowCheck>();
        foreach (var guardian in guardians)
        {
            var email = GuardianMatcher.NormalizeEmail(guardian.Email);

            // Accounts (not deactivated) that already sign in with this email address
            var accountsWithThisEmail = new List<User>();
            foreach (var account in accounts)
            {
                if (account.Email.ToLower() == email)
                {
                    accountsWithThisEmail.Add(account);
                }
            }

            var managesAStudent = false;
            foreach (var link in guardian.StudentGuardians)
            {
                if (link.ManagesInApp)
                {
                    managesAStudent = true;
                }
            }

            RowCheck check;
            if (guardian.UserId != null)
            {
                check = new(AccountRequestCheckResult.AlreadyHasAccount, SystemMessages.MSG132.Content);
            }
            else if (email.Length == 0)
            {
                check = new(AccountRequestCheckResult.MissingEmail, SystemMessages.MSG133.Content);
            }
            else if (!EmailAddressRules.IsValid(guardian.Email))
            {
                check = new(AccountRequestCheckResult.InvalidEmail, SystemMessages.MSG134.Content);
            }
            else if (accountsWithThisEmail.Count > 0 && accountsWithThisEmail.Any(IsStaff))
            {
                check = new(AccountRequestCheckResult.EmailOfStaffAccount, SystemMessages.MSG135.Content);
            }
            else if (accountsWithThisEmail.Count > 0)
            {
                check = new(AccountRequestCheckResult.EmailInUse, SystemMessages.MSG136.Content);
            }
            else if (!managesAStudent)
            {
                check = new(AccountRequestCheckResult.NoManagedStudent, NoManagedStudentReason);
            }
            else if (!emailsSeen.Add(email))
            {
                check = new(AccountRequestCheckResult.DuplicateInRequest, SystemMessages.MSG138.Content);
            }
            else
            {
                check = new(AccountRequestCheckResult.Passed, null);
            }
            result[guardian.Id] = check;
        }
        return result;
    }

    /// <summary>The reason shown (in MSG139) for a guardian who manages no student in the app (BR-76).</summary>
    private const string NoManagedStudentReason = "Người giám hộ không quản lý học sinh nào trên ứng dụng (BR-76).";

    /// <summary>A staff account is an account with any role other than Parent (BR-68).</summary>
    private static bool IsStaff(User user) =>
        user.UserRoles.Any(ur => ur.Role != null && !ur.Role.Name.Equals(UserRoles.Parent.ToString(), StringComparison.OrdinalIgnoreCase));

    #endregion

    #region Queries and mapping

    private IQueryable<Guardian> GuardianQuery() => _unitOfWork.Repository<Guardian>().Query()
        .Include(g => g.StudentGuardians).ThenInclude(sg => sg.Student).ThenInclude(s => s.ClassAssignments).ThenInclude(ca => ca.Class);

    private static List<Guardian> OrderLike(List<Guardian> guardians, List<int> ids) =>
        ids.Select(id => guardians.FirstOrDefault(g => g.Id == id)).Where(g => g != null).Select(g => g!).ToList();

    private static List<string> StudentLabels(Guardian g) => g.StudentGuardians
        .Where(sg => sg.Student != null)
        .Select(sg =>
        {
            var cls = sg.Student.ClassAssignments?.FirstOrDefault(ca => ca.IsActive)?.Class?.ClassName;
            return $"{sg.Student.StudentCode} {sg.Student.FullName}{(cls != null ? $" ({cls})" : string.Empty)}";
        })
        .ToList();

    private static AccountRequestRowCheckDto ToCheckDto(Guardian g, RowCheck check) => new()
    {
        GuardianId = g.Id,
        FullName = g.FullName,
        Email = g.Email,
        CheckResult = check.Result.ToString(),
        Message = check.Message
    };

    private static ParentAccountRowDto ToRowDto(AccountRequestItem row, AccountRequest creation, User? createdUser)
    {
        var students = new List<string>();
        if (row.Guardian != null)
        {
            students = StudentLabels(row.Guardian);
        }

        return new ParentAccountRowDto
        {
            ItemId = row.Id,
            CreationId = creation.Id,
            GuardianId = row.GuardianId,
            GuardianName = row.Guardian?.FullName ?? string.Empty,
            Email = row.Email,
            CurrentEmail = row.Guardian?.Email,
            Students = students,
            Status = ShownStatus(row, createdUser ?? row.CreatedUser).ToString(),
            CheckResult = row.CheckResult?.ToString(),
            Reason = row.Reason,
            CreatedUserId = row.CreatedUserId,
            CreatedByName = creation.CreatedByUser?.FullName ?? string.Empty,
            CreatedAt = creation.CreatedAt,
            Source = creation.Source.ToString(),
            SourceReference = creation.SourceReference
        };
    }

    /// <summary>A created account shows as Active once its holder has set the password (UC-67 A1).</summary>
    private static AccountRequestItemStatus ShownStatus(AccountRequestItem row, User? createdUser)
    {
        var rowHasAccount = row.Status == AccountRequestItemStatus.AccountCreated || row.Status == AccountRequestItemStatus.EmailFailed;
        if (rowHasAccount && createdUser != null && createdUser.Status == AccountStatus.Active)
        {
            return AccountRequestItemStatus.Active;
        }
        return row.Status;
    }

    #endregion


    #region Parent Email Change Requests (Office Staff -> Admin review, BR-69)

    public async Task<ApiResponse<PaginatedResult<GuardianWithAccountDto>>> GetGuardiansWithAccountPagedAsync(
        string? search,
        int pageIndex = 1,
        int pageSize = 25,
        CancellationToken ct = default)
    {
        pageIndex = Math.Max(1, pageIndex);
        pageSize = Math.Clamp(pageSize, 1, 100);

        var q = search?.Trim().ToLower() ?? string.Empty;
        var baseQuery = _unitOfWork.Repository<Guardian>().Query().AsNoTracking()
            .Where(g => g.UserId != null && g.User != null && g.User.Status != AccountStatus.Deactivated);
        if (q.Length > 0)
        {
            baseQuery = baseQuery.Where(g => g.FullName.ToLower().Contains(q)
                                             || (g.Email != null && g.Email.ToLower().Contains(q))
                                             || g.User!.Email.ToLower().Contains(q)
                                             || g.StudentGuardians.Any(sg => sg.Student.StudentCode.ToLower().Contains(q) || sg.Student.FullName.ToLower().Contains(q)));
        }

        var totalCount = await baseQuery.CountAsync(ct);
        if (totalCount == 0 || (pageIndex - 1) * pageSize >= totalCount)
        {
            return ApiResponse<PaginatedResult<GuardianWithAccountDto>>.Ok(
                new PaginatedResult<GuardianWithAccountDto>(new List<GuardianWithAccountDto>(), totalCount, pageIndex, pageSize));
        }

        var pageIds = await baseQuery
            .OrderBy(g => g.FullName)
            .ThenBy(g => g.Id)
            .Skip((pageIndex - 1) * pageSize)
            .Take(pageSize)
            .Select(g => g.Id)
            .ToListAsync(ct);

        var guardians = await GuardianQuery()
            .Include(g => g.User)
            .AsNoTracking()
            .AsSplitQuery()
            .Where(g => pageIds.Contains(g.Id))
            .ToListAsync(ct);
        guardians = OrderLike(guardians, pageIds);

        var userIds = guardians.Where(g => g.UserId.HasValue).Select(g => g.UserId!.Value).Distinct().ToList();
        var pendingUserIds = (await _unitOfWork.Repository<EmailChangeRequest>().Query()
                .AsNoTracking()
                .Where(r => userIds.Contains(r.TargetUserId) && r.Status == EmailChangeRequestStatus.Pending)
                .Select(r => r.TargetUserId)
                .ToListAsync(ct))
            .ToHashSet();

        var items = guardians.Select(g => new GuardianWithAccountDto
        {
            GuardianId = g.Id,
            UserId = g.UserId!.Value,
            FullName = g.FullName,
            CurrentEmail = g.User?.Email ?? g.Email ?? string.Empty,
            PhoneNumber = g.PhoneNumber,
            AccountStatus = g.User?.Status.ToString() ?? string.Empty,
            Students = StudentLabels(g),
            HasPendingEmailChange = pendingUserIds.Contains(g.UserId!.Value)
        }).ToList();

        return ApiResponse<PaginatedResult<GuardianWithAccountDto>>.Ok(
            new PaginatedResult<GuardianWithAccountDto>(items, totalCount, pageIndex, pageSize));
    }

    public async Task<ApiResponse<EmailChangeRequestDto>> CreateEmailChangeRequestAsync(
        int staffUserId,
        CreateEmailChangeRequestDto request,
        CancellationToken ct = default)
    {
        var newEmail = request.NewEmail?.Trim() ?? string.Empty;
        var reason = request.Reason?.Trim() ?? string.Empty;
        if (!EmailAddressRules.IsValid(newEmail))
        {
            return ApiResponse<EmailChangeRequestDto>.Fail(SystemMessages.MSG01, new List<string> { "Địa chỉ email mới không hợp lệ." });
        }
        if (reason.Length < 5 || reason.Length > 500)
        {
            return ApiResponse<EmailChangeRequestDto>.Fail(SystemMessages.MSG01, new List<string> { "Lý do đổi email phải từ 5 đến 500 ký tự." });
        }

        var guardian = await _unitOfWork.Repository<Guardian>().Query()
            .Include(g => g.User!).ThenInclude(u => u.UserRoles).ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(g => g.Id == request.GuardianId, ct);

        if (guardian == null || guardian.User == null)
        {
            return ApiResponse<EmailChangeRequestDto>.Fail(SystemMessages.MSG11, new List<string> { "Người giám hộ chưa có tài khoản đăng nhập." });
        }

        var targetUser = guardian.User;
        if (targetUser.Status == AccountStatus.Deactivated)
        {
            return ApiResponse<EmailChangeRequestDto>.Fail(SystemMessages.MSG09, new List<string> { "Tài khoản phụ huynh đang bị vô hiệu hóa." });
        }

        if (string.Equals(targetUser.Email, newEmail, StringComparison.OrdinalIgnoreCase))
        {
            return ApiResponse<EmailChangeRequestDto>.Fail(SystemMessages.MSG01, new List<string> { "Email mới phải khác email hiện tại của phụ huynh." });
        }

        var emailTaken = await _unitOfWork.Users.Query()
            .AnyAsync(u => u.Id != targetUser.Id && u.Status != AccountStatus.Deactivated && u.Email.ToLower() == newEmail.ToLower(), ct);
        if (emailTaken)
        {
            return ApiResponse<EmailChangeRequestDto>.Fail(SystemMessages.MSG09, new List<string> { "Email mới đã được sử dụng cho một tài khoản khác." });
        }

        var hasPending = await _unitOfWork.Repository<EmailChangeRequest>().Query()
            .AnyAsync(r => r.TargetUserId == targetUser.Id && r.Status == EmailChangeRequestStatus.Pending, ct);
        if (hasPending)
        {
            return ApiResponse<EmailChangeRequestDto>.Fail(SystemMessages.MSG09, new List<string> { "Phụ huynh này đang có một yêu cầu đổi email chờ quản trị viên duyệt." });
        }

        var entity = new EmailChangeRequest
        {
            TargetUserId = targetUser.Id,
            GuardianId = guardian.Id,
            OldEmail = targetUser.Email,
            NewEmail = newEmail,
            Reason = reason,
            Status = EmailChangeRequestStatus.Pending,
            RequestedByUserId = staffUserId,
            CreatedAt = DateTime.UtcNow
        };
        await _unitOfWork.Repository<EmailChangeRequest>().AddAsync(entity, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        await _auditService.LogActionAsync(staffUserId, AuditActions.EmailChangeRequestSubmit, nameof(EmailChangeRequest), entity.Id.ToString(),
            new { OldEmail = entity.OldEmail }, new { entity.NewEmail, entity.GuardianId, entity.Reason }, null, ct);

        // Notify active Admins
        var adminIds = await _unitOfWork.Users.Query()
            .Where(u => u.Status == AccountStatus.Active && u.UserRoles.Any(ur => ur.Role.Name == UserRoles.Admin.ToString()))
            .Select(u => u.Id)
            .Distinct()
            .ToListAsync(ct);
        foreach (var adminId in adminIds)
        {
            await _unitOfWork.Repository<Notification>().AddAsync(new Notification
            {
                UserId = adminId,
                Type = "EMAIL_CHANGE_REQUEST",
                Title = "Yêu cầu đổi email Phụ huynh",
                Content = $"Giáo vụ đề xuất đổi email cho phụ huynh {targetUser.FullName} từ {entity.OldEmail} sang {entity.NewEmail}.",
                LinkUrl = "/admin/account-requests?tab=email-change",
                ReferenceKey = $"EMAIL_CHANGE_REQ:{entity.Id}",
                CreatedAt = DateTime.UtcNow
            }, ct);
        }
        await _unitOfWork.SaveChangesAsync(ct);

        return ApiResponse<EmailChangeRequestDto>.Ok(await LoadEmailChangeDtoAsync(entity.Id, ct), "Đã gửi yêu cầu đổi email phụ huynh tới Quản trị viên.");
    }

    public async Task<ApiResponse<PaginatedResult<EmailChangeRequestDto>>> GetMyEmailChangeRequestsPagedAsync(
        int staffUserId,
        int pageIndex = 1,
        int pageSize = 20,
        CancellationToken ct = default)
    {
        pageIndex = Math.Max(1, pageIndex);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = _unitOfWork.Repository<EmailChangeRequest>().Query()
            .AsNoTracking()
            .Include(r => r.TargetUser)
            .Include(r => r.RequestedByUser)
            .Include(r => r.ReviewedByUser)
            .Where(r => r.RequestedByUserId == staffUserId)
            .OrderByDescending(r => r.CreatedAt)
            .ThenByDescending(r => r.Id);

        var total = await query.CountAsync(ct);
        var items = await query.Skip((pageIndex - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return ApiResponse<PaginatedResult<EmailChangeRequestDto>>.Ok(
            new PaginatedResult<EmailChangeRequestDto>(items.Select(MapEmailChangeDto).ToList(), total, pageIndex, pageSize));
    }

    public async Task<ApiResponse<PaginatedResult<EmailChangeRequestDto>>> GetEmailChangeRequestsForReviewPagedAsync(
        string? status,
        string? search = null,
        int pageIndex = 1,
        int pageSize = 20,
        CancellationToken ct = default)
    {
        pageIndex = Math.Max(1, pageIndex);
        pageSize = Math.Clamp(pageSize, 1, 100);
        var query = _unitOfWork.Repository<EmailChangeRequest>().Query()
            .AsNoTracking()
            .Include(r => r.TargetUser)
            .Include(r => r.RequestedByUser)
            .Include(r => r.ReviewedByUser)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(status) && Enum.TryParse<EmailChangeRequestStatus>(status, true, out var parsedStatus))
        {
            query = query.Where(r => r.Status == parsedStatus);
        }
        if (!string.IsNullOrWhiteSpace(search))
        {
            var q = search.Trim().ToLower();
            query = query.Where(r => r.TargetUser.FullName.ToLower().Contains(q)
                                     || r.OldEmail.ToLower().Contains(q)
                                     || r.NewEmail.ToLower().Contains(q));
        }

        var ordered = query.OrderBy(r => r.Status == EmailChangeRequestStatus.Pending ? 0 : 1)
            .ThenByDescending(r => r.CreatedAt)
            .ThenByDescending(r => r.Id);

        var total = await ordered.CountAsync(ct);
        var items = await ordered.Skip((pageIndex - 1) * pageSize).Take(pageSize).ToListAsync(ct);
        return ApiResponse<PaginatedResult<EmailChangeRequestDto>>.Ok(
            new PaginatedResult<EmailChangeRequestDto>(items.Select(MapEmailChangeDto).ToList(), total, pageIndex, pageSize));
    }

    public async Task<ApiResponse<EmailChangeRequestDto>> DecideEmailChangeRequestAsync(
        int adminUserId,
        int requestId,
        DecideEmailChangeRequestDto decision,
        CancellationToken ct = default)
    {
        var req = await _unitOfWork.Repository<EmailChangeRequest>().Query()
            .Include(r => r.TargetUser)
            .FirstOrDefaultAsync(r => r.Id == requestId, ct);

        if (req == null)
        {
            return ApiResponse<EmailChangeRequestDto>.Fail(SystemMessages.MSG11);
        }
        if (req.Status != EmailChangeRequestStatus.Pending)
        {
            return ApiResponse<EmailChangeRequestDto>.Fail(SystemMessages.MSG09, new List<string> { "Yêu cầu đổi email này đã được xử lý." });
        }

        var now = DateTime.UtcNow;
        req.ReviewedByUserId = adminUserId;
        req.ReviewedAt = now;

        if (!decision.Approve)
        {
            var rejectReason = decision.RejectReason?.Trim();
            if (string.IsNullOrWhiteSpace(rejectReason))
            {
                return ApiResponse<EmailChangeRequestDto>.Fail(SystemMessages.MSG01, new List<string> { "Vui lòng nhập lý do từ chối." });
            }
            req.Status = EmailChangeRequestStatus.Rejected;
            req.ReviewNote = rejectReason;
        }
        else
        {
            var emailTaken = await _unitOfWork.Users.Query()
                .AnyAsync(u => u.Id != req.TargetUserId && u.Status != AccountStatus.Deactivated && u.Email.ToLower() == req.NewEmail.ToLower(), ct);
            if (emailTaken)
            {
                return ApiResponse<EmailChangeRequestDto>.Fail(SystemMessages.MSG09, new List<string> { "Email mới hiện đã được sử dụng bởi một tài khoản khác." });
            }

            var sent = await _accountLinks.SendEmailChangeLinkAsync(req.TargetUser, req.NewEmail, ct);
            req.Status = sent ? EmailChangeRequestStatus.Approved : EmailChangeRequestStatus.EmailFailed;
            req.ReviewNote = sent
                ? $"Đã gửi link xác nhận tới {req.NewEmail}."
                : "Đã duyệt nhưng gửi email xác nhận thất bại; có thể gửi lại liên kết.";
        }

        await _auditService.LogActionAsync(adminUserId, AuditActions.EmailChangeRequestDecide, nameof(EmailChangeRequest), req.Id.ToString(),
            new { req.OldEmail }, new { req.NewEmail, Status = req.Status.ToString(), req.ReviewNote }, null, ct);

        await _unitOfWork.Repository<Notification>().AddAsync(new Notification
        {
            UserId = req.RequestedByUserId,
            Type = "EMAIL_CHANGE_DECISION",
            Title = decision.Approve ? "Yêu cầu đổi email Phụ huynh đã được duyệt" : "Yêu cầu đổi email Phụ huynh bị từ chối",
            Content = decision.Approve
                ? $"Quản trị viên đã duyệt đổi email của {req.TargetUser.FullName} sang {req.NewEmail} và gửi liên kết xác nhận."
                : $"Yêu cầu đổi email cho {req.TargetUser.FullName} bị từ chối. Lý do: {req.ReviewNote}",
            LinkUrl = "/office/account-requests?tab=email-change",
            ReferenceKey = $"EMAIL_CHANGE_DONE:{req.Id}",
            CreatedAt = now
        }, ct);

        await _unitOfWork.SaveChangesAsync(ct);
        var dto = await LoadEmailChangeDtoAsync(req.Id, ct);
        return req.Status == EmailChangeRequestStatus.EmailFailed
            ? ApiResponse<EmailChangeRequestDto>.Ok(dto, SystemMessages.MSG59)
            : ApiResponse<EmailChangeRequestDto>.Ok(dto, SystemMessages.MSG08);
    }

    public async Task<ApiResponse<bool>> ResendEmailChangeLinkAsync(int actorUserId, int requestId, CancellationToken ct = default)
    {
        var req = await _unitOfWork.Repository<EmailChangeRequest>().Query()
            .Include(r => r.TargetUser)
            .FirstOrDefaultAsync(r => r.Id == requestId, ct);
        if (req == null)
        {
            return ApiResponse<bool>.Fail(SystemMessages.MSG11);
        }
        if (req.Status is not (EmailChangeRequestStatus.Approved or EmailChangeRequestStatus.EmailFailed))
        {
            return ApiResponse<bool>.Fail(SystemMessages.MSG09, new List<string> { "Chỉ có thể gửi lại liên kết cho yêu cầu đã duyệt và chưa hoàn tất xác nhận." });
        }

        var sent = await _accountLinks.SendEmailChangeLinkAsync(req.TargetUser, req.NewEmail, ct);
        if (!sent)
        {
            return ApiResponse<bool>.Fail(SystemMessages.MSG59);
        }
        req.Status = EmailChangeRequestStatus.Approved;
        req.ReviewNote = $"Đã gửi lại liên kết xác nhận tới {req.NewEmail}.";
        await _auditService.LogActionAsync(actorUserId, AuditActions.UserChangeEmail, nameof(EmailChangeRequest), req.Id.ToString(),
            null, new { ResentTo = req.NewEmail }, null, ct);
        await _unitOfWork.SaveChangesAsync(ct);
        return ApiResponse<bool>.Ok(true, $"Đã gửi lại liên kết xác nhận tới {req.NewEmail}.");
    }

    private async Task<EmailChangeRequestDto> LoadEmailChangeDtoAsync(int id, CancellationToken ct)
    {
        var item = await _unitOfWork.Repository<EmailChangeRequest>().Query()
            .AsNoTracking()
            .Include(r => r.TargetUser)
            .Include(r => r.RequestedByUser)
            .Include(r => r.ReviewedByUser)
            .FirstAsync(r => r.Id == id, ct);
        return MapEmailChangeDto(item);
    }

    private static EmailChangeRequestDto MapEmailChangeDto(EmailChangeRequest r) => new()
    {
        Id = r.Id,
        TargetUserId = r.TargetUserId,
        GuardianId = r.GuardianId,
        TargetFullName = r.TargetUser?.FullName ?? string.Empty,
        OldEmail = r.OldEmail,
        NewEmail = r.NewEmail,
        Reason = r.Reason,
        Status = r.Status.ToString(),
        RequestedByName = r.RequestedByUser?.FullName ?? string.Empty,
        ReviewedByName = r.ReviewedByUser?.FullName,
        ReviewNote = r.ReviewNote,
        CreatedAt = UtcDateTimeHelper.Normalize(r.CreatedAt),
        ReviewedAt = UtcDateTimeHelper.Normalize(r.ReviewedAt),
        CompletedAt = UtcDateTimeHelper.Normalize(r.CompletedAt)
    };

    #endregion
}
