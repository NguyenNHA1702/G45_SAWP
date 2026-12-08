using Core.Enums;

namespace Core.Entities;

public class LunchRegistration
{
    public int Id { get; set; }
    public int StudentId { get; set; }
    public virtual Student Student { get; set; } = null!;

    public DateTime Date { get; set; }
    public bool IsActive { get; set; } = true;
    public bool IsWaitlisted { get; set; } = false;
    // Staff note on the registration, e.g. the reason of a restore after the cut-off. Not a diet note: SAWP serves
    // one standard lunch and keeps no diet or allergy data for lunch.
    public string? Remarks { get; set; }
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    // ---- added for WF 2 ----
    public LunchCancellationSource? CancellationSource { get; set; }
    public DateTime? CancelledAt { get; set; }          // UTC
    public int? CancelledByUserId { get; set; }
    public virtual User? CancelledByUser { get; set; }
    public string? CancellationReason { get; set; }     // max 300
}
