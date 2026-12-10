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
/// Also: Office Staff change a Parent account's email (BR-69, UC-11 A2), in the last region.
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


    #region Office Staff: change a Parent account's email (UC-11 A2, BR-69, OVR-21)

    /// <summary>Parent accounts (not deactivated) with their guardian record, and the new email of a change not confirmed yet.</summary>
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

        // A change is pending while its confirmation link is open (not used, not expired)
        var userIds = new List<int>();
        foreach (var guardian in guardians)
        {
            userIds.Add(guardian.UserId!.Value);
        }
        var now = DateTime.UtcNow;
        var openLinks = await _unitOfWork.Repository<VerificationToken>().Query()
            .AsNoTracking()
            .Where(t => userIds.Contains(t.UserId)
                        && t.Purpose == VerificationTokenPurpose.EmailChange
                        && t.UsedAt == null
                        && t.ExpiresAt > now)
            .ToListAsync(ct);

        var items = new List<GuardianWithAccountDto>();
        foreach (var guardian in guardians)
        {
            string? pendingNewEmail = null;
            foreach (var link in openLinks)
            {
                if (link.UserId == guardian.UserId)
                {
                    pendingNewEmail = link.NewEmail;
                }
            }

            items.Add(new GuardianWithAccountDto
            {
                GuardianId = guardian.Id,
                UserId = guardian.UserId!.Value,
                FullName = guardian.FullName,
                CurrentEmail = guardian.User?.Email ?? guardian.Email ?? string.Empty,
                PhoneNumber = guardian.PhoneNumber,
                AccountStatus = guardian.User?.Status.ToString() ?? string.Empty,
                Students = StudentLabels(guardian),
                PendingNewEmail = pendingNewEmail
            });
        }

        return ApiResponse<PaginatedResult<GuardianWithAccountDto>>.Ok(
            new PaginatedResult<GuardianWithAccountDto>(items, totalCount, pageIndex, pageSize));
    }

    /// <summary>
    /// UC-11 A2 (BR-69, OVR-21): after confirming the Parent's identity outside SAWP, Office Staff change the account's
    /// email; there is no System Administrator review. The confirmation link goes to the new address, which replaces the
    /// old one (in the guardian record too) only when the link is opened; the old address is then told (MSG340, OVR-63).
    /// Sending again, with the same or another address, replaces the earlier link.
    /// </summary>
    public async Task<ApiResponse<bool>> ChangeParentEmailAsync(int officeStaffUserId, ChangeParentEmailDto request, CancellationToken ct = default)
    {
        var newEmail = request.NewEmail?.Trim() ?? string.Empty;
        if (!EmailAddressRules.IsValid(newEmail))
        {
            return ApiResponse<bool>.Fail(SystemMessages.MSG01, new List<string> { SystemMessages.MSG134.Content });
        }

        var guardian = await _unitOfWork.Repository<Guardian>().Query()
            .Include(g => g.User!).ThenInclude(u => u.UserRoles).ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(g => g.Id == request.GuardianId, ct);
        if (guardian == null || guardian.User == null)
        {
            return ApiResponse<bool>.Fail(SystemMessages.MSG11, new List<string> { ParentHasNoAccountReason });
        }

        var account = guardian.User;
        if (account.Status == AccountStatus.Deactivated)
        {
            return ApiResponse<bool>.Fail(SystemMessages.MSG09, new List<string> { AccountDeactivatedReason });
        }
        if (string.Equals(account.Email, newEmail, StringComparison.OrdinalIgnoreCase))
        {
            return ApiResponse<bool>.Fail(SystemMessages.MSG01, new List<string> { SameEmailReason });
        }

        // BR-64: one enabled account per address; BR-68: never the address of a staff account
        var lower = newEmail.ToLowerInvariant();
        var accountsWithNewEmail = await _unitOfWork.Users.Query()
            .Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
            .Where(u => u.Id != account.Id && u.Status != AccountStatus.Deactivated && u.Email.ToLower() == lower)
            .ToListAsync(ct);
        if (accountsWithNewEmail.Count > 0)
        {
            var message = accountsWithNewEmail.Any(IsStaff) ? SystemMessages.MSG135.Content : SystemMessages.MSG136.Content;
            return ApiResponse<bool>.Fail(SystemMessages.MSG01, new List<string> { message });
        }

        var sent = await _accountLinks.SendEmailChangeLinkAsync(account, newEmail, ct);
        await _auditService.LogActionAsync(officeStaffUserId, AuditActions.UserChangeEmail, nameof(User), account.Id.ToString(),
            new { account.Email }, new { PendingNewEmail = newEmail, GuardianId = guardian.Id, EmailSent = sent }, null, ct);
        await _unitOfWork.SaveChangesAsync(ct);

        if (!sent)
        {
            return ApiResponse<bool>.Fail(SystemMessages.MSG59);
        }
        return ApiResponse<bool>.Ok(true, EmailChangeLinkSentText.Replace(NewEmailPlaceholder, newEmail));
    }

    /// <summary>Texts of the email change, the same as the System Administrator's change of a staff email (UC-53 A2).</summary>
    private const string ParentHasNoAccountReason = "Người giám hộ chưa có tài khoản đăng nhập.";
    private const string AccountDeactivatedReason = "Không thể đổi email của tài khoản đã bị vô hiệu hóa.";
    private const string SameEmailReason = "Email mới phải khác email hiện tại.";
    private const string NewEmailPlaceholder = "{email}";
    private const string EmailChangeLinkSentText = "Đã gửi liên kết xác nhận đổi email tới {email}.";

    #endregion
}
