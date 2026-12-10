using Core.Enums;

namespace Core.Entities;

/// <summary>One guardian record in a creation of Parent accounts. Each row is checked and created on its own (BR-67).</summary>
public class AccountRequestItem
{
    public int Id { get; set; }

    public int AccountRequestId { get; set; }
    public virtual AccountRequest AccountRequest { get; set; } = null!;

    public int GuardianId { get; set; }
    public virtual Guardian Guardian { get; set; } = null!;

    /// <summary>The guardian record's email at creation time.</summary>
    public string? Email { get; set; }

    public AccountRequestCheckResult? CheckResult { get; set; }
    public AccountRequestItemStatus Status { get; set; } = AccountRequestItemStatus.NotCreated;

    /// <summary>Why the row was not created, or why its activation email failed.</summary>
    public string? Reason { get; set; }

    /// <summary>The Parent account created for this row.</summary>
    public int? CreatedUserId { get; set; }
    public virtual User? CreatedUser { get; set; }
}
