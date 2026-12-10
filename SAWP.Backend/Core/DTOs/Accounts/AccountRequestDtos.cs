using Core.Common;
namespace Core.DTOs;

// UC-67 Create Parent Accounts (OVR-25): Office Staff create the accounts directly; the System Administrator reads the
// list of created accounts. Statuses and check results travel as enum names (e.g. "AccountCreated", "EmailOfStaffAccount").

/// <summary>A guardian record without an account (UC-67 step 2, "Phụ huynh chưa có tài khoản").</summary>
public class GuardianWithoutAccountDto
{
    public int GuardianId { get; set; }
    [VietnameseText]
    public string FullName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? PhoneNumber { get; set; }
    public List<string> Students { get; set; } = new();
    public string CheckResult { get; set; } = string.Empty;
    public string? CheckMessage { get; set; }
    /// <summary>True when every check passed, so Office Staff can select the guardian.</summary>
    public bool CanCreate { get; set; }
}

/// <summary>Result of the automatic checks on one guardian row (UC-67 step 3, E1).</summary>
public class AccountRequestRowCheckDto
{
    public int GuardianId { get; set; }
    [VietnameseText]
    public string FullName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string CheckResult { get; set; } = string.Empty;
    public string? Message { get; set; }
    public bool Passed => CheckResult == "Passed";
}

public class CheckAccountRequestRowsDto
{
    public List<int> GuardianIds { get; set; } = new();
}

/// <summary>UC-67 step 4: the guardians Office Staff confirmed, and where they were selected.</summary>
public class CreateParentAccountsDto
{
    public List<int> GuardianIds { get; set; } = new();
    /// <summary>Manual or Import (UC-09 A4).</summary>
    public string Source { get; set; } = "Manual";
    /// <summary>Which import the rows came from (e.g. the file name).</summary>
    public string? SourceReference { get; set; }
}

/// <summary>One guardian row of a creation of Parent accounts: the step 6 result and the list of created accounts.</summary>
public class ParentAccountRowDto
{
    public int ItemId { get; set; }
    public int CreationId { get; set; }
    public int GuardianId { get; set; }
    [VietnameseText]
    public string GuardianName { get; set; } = string.Empty;
    /// <summary>The guardian record's email at creation time.</summary>
    public string? Email { get; set; }
    /// <summary>The guardian record's email now (it may have been corrected, UC-11 A1).</summary>
    public string? CurrentEmail { get; set; }
    public List<string> Students { get; set; } = new();
    /// <summary>AccountCreated, Active, NotCreated or EmailFailed.</summary>
    public string Status { get; set; } = string.Empty;
    public string? CheckResult { get; set; }
    /// <summary>Why the row was not created, or why its activation email failed.</summary>
    public string? Reason { get; set; }
    public int? CreatedUserId { get; set; }
    /// <summary>The Office Staff member who created the account.</summary>
    [VietnameseText]
    public string CreatedByName { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
    /// <summary>Manual or Import.</summary>
    public string Source { get; set; } = string.Empty;
    public string? SourceReference { get; set; }
}

/// <summary>UC-67 step 6: the counts and the result of every row.</summary>
public class CreateParentAccountsResultDto
{
    public int CreationId { get; set; }
    /// <summary>Accounts created, those whose activation email failed included.</summary>
    public int Created { get; set; }
    public int EmailFailed { get; set; }
    public int NotCreated { get; set; }
    public List<ParentAccountRowDto> Rows { get; set; } = new();
}

/// <summary>UC-67 A2 / UC-11 A1: resend the activation link, optionally to a corrected email address.</summary>
public class ResendActivationDto
{
    public string? Email { get; set; }
}

public class GuardianWithAccountDto
{
    public int GuardianId { get; set; }
    public int UserId { get; set; }
    [VietnameseText]
    public string FullName { get; set; } = string.Empty;
    public string CurrentEmail { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string AccountStatus { get; set; } = string.Empty;
    public List<string> Students { get; set; } = new();
    public bool HasPendingEmailChange { get; set; }
}

public class CreateEmailChangeRequestDto
{
    public int GuardianId { get; set; }
    public string NewEmail { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
}

public class DecideEmailChangeRequestDto
{
    public bool Approve { get; set; }
    public string? RejectReason { get; set; }
}

public class EmailChangeRequestDto
{
    public int Id { get; set; }
    public int TargetUserId { get; set; }
    public int? GuardianId { get; set; }
    public string TargetFullName { get; set; } = string.Empty;
    public string OldEmail { get; set; } = string.Empty;
    public string NewEmail { get; set; } = string.Empty;
    public string Reason { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string RequestedByName { get; set; } = string.Empty;
    public string? ReviewedByName { get; set; }
    public string? ReviewNote { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ReviewedAt { get; set; }
    public DateTime? CompletedAt { get; set; }
}
