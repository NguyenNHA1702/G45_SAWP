namespace Core.Entities;

public class StaffProfile
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public virtual User User { get; set; } = null!;

    // OVR-54: optional; SAWP never invents a value, so each stays empty until the school gives one
    public string? StaffCode { get; set; }
    public string? Position { get; set; }
    public string? Department { get; set; }
    public bool IsHomeroomTeacher { get; set; } = false;
    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;

    public virtual ICollection<Class> HomeroomClasses { get; set; } = new List<Class>();
}
