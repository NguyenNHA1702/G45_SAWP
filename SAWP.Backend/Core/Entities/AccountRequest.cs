using Core.Enums;

namespace Core.Entities;

/// <summary>
/// One creation of Parent accounts by Office Staff (UC-67, OVR-25): who created them, when, and where the guardian rows
/// came from. There is no request and no approval; each row records the outcome for one guardian record.
/// </summary>
public class AccountRequest
{
    public int Id { get; set; }

    /// <summary>The Office Staff member who created the accounts.</summary>
    public int CreatedByUserId { get; set; }
    public virtual User CreatedByUser { get; set; } = null!;

    public AccountRequestSource Source { get; set; } = AccountRequestSource.Manual;

    /// <summary>Which import the rows came from (e.g. the import file name), when <see cref="Source"/> is Import.</summary>
    public string? SourceReference { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public virtual ICollection<AccountRequestItem> Items { get; set; } = new List<AccountRequestItem>();
}
