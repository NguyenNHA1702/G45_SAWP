using Core.Common;
using System.ComponentModel.DataAnnotations;

namespace Core.DTOs;

public class LoginRequestDto
{
    // OVR-09: users sign in with their email address; there is no username.
    [Required(ErrorMessage = "Vui lòng nhập email.")]
    public string Email { get; set; } = string.Empty;
    [Required(ErrorMessage = "Vui lòng nhập mật khẩu.")]
    public string Password { get; set; } = string.Empty;
}

public class ChangePasswordRequestDto
{
    [Required(ErrorMessage = "Vui lòng nhập mật khẩu hiện tại.")]
    public string CurrentPassword { get; set; } = string.Empty;
    [Required(ErrorMessage = "Vui lòng nhập mật khẩu mới.")]
    public string NewPassword { get; set; } = string.Empty;
    [Required(ErrorMessage = "Vui lòng nhập xác nhận mật khẩu mới.")]
    public string ConfirmPassword { get; set; } = string.Empty;
}

public class LoginResponseDto
{
    public string Token { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    [VietnameseText]
    public string FullName { get; set; } = string.Empty;
    public List<string> Roles { get; set; } = new();
    public DateTime ExpiresAt { get; set; }

    /// <summary>True while the account still has the temporary password set by the deployment operator: the client must open Change Password first (UC-04, BR-80).</summary>
    public bool MustChangePassword { get; set; }
}

/// <summary>UC-06 step 2: request a recovery (or activation) link.</summary>
public class ForgotPasswordRequestDto
{
    public string Email { get; set; } = string.Empty;
}

/// <summary>UC-06 step 6: check the link when its page opens; does not use it.</summary>
public class PasswordLinkCheckRequestDto
{
    public string Token { get; set; } = string.Empty;
}

public class PasswordLinkCheckResultDto
{
    /// <summary>"Activation" or "PasswordRecovery".</summary>
    public string Purpose { get; set; } = string.Empty;
}

/// <summary>UC-06 steps 7-8: set a new password with the link.</summary>
public class SetPasswordWithLinkRequestDto
{
    public string Token { get; set; } = string.Empty;
    public string NewPassword { get; set; } = string.Empty;
    public string ConfirmPassword { get; set; } = string.Empty;
}

public class EmailChangeLinkTokenDto
{
    public string Token { get; set; } = string.Empty;
}

public class EmailChangeLinkCheckResultDto
{
    public string CurrentEmail { get; set; } = string.Empty;
    public string NewEmail { get; set; } = string.Empty;
    [VietnameseText]
    public string FullName { get; set; } = string.Empty;
}
