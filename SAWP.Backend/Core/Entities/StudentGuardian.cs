using Core.Enums;

namespace Core.Entities;

/// <summary>
/// One contact of a student (BR-12). OVR-12 (BR-12, BR-13): a student may have several contacts in calling order;
/// order 1 is the primary contact. At most one link per student manages the child in the app: only that guardian's
/// Parent account sees the child and is notified about it (see <c>ParentScope</c>).
/// </summary>
public class StudentGuardian
{
    public int StudentId { get; set; }
    public virtual Student Student { get; set; } = null!;

    public int GuardianId { get; set; }
    public virtual Guardian Guardian { get; set; } = null!;

    public RelationshipTypes Relationship { get; set; } = RelationshipTypes.Guardian;
    public bool IsPrimaryContact { get; set; } = false;

    /// <summary>Calling order for the school (1 = called first, the primary contact). Unique per student.</summary>
    public int ContactOrder { get; set; } = 1;

    /// <summary>"Quản lý trên ứng dụng": this guardian's Parent account manages the child. At most one per student.</summary>
    public bool ManagesInApp { get; set; }
}
