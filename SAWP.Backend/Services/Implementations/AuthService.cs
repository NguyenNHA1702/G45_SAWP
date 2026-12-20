using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using BCrypt.Net;
using Core.Common;
using Core.Constants;
using Core.DTOs;
using Core.Entities;
using Core.Enums;
using Core.Interfaces;
using System.Net.Mail;
using Core.Configuration;
using Infrastructure.ExternalServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Services.Interfaces;

namespace Services.Implementations;

public class AuthService : IAuthService
{
    /// <summary>Claim that carries <see cref="User.SessionVersion"/> in every login token.</summary>
    public const string SessionVersionClaim = "sv";

    private readonly IUnitOfWork _unitOfWork;
    private readonly IConfiguration _configuration;
    private readonly ILogger<AuthService> _logger;
    private readonly IAccountLinkService _accountLinks;
    private readonly IBackgroundWorkQueue _backgroundWork;
    private readonly IEmailService _emailService;
    private readonly IAuditService _auditService;
    private readonly IMemoryCache _cache;
    private readonly AccountLinkOptions _linkOptions;
    private readonly ISignInAttemptStore _signInAttempts;
    private readonly IClientIpSource _clientIpSource;

    public AuthService(
        IUnitOfWork unitOfWork,
        IConfiguration configuration,
        ILogger<AuthService> logger,
        IAccountLinkService accountLinks,
        IBackgroundWorkQueue backgroundWork,
        IEmailService emailService,
        IAuditService auditService,
        IMemoryCache cache,
        IOptions<AccountLinkOptions> linkOptions,
        ISignInAttemptStore signInAttempts,
        IClientIpSource clientIpSource)
    {
        _unitOfWork = unitOfWork;
        _configuration = configuration;
        _logger = logger;
        _accountLinks = accountLinks;
        _backgroundWork = backgroundWork;
        _emailService = emailService;
        _auditService = auditService;
        _cache = cache;
        _linkOptions = linkOptions.Value;
        _signInAttempts = signInAttempts;
        _clientIpSource = clientIpSource;
    }

    // Reasons stored in the audit log for a refused sign-in (AuditActions.UserLoginFailed). They are kept in the log
    // only: the caller always gets the same MSG02 for the first three.
    private const string LoginFailedUnknownEmail = "UnknownEmail";
    private const string LoginFailedWrongPassword = "WrongPassword";
    private const string LoginFailedNoPasswordYet = "NoPasswordYet"; // Pending Activation, no password set (BR-63)
    private const string LoginFailedAccountNotActive = "AccountNotActive"; // correct password, account not Active (MSG03)
    private const string LoginFailedTooManyFailures = "TooManyFailedSignIns"; // the address is refused for a while (MSG332)

