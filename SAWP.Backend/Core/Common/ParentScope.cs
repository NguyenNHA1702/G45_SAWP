using System.Linq.Expressions;
using Core.Entities;

namespace Core.Common;

/// <summary>
/// OVR-12 (BR-12): which children a Parent account sees and is notified about. A student may have several contacts,
/// but only the link marked <see cref="StudentGuardian.ManagesInApp"/> gives the guardian's Parent account access to
/// the child. Every "is this the Parent's child" or "which Parents to notify" check goes through this class; a unit
/// test fails when a service tests <c>Guardian.UserId</c> on a student link directly.
/// </summary>
public static class ParentScope
{
    /// <summary>The links through which the Parent account <paramref name="parentUserId"/> manages a child.</summary>
    public static Expression<Func<StudentGuardian, bool>> ManagedBy(int parentUserId) =>
        sg => sg.ManagesInApp && sg.Guardian.UserId == parentUserId;

    /// <summary>The managing links that have a Parent account (the Parents to notify about a child).</summary>
    public static Expression<Func<StudentGuardian, bool>> ManagedByAnAccount() =>
        sg => sg.ManagesInApp && sg.Guardian.UserId != null;

    /// <summary>In memory: <paramref name="link"/> lets the Parent account <paramref name="parentUserId"/> manage the child.</summary>
    public static bool IsManagedBy(StudentGuardian link, int parentUserId) =>
        link.ManagesInApp && link.Guardian?.UserId == parentUserId;

    /// <summary>In memory, for a guardian record already loaded with its links: it manages <paramref name="studentId"/>.</summary>
    public static bool Manages(Guardian guardian, int studentId) =>
        guardian.StudentGuardians.Any(sg => sg.StudentId == studentId && sg.ManagesInApp);

    /// <summary>The ids of the children a loaded guardian record manages.</summary>
    public static IEnumerable<int> ManagedStudentIds(Guardian guardian) =>
        guardian.StudentGuardians.Where(sg => sg.ManagesInApp).Select(sg => sg.StudentId);
}