    public async Task<ApiResponse<LoginResponseDto>> LoginAsync(LoginRequestDto request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.Email) || string.IsNullOrWhiteSpace(request.Password))
        {
            return ApiResponse<LoginResponseDto>.Fail(SystemMessages.MSG01);
        }

        // OVR-33 (BR-82): after too many failed sign-ins the email address entered is refused for a while, also with the
        // correct password. The check comes before the account lookup and counts the address as typed, whether or not
        // an account uses it, so the answer never shows whether an account exists. MSG332 gives no time either, so it
        // says nothing about when the lock started or ends.
        bool addressIsLocked = _signInAttempts.IsLocked(request.Email);
        if (addressIsLocked)
        {
            await LogFailedLoginAsync(null, request.Email, LoginFailedTooManyFailures, cancellationToken);
            return ApiResponse<LoginResponseDto>.Fail(SystemMessages.MSG332);
        }

        var user = await _unitOfWork.Users.GetByEmailWithRolesAsync(request.Email, cancellationToken);
        if (user == null)
        {
            // An unknown email costs the same time as a known one: without this check the quicker answer
            // would tell a caller that no account uses this email.
            VerifyAgainstPlaceholderHash(request.Password);
            _signInAttempts.RecordFailedSignIn(request.Email);
            await LogFailedLoginAsync(null, request.Email, LoginFailedUnknownEmail, cancellationToken);
            return ApiResponse<LoginResponseDto>.Fail(SystemMessages.MSG02);
        }

        // BR-01: the password is checked first. An unknown email and a wrong password both get the same MSG02, so a
        // caller without the password never learns whether an account exists or what state it is in. An account
        // waiting for activation has no password yet, so it also gets MSG02 (its holder uses the activation email).
        bool hasPassword = !string.IsNullOrEmpty(user.PasswordHash);
        if (!VerifyPassword(user, request.Password))
        {
            string reason = LoginFailedWrongPassword;
            if (!hasPassword)
            {
                reason = LoginFailedNoPasswordYet;
            }
            _signInAttempts.RecordFailedSignIn(request.Email);
            await LogFailedLoginAsync(user, request.Email, reason, cancellationToken);
            return ApiResponse<LoginResponseDto>.Fail(SystemMessages.MSG02);
        }

        // The password is correct, so the failures counted for this address are forgotten (BR-82)
        _signInAttempts.ClearFailedSignIns(request.Email);

        // BR-01, BR-63: only with the correct password is the holder told that the account is not active (MSG03).
        if (user.Status != AccountStatus.Active)
        {
            await LogFailedLoginAsync(user, request.Email, LoginFailedAccountNotActive, cancellationToken);
            return ApiResponse<LoginResponseDto>.Fail(SystemMessages.MSG03);
        }

        var responseData = BuildLoginResponse(user);
        await _auditService.LogActionAsync(user.Id, AuditActions.UserLogin, nameof(User), user.Id.ToString(),
            null, new { LoggedInAt = DateTime.UtcNow }, null, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return ApiResponse<LoginResponseDto>.Ok(responseData, SystemMessages.MSG05);
    }

    // Writes a refused sign-in to the audit log. The actor is unknown (nobody signed in), so the entry has no user;
    // a known account is named as the entity. The typed email is stored only when it is a valid email address, so a
    // password typed into the email field by mistake never ends up in the log.
    private async Task LogFailedLoginAsync(User? user, string typedEmail, string reason, CancellationToken cancellationToken)
    {
        string? attemptedEmail = null;
        string trimmedEmail = typedEmail.Trim();
        if (EmailAddressRules.IsValid(trimmedEmail))
        {
            attemptedEmail = trimmedEmail;
        }

        string? accountId = null;
        if (user != null)
        {
            accountId = user.Id.ToString();
        }

        await _auditService.LogActionAsync(null, AuditActions.UserLoginFailed, nameof(User), accountId,
            null, new { Email = attemptedEmail, Reason = reason }, null, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<ApiResponse<LoginResponseDto>> ChangePasswordAsync(int userId, ChangePasswordRequestDto request, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(request.CurrentPassword) || string.IsNullOrWhiteSpace(request.NewPassword))
        {
            return ApiResponse<LoginResponseDto>.Fail(SystemMessages.MSG01);
        }

        if (!string.IsNullOrEmpty(request.ConfirmPassword) && request.NewPassword != request.ConfirmPassword)
        {
            return ApiResponse<LoginResponseDto>.Fail(SystemMessages.MSG01, new List<string>
            {
                "Mật khẩu xác nhận không khớp với mật khẩu mới."
            });
        }
        if (string.IsNullOrWhiteSpace(request.ConfirmPassword))
        {
            return ApiResponse<LoginResponseDto>.Fail(SystemMessages.MSG01, new List<string>
            {
                "Vui lòng nhập xác nhận mật khẩu mới."
            });
        }

        // BR-02: Validate new password policy (at least 8 chars, uppercase, lowercase, numeric, special char)
        if (!PasswordPolicy.IsValid(request.NewPassword))
        {
            return ApiResponse<LoginResponseDto>.Fail(SystemMessages.MSG04, new List<string>
            {
                "Mật khẩu phải có ít nhất 8 ký tự, bao gồm chữ hoa, chữ thường, chữ số và ký tự đặc biệt."
            });
        }

        var user = await _unitOfWork.Users.GetByIdWithRolesAsync(userId, cancellationToken);
        if (user == null)
        {
            return ApiResponse<LoginResponseDto>.Fail(SystemMessages.MSG03);
        }

        if (user.Status != AccountStatus.Active)
        {
            await LogFailedPasswordChangeAsync(user, ChangePasswordFailedAccountNotActive, cancellationToken);
            return ApiResponse<LoginResponseDto>.Fail(SystemMessages.MSG03);
        }

        // A wrong current password is logged: with a stolen session, someone may be guessing it
        if (!VerifyPassword(user, request.CurrentPassword))
        {
            await LogFailedPasswordChangeAsync(user, ChangePasswordFailedWrongCurrentPassword, cancellationToken);
            return ApiResponse<LoginResponseDto>.Fail(SystemMessages.MSG02);
        }

        // A temporary password must really be replaced (BR-02, UC-04, BUG-AUTH-07)
        if (request.NewPassword == request.CurrentPassword)
        {
            return ApiResponse<LoginResponseDto>.Fail(SystemMessages.MSG89);
        }

        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
        user.MustChangePassword = false;
        // BR-03: a password change ends the other sessions; this session continues with the new token below
        user.SessionVersion++;
        user.UpdatedAt = DateTime.UtcNow;

        await _auditService.LogActionAsync(userId, AuditActions.UserChangePassword, nameof(User), user.Id.ToString(),
            null, new { ChangedAt = user.UpdatedAt }, null, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return ApiResponse<LoginResponseDto>.Ok(BuildLoginResponse(user), SystemMessages.MSG46);
    }

    // Reasons stored for a refused own password change (AuditActions.UserChangePasswordFailed). Input errors (empty
    // fields, weak or repeated new password) are not logged: they say nothing about who is using the session.
    private const string ChangePasswordFailedWrongCurrentPassword = "WrongCurrentPassword";
    private const string ChangePasswordFailedAccountNotActive = "AccountNotActive";

    private async Task LogFailedPasswordChangeAsync(User user, string reason, CancellationToken cancellationToken)
    {
        await _auditService.LogActionAsync(user.Id, AuditActions.UserChangePasswordFailed, nameof(User), user.Id.ToString(),
            null, new { Reason = reason }, null, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    // Results stored for a "forgot password" request (AuditActions.UserPasswordLinkRequest). The caller always gets
    // the same answer whatever the result (MSG56), except for the request limit (MSG58) and the Email Service (MSG59).
    private const string LinkRequestLinkSent = "LinkSent"; // a link is being emailed in the background
    private const string LinkRequestNoAccount = "NoAccount"; // no account that is not disabled uses the email
    private const string LinkRequestNoLinkForAccount = "NoLinkForAccount"; // System Administrator account (BR-04)
    private const string LinkRequestTooManyRequests = "TooManyRequests"; // MSG58, limit per email address
    private const string LinkRequestTooManyFromClient = "TooManyRequestsFromClient"; // MSG58, limit per client address
    private const string LinkRequestEmailServiceDown = "EmailServiceDown"; // MSG59

    // Writes the "forgot password" request to the audit log. Nobody is signed in, so the entry has no user. Every
    // path that answers MSG56 writes exactly one entry, so the response time does not depend on the result.
    private async Task LogPasswordLinkRequestAsync(string email, User? user, string result, CancellationToken cancellationToken)
    {
        string? accountId = null;
        if (user != null)
        {
            accountId = user.Id.ToString();
        }

        await _auditService.LogActionAsync(null, AuditActions.UserPasswordLinkRequest, nameof(User), accountId,
            null, new { Email = email, Result = result }, null, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    public async Task<ApiResponse<bool>> RequestPasswordLinkAsync(ForgotPasswordRequestDto request, CancellationToken cancellationToken = default)
    {
        var email = request.Email?.Trim() ?? string.Empty;
        if (!EmailAddressRules.IsValid(email))
        {
            return ApiResponse<bool>.Fail(SystemMessages.MSG01); // E1
        }

        // OVR-33 (BR-04): limit per client address, whatever email addresses it names. Without a known address
        // (no request, e.g. a test) only the limit per email address below applies.
        string? clientAddress = _clientIpSource.GetClientIp();
        if (clientAddress != null)
        {
            var window = TimeSpan.FromMinutes(_linkOptions.RequestWindowMinutes);
            bool clientWithinLimit = _signInAttempts.TryCountLinkRequestFromClient(
                clientAddress, _linkOptions.MaxRequestsPerClientPerWindow, window);
            if (!clientWithinLimit)
            {
                await LogPasswordLinkRequestAsync(email, null, LinkRequestTooManyFromClient, cancellationToken);
                return ApiResponse<bool>.Fail(SystemMessages.MSG58);
            }
        }

        // E5: limit per email address entered, whether or not it is registered
        if (!TryCountLinkRequest(email))
        {
            await LogPasswordLinkRequestAsync(email, null, LinkRequestTooManyRequests, cancellationToken);
            return ApiResponse<bool>.Fail(SystemMessages.MSG58);
        }

        // E2: while the Email Service is down every request gets MSG59, so the answer never depends on the address
        if (!await _emailService.IsAvailableAsync(cancellationToken))
        {
            await LogPasswordLinkRequestAsync(email, null, LinkRequestEmailServiceDown, cancellationToken);
            return ApiResponse<bool>.Fail(SystemMessages.MSG59);
        }

        var normalized = email.ToLowerInvariant();
        var user = await _unitOfWork.Users.Query()
            .Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
            .Where(u => u.Email.ToLower() == normalized && u.Status != AccountStatus.Deactivated)
            .OrderByDescending(u => u.Id)
            .FirstOrDefaultAsync(cancellationToken);

        // A4 / BR-04: no link for System Administrator accounts or accounts that cannot sign in; same answer (MSG56).
        // The link is created and emailed after the response: doing it here would make the answer slower for a
        // registered address, which tells a caller that it is registered. A failed send is only logged (E2).
        string result;
        if (user == null)
        {
            result = LinkRequestNoAccount;
        }
        else if (IsAdministrator(user))
        {
            result = LinkRequestNoLinkForAccount;
        }
        else
        {
            // The query above leaves out Disabled accounts, so this account is Pending Activation or Active
            result = LinkRequestLinkSent;
            var userId = user.Id;
            _backgroundWork.Enqueue($"password link for user {userId}", (services, ct) => SendPasswordLinkAsync(services, userId, ct));
        }

        await LogPasswordLinkRequestAsync(email, user, result, cancellationToken);
        return ApiResponse<bool>.Ok(true, SystemMessages.MSG56);
    }

    /// <summary>Background part of UC-06 step 4: reloads the account (it may have changed) and emails the right link.</summary>
    public static async Task SendPasswordLinkAsync(IServiceProvider services, int userId, CancellationToken ct)
    {
        var unitOfWork = services.GetRequiredService<IUnitOfWork>();
        var links = services.GetRequiredService<IAccountLinkService>();
        var user = await unitOfWork.Users.Query()
            .Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
            .FirstOrDefaultAsync(u => u.Id == userId, ct);
        if (user == null || IsAdministrator(user))
        {
            return;
        }

        if (user.Status == AccountStatus.PendingActivation)
        {
            await links.SendActivationLinkAsync(user, ct); // UC-06 A3, BR-63
        }
        else if (user.Status == AccountStatus.Active)
        {
            await links.SendRecoveryLinkAsync(user, ct);
        }
    }

    public async Task<ApiResponse<PasswordLinkCheckResultDto>> CheckPasswordLinkAsync(PasswordLinkCheckRequestDto request, CancellationToken cancellationToken = default)
    {
        var token = await FindPasswordLinkAsync(request.Token, cancellationToken);
        if (token == null)
        {
            await LogRejectedLinkAsync(request.Token, LinkStepOpen, cancellationToken);
            return ApiResponse<PasswordLinkCheckResultDto>.Fail(SystemMessages.MSG57); // E3
        }

        // Opening the page does not use the link (UC-06 step 6)
        return ApiResponse<PasswordLinkCheckResultDto>.Ok(new PasswordLinkCheckResultDto { Purpose = token.Purpose.ToString() });
    }

    public async Task<ApiResponse<bool>> SetPasswordWithLinkAsync(SetPasswordWithLinkRequestDto request, CancellationToken cancellationToken = default)
    {
        var token = await FindPasswordLinkAsync(request.Token, cancellationToken);
        if (token == null)
        {
            await LogRejectedLinkAsync(request.Token, LinkStepUse, cancellationToken);
            return ApiResponse<bool>.Fail(SystemMessages.MSG57); // E3
        }

        if (request.NewPassword != request.ConfirmPassword || !PasswordPolicy.IsValid(request.NewPassword))
        {
            return ApiResponse<bool>.Fail(SystemMessages.MSG04); // E4
        }

        var user = token.User;
        var now = DateTime.UtcNow;
        var activating = token.Purpose == VerificationTokenPurpose.Activation;

        user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
        user.MustChangePassword = false;
        user.SessionVersion++; // step 9: all active sessions end
        user.EmailVerifiedAt ??= now; // the link reached this address (BR-64)
        if (activating)
        {
            user.Status = AccountStatus.Active; // A3, BR-63
        }
        user.UpdatedAt = now;

        // The link is used; any other open activation or recovery link of the account ends too
        token.UsedAt = now;
        var others = await _unitOfWork.Repository<VerificationToken>().Query()
            .Where(t => t.UserId == user.Id && t.Id != token.Id && t.UsedAt == null && t.ExpiresAt > now
                        && (t.Purpose == VerificationTokenPurpose.Activation || t.Purpose == VerificationTokenPurpose.PasswordRecovery))
            .ToListAsync(cancellationToken);
        foreach (var other in others)
        {
            other.ExpiresAt = now;
        }

        await _auditService.LogActionAsync(user.Id,
            activating ? AuditActions.UserActivateByLink : AuditActions.UserRecoverPassword,
            nameof(User), user.Id.ToString(), null, new { At = now }, null, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return ApiResponse<bool>.Ok(true, SystemMessages.MSG46); // step 10
    }

    public async Task<ApiResponse<bool>> LogoutAsync(int userId, CancellationToken cancellationToken = default)
    {
        var user = await _unitOfWork.Users.GetByIdWithRolesAsync(userId, cancellationToken);
        if (user == null)
        {
            return ApiResponse<bool>.Fail(SystemMessages.MSG07);
        }

        user.SessionVersion++;
        user.UpdatedAt = DateTime.UtcNow;
        await _auditService.LogActionAsync(userId, AuditActions.UserLogout, nameof(User), user.Id.ToString(),
            null, new { LoggedOutAt = user.UpdatedAt }, null, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        return ApiResponse<bool>.Ok(true, SystemMessages.MSG06);
    }

    public async Task<ApiResponse<EmailChangeLinkCheckResultDto>> CheckEmailChangeLinkAsync(string rawToken, CancellationToken cancellationToken = default)
    {
        var token = await FindEmailChangeLinkAsync(rawToken, cancellationToken);
        if (token == null)
        {
            await LogRejectedLinkAsync(rawToken, LinkStepOpen, cancellationToken);
            return ApiResponse<EmailChangeLinkCheckResultDto>.Fail(SystemMessages.MSG57);
        }

        return ApiResponse<EmailChangeLinkCheckResultDto>.Ok(new EmailChangeLinkCheckResultDto
        {
            CurrentEmail = token.User.Email,
            NewEmail = token.NewEmail!,
            FullName = token.User.FullName
        });
    }

    public async Task<ApiResponse<bool>> ConfirmEmailChangeAsync(string rawToken, CancellationToken cancellationToken = default)
    {
        var token = await FindEmailChangeLinkAsync(rawToken, cancellationToken);
        if (token == null)
        {
            await LogRejectedLinkAsync(rawToken, LinkStepUse, cancellationToken);
            return ApiResponse<bool>.Fail(SystemMessages.MSG57);
        }

        var user = token.User;
        var newEmail = token.NewEmail!.Trim();
        var oldEmail = user.Email;

        var emailTaken = await _unitOfWork.Users.Query()
            .AnyAsync(u => u.Id != user.Id && u.Status != AccountStatus.Deactivated && u.Email.ToLower() == newEmail.ToLower(), cancellationToken);
        if (emailTaken)
        {
            return ApiResponse<bool>.Fail(SystemMessages.MSG09, new List<string> { "Email mới hiện đã được sử dụng bởi tài khoản khác." });
        }

        var now = DateTime.UtcNow;
        user.Email = newEmail;
        user.EmailVerifiedAt = now;
        user.SessionVersion++;
        user.UpdatedAt = now;

        if (user.Guardian != null)
        {
            user.Guardian.Email = newEmail;
        }
        else
        {
            var guardian = await _unitOfWork.Repository<Guardian>().Query()
                .FirstOrDefaultAsync(g => g.UserId == user.Id, cancellationToken);
            if (guardian != null)
            {
                guardian.Email = newEmail;
            }
        }

        token.UsedAt = now;
        // Every open link of the account ends, whatever its purpose: activation and recovery links were sent to the old
        // address, which may be a mistyped one, so whoever holds them must not be able to use the account
        var others = await _unitOfWork.Repository<VerificationToken>().Query()
            .Where(t => t.UserId == user.Id && t.Id != token.Id && t.UsedAt == null && t.ExpiresAt > now)
            .ToListAsync(cancellationToken);
        var hadOpenActivationLink = others.Any(t => t.Purpose == VerificationTokenPurpose.Activation);
        foreach (var other in others)
        {
            other.ExpiresAt = now;
        }

        await _auditService.LogActionAsync(user.Id, AuditActions.UserChangeEmail, nameof(User), user.Id.ToString(),
            new { Email = oldEmail }, new { Email = newEmail, Confirmed = true }, null, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        // OVR-63 (MSG340): the old address is told that the school changed the sign-in email, so that a holder who did
        // not ask for it can contact the school. A notice that cannot be sent does not undo the change; whether it was
        // sent is in the audit log.
        var noticeSent = await _accountLinks.SendEmailChangedNoticeAsync(user, oldEmail, now, cancellationToken);
        await _auditService.LogActionAsync(user.Id, AuditActions.UserEmailChangeNotice, nameof(User), user.Id.ToString(),
            null, new { To = oldEmail, Sent = noticeSent }, null, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);

        // An account that was still waiting for activation gets a new activation link, at the new address
        if (hadOpenActivationLink)
        {
            await _accountLinks.SendActivationLinkAsync(user, cancellationToken);
        }

        return ApiResponse<bool>.Ok(true, "Đã xác nhận thay đổi email đăng nhập thành công.");
    }

    private async Task<VerificationToken?> FindEmailChangeLinkAsync(string rawToken, CancellationToken ct)
    {
        var token = await _accountLinks.FindUsableAsync(rawToken, ct);
        if (token == null
            || token.Purpose != VerificationTokenPurpose.EmailChange
            || string.IsNullOrWhiteSpace(token.NewEmail)
            || token.User.Status == AccountStatus.Deactivated)
        {
            return null;
        }
        return token;
    }

    // Where a refused link was met: opening its page, or submitting the form (new password, email change)
    private const string LinkStepOpen = "Open";
    private const string LinkStepUse = "Use";

    // Why a link was refused (AuditActions.UserLinkRejected). The caller always gets the same MSG57.
    private const string LinkRejectedUnknown = "UnknownLink"; // no link has this value (mistyped, cut off or made up)
    private const string LinkRejectedAlreadyUsed = "AlreadyUsed";
    private const string LinkRejectedExpired = "Expired";
    private const string LinkRejectedNotForThisAccount = "NotForThisAccount"; // e.g. the account was disabled or activated since

    // Writes a refused link to the audit log, with the reason and, when the link exists, its account and purpose.
    // The link value itself is never stored: an unused one could still be valid for another page.
    private async Task LogRejectedLinkAsync(string rawToken, string step, CancellationToken cancellationToken)
    {
        var token = await _accountLinks.FindAnyAsync(rawToken, cancellationToken);
        string reason;
        string? purpose = null;
        string? accountId = null;
        if (token == null)
        {
            reason = LinkRejectedUnknown;
        }
        else
        {
            purpose = token.Purpose.ToString();
            accountId = token.UserId.ToString();
            if (token.UsedAt != null)
            {
                reason = LinkRejectedAlreadyUsed;
            }
            else if (token.ExpiresAt <= DateTime.UtcNow)
            {
                reason = LinkRejectedExpired;
            }
            else
            {
                reason = LinkRejectedNotForThisAccount;
            }
        }

        await _auditService.LogActionAsync(null, AuditActions.UserLinkRejected, nameof(User), accountId,
            null, new { Purpose = purpose, Step = step, Reason = reason }, null, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
    }

    /// <summary>An activation or recovery link that may still be used: unused, unexpired, and for an account in the matching state.</summary>
    private async Task<VerificationToken?> FindPasswordLinkAsync(string rawToken, CancellationToken ct)
    {
        var token = await _accountLinks.FindUsableAsync(rawToken, ct);
        if (token == null || IsAdministrator(token.User))
        {
            return null;
        }

        return token.Purpose switch
        {
            VerificationTokenPurpose.Activation when token.User.Status == AccountStatus.PendingActivation => token,
            VerificationTokenPurpose.PasswordRecovery when token.User.Status == AccountStatus.Active => token,
            _ => null
        };
    }

    private sealed class LinkRequestCounter
    {
        public int Count;
    }

    /// <summary>Counts a link request for the address entered; false once the limit for the current window is reached.</summary>
    private bool TryCountLinkRequest(string email)
    {
        var key = "password-link-requests:" + email.ToLowerInvariant();
        // The window starts at the first request; later requests do not extend it
        var counter = _cache.GetOrCreate(key, entry =>
        {
            entry.AbsoluteExpirationRelativeToNow = TimeSpan.FromMinutes(_linkOptions.RequestWindowMinutes);
            return new LinkRequestCounter();
        })!;
        return Interlocked.Increment(ref counter.Count) <= _linkOptions.MaxRequestsPerWindow;
    }

    private static bool IsAdministrator(User user) =>
        user.UserRoles.Any(ur => ur.Role != null && ur.Role.Name.Equals(UserRoles.Admin.ToString(), StringComparison.OrdinalIgnoreCase));

    private LoginResponseDto BuildLoginResponse(User user)
    {
        var roles = user.UserRoles.Where(ur => ur.Role != null).Select(ur => ur.Role.Name).ToList();
        if (roles.Count == 0)
        {
            roles.Add("Parent"); // Default role if not explicitly assigned
        }

        int expiresHours = int.TryParse(_configuration["Jwt:ExpiresHours"], out int h) ? h : 8;
        var expiresAt = DateTime.UtcNow.AddHours(expiresHours);
        return new LoginResponseDto
        {
            Token = GenerateJwtToken(user, roles, expiresAt),
            Email = user.Email,
            FullName = user.FullName,
            Roles = roles,
            ExpiresAt = expiresAt,
            MustChangePassword = user.MustChangePassword
        };
    }

    // Checks a password against the stored BCrypt hash. A stored value that is not a BCrypt hash never
    // matches: it is a data error (e.g. a password written to the database as plain text), so it is logged.
    private bool VerifyPassword(User user, string password)
    {
        if (string.IsNullOrEmpty(user.PasswordHash))
        {
            // No usable password yet (Pending Activation, BR-63). The check still runs once, against a placeholder,
            // so this answer takes as long as a wrong password and does not show that the account has no password.
            VerifyAgainstPlaceholderHash(password);
            return false;
        }

        try
        {
            return BCrypt.Net.BCrypt.Verify(password, user.PasswordHash);
        }
        catch (Exception ex) when (ex is SaltParseException or ArgumentException)
        {
            _logger.LogWarning("User {UserId} has a stored password that is not a BCrypt hash; the password was rejected.", user.Id);
            return false;
        }
    }

    // A BCrypt hash of a random value, made once with the same work factor as real passwords
    // (BCrypt.HashPassword's default). Checking a password against it costs as long as a real check
    // and never succeeds, because nobody knows the random value.
    private static readonly Lazy<string> PlaceholderPasswordHash = new Lazy<string>(CreatePlaceholderPasswordHash);

    private static string CreatePlaceholderPasswordHash()
    {
        string randomValue = Guid.NewGuid().ToString();
        return BCrypt.Net.BCrypt.HashPassword(randomValue);
    }

    // Spends the time of one password check when there is no real hash to check against (unknown email,
    // account without a password), so the response time does not tell those cases apart. The result is ignored.
    private static void VerifyAgainstPlaceholderHash(string password)
    {
        BCrypt.Net.BCrypt.Verify(password, PlaceholderPasswordHash.Value);
    }

    private string GenerateJwtToken(User user, List<string> roles, DateTime expiresAt)
    {
        var secretKey = _configuration["Jwt:Key"] ?? throw new InvalidOperationException("Jwt:Key is not configured.");
        var issuer = _configuration["Jwt:Issuer"] ?? "SAWP.Backend";
        var audience = _configuration["Jwt:Audience"] ?? "SAWP.Client";

        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(secretKey));
        var creds = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);

        var claims = new List<Claim>
        {
            new(ClaimTypes.NameIdentifier, user.Id.ToString()),
            new("id", user.Id.ToString()),
            new("fullName", user.FullName),
            new(ClaimTypes.Email, user.Email),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString()),
            new(SessionVersionClaim, user.SessionVersion.ToString())
        };

        if (user.StaffProfile != null)
        {
            claims.Add(new Claim("staffId", user.StaffProfile.Id.ToString()));
            claims.Add(new Claim("staffCode", user.StaffProfile.StaffCode));
        }

        if (user.Guardian != null)
        {
            claims.Add(new Claim("guardianId", user.Guardian.Id.ToString()));
        }

        foreach (var role in roles)
        {
            claims.Add(new Claim(ClaimTypes.Role, role));
        }

        var tokenDescriptor = new SecurityTokenDescriptor
        {
            Subject = new ClaimsIdentity(claims),
            Expires = expiresAt,
            Issuer = issuer,
            Audience = audience,
            SigningCredentials = creds
        };

        var tokenHandler = new JwtSecurityTokenHandler();
        var token = tokenHandler.CreateToken(tokenDescriptor);
        return tokenHandler.WriteToken(token);
    }

    public async Task<ApiResponse<UserProfileDto>> GetProfileAsync(int userId, CancellationToken ct = default)
    {
        var user = await _unitOfWork.Users.Query()
            .AsNoTracking()
            .AsSplitQuery()
            .Include(u => u.UserRoles).ThenInclude(ur => ur.Role)
            .Include(u => u.StaffProfile)!.ThenInclude(sp => sp!.HomeroomClasses)
            .Include(u => u.Guardian)!.ThenInclude(g => g!.StudentGuardians).ThenInclude(sg => sg.Student).ThenInclude(s => s.ClassAssignments).ThenInclude(ca => ca.Class)
            .FirstOrDefaultAsync(u => u.Id == userId, ct);

        if (user == null)
        {
            return ApiResponse<UserProfileDto>.Fail(SystemMessages.MSG07);
        }

        var dto = new UserProfileDto
        {
            UserId = user.Id,
            FullName = user.FullName,
            Email = user.Email,
            PhoneNumber = user.PhoneNumber,
            IsActive = user.Status == AccountStatus.Active,
            CreatedAt = UtcDateTimeHelper.Normalize(user.CreatedAt),
            Roles = user.UserRoles.Where(ur => ur.Role != null).Select(ur => ur.Role.Name).ToList()
        };

        if (user.StaffProfile != null)
        {
            var homeroomClass = user.StaffProfile.HomeroomClasses.FirstOrDefault(c => c.Status == "Active");
            dto.StaffProfile = new StaffProfileDetailDto
            {
                // Empty when the school gave none (OVR-54)
                StaffCode = user.StaffProfile.StaffCode ?? string.Empty,
                Department = user.StaffProfile.Department ?? string.Empty,
                Position = user.StaffProfile.Position ?? string.Empty,
                IsHomeroomTeacher = user.StaffProfile.IsHomeroomTeacher,
                HomeroomClassName = homeroomClass?.ClassName
            };
        }

        if (user.Guardian != null)
        {
            dto.GuardianProfile = new GuardianProfileDetailDto
            {
                Occupation = user.Guardian.Occupation,
                Address = user.Guardian.Address,
                Children = user.Guardian.StudentGuardians
                    .Where(sg => sg.Student != null && sg.ManagesInApp) // OVR-12: only the children this Parent manages
                    .Select(sg =>
                    {
                        var activeClass = sg.Student.ClassAssignments.FirstOrDefault(ca => ca.IsActive)?.Class;
                        return new LinkedChildSummaryDto
                        {
                            StudentId = sg.Student.Id,
                            StudentCode = sg.Student.StudentCode,
                            FullName = sg.Student.FullName,
                            Gender = sg.Student.Gender,
                            DateOfBirth = sg.Student.DateOfBirth,
                            AvatarUrl = sg.Student.AvatarUrl,
                            Status = sg.Student.Status,
                            CurrentClassId = activeClass?.Id,
                            CurrentClassName = activeClass?.ClassName,
                            Grade = activeClass?.Grade,
                            Relationship = sg.Relationship.ToVietnamese(),
                            IsPrimaryContact = sg.IsPrimaryContact
                        };
                    }).ToList()
            };
        }

        return ApiResponse<UserProfileDto>.Ok(dto);
    }

    /// <summary>Refusal of a Parent's profile save that empties the address (OVR-15: a guardian always has one).</summary>
    private const string AddressRequiredText = "Vui lòng nhập địa chỉ.";

    public async Task<ApiResponse<UserProfileDto>> UpdateProfileAsync(int userId, UpdateProfileRequestDto request, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(request.FullName))
        {
            return ApiResponse<UserProfileDto>.Fail(SystemMessages.MSG01);
        }

        var fullNameErr = StudentValidationHelper.ValidateFullName(request.FullName, "họ và tên");
        if (fullNameErr != null)
        {
            return ApiResponse<UserProfileDto>.Fail(SystemMessages.MSG01, new List<string> { fullNameErr });
        }

        if (!string.IsNullOrWhiteSpace(request.PhoneNumber) && !StudentValidationHelper.IsValidPhone(request.PhoneNumber))
        {
            return ApiResponse<UserProfileDto>.Fail(SystemMessages.MSG01, new List<string> { "Số điện thoại không hợp lệ (cần gồm 10 chữ số và bắt đầu bằng số 0)." });
        }

        if (!string.IsNullOrWhiteSpace(request.Email) && !EmailAddressRules.IsValid(request.Email))
        {
            return ApiResponse<UserProfileDto>.Fail(SystemMessages.MSG01, new List<string> { "Email không hợp lệ." });
        }

        var user = await _unitOfWork.Users.Query()
            .Include(u => u.Guardian)
            .FirstOrDefaultAsync(u => u.Id == userId, ct);

        if (user == null)
        {
            return ApiResponse<UserProfileDto>.Fail(SystemMessages.MSG07);
        }

        if (user.Guardian != null)
        {
            if (request.Address != null)
            {
                // OVR-15: a guardian record always has an address, so an emptied box is refused instead of ignored
                if (string.IsNullOrWhiteSpace(request.Address))
                {
                    return ApiResponse<UserProfileDto>.Fail(SystemMessages.MSG01, new List<string> { AddressRequiredText });
                }
                if (StudentValidationHelper.ContainsHtmlTags(request.Address))
                {
                    return ApiResponse<UserProfileDto>.Fail(SystemMessages.MSG01, new List<string> { "Địa chỉ không được chứa thẻ HTML hoặc ký tự '<', '>'." });
                }
                if (request.Address.Trim().Length > 250)
                {
                    return ApiResponse<UserProfileDto>.Fail(SystemMessages.MSG01, new List<string> { "Địa chỉ không được vượt quá 250 ký tự." });
                }
            }

            if (request.Occupation != null)
            {
                if (StudentValidationHelper.ContainsHtmlTags(request.Occupation))
                {
                    return ApiResponse<UserProfileDto>.Fail(SystemMessages.MSG01, new List<string> { "Nghề nghiệp không được chứa thẻ HTML hoặc ký tự '<', '>'." });
                }
                if (request.Occupation.Trim().Length > 100)
                {
                    return ApiResponse<UserProfileDto>.Fail(SystemMessages.MSG01, new List<string> { "Nghề nghiệp không được vượt quá 100 ký tự." });
                }
            }
        }

        // OVR-16: stored as typed, trimmed only; ValidateFullName above refuses repeated spaces instead of collapsing them
        user.FullName = request.FullName.Trim();
        // The phone is optional for every account (a Parent is reached by the sign-in email too, OVR-15):
        // not sent (null) keeps it, as an older web client sends nothing; an empty box clears it.
        if (request.PhoneNumber != null)
        {
            user.PhoneNumber = string.IsNullOrWhiteSpace(request.PhoneNumber) ? null : request.PhoneNumber.Trim();
        }
        if (!string.IsNullOrWhiteSpace(request.Email)
            && !string.Equals(request.Email.Trim(), user.Email, StringComparison.OrdinalIgnoreCase))
        {
            // BR-69 (BUG-SEC-05): users cannot change their own login email
            return ApiResponse<UserProfileDto>.Fail(
                SystemMessages.MSG10,
                new List<string> { "Bạn không thể tự thay đổi địa chỉ email đăng nhập. Vui lòng liên hệ nhà trường để được hỗ trợ." });
        }
        user.UpdatedAt = DateTime.UtcNow;

        if (user.Guardian != null)
        {
            var oldGuardianValues = GuardianContactValues.Of(user.Guardian);

            // Keep the linked guardian record's contact details in step with the Parent's own profile, as before
            // they moved to the guardian record. TODO SSAWP-154: decide whether Parents may still edit them.
            user.Guardian.FullName = user.FullName;
            user.Guardian.PhoneNumber = user.PhoneNumber;
            if (request.Address != null) user.Guardian.Address = request.Address.Trim();
            // The occupation is optional: an empty box clears it
            if (request.Occupation != null) user.Guardian.Occupation = string.IsNullOrWhiteSpace(request.Occupation) ? null : request.Occupation.Trim();

            // BR-11: a Parent's change of their guardian record is audited like the school's (UC-10 A6 reads it)
            var newGuardianValues = GuardianContactValues.Of(user.Guardian);
            if (newGuardianValues != oldGuardianValues)
            {
                await _auditService.LogActionAsync(user.Id, AuditActions.GuardianContactUpdate, nameof(Guardian), user.Guardian.Id.ToString(),
                    oldGuardianValues, newGuardianValues, null, ct);
            }
        }

        await _unitOfWork.SaveChangesAsync(ct);

        var freshProfile = await GetProfileAsync(userId, ct);
        if (!freshProfile.Success || freshProfile.Data == null)
        {
            return freshProfile;
        }

        return ApiResponse<UserProfileDto>.Ok(freshProfile.Data, SystemMessages.MSG47);
    }
}
