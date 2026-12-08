using System.Text.RegularExpressions;
using Core.Common;
using Core.Entities;
using FluentAssertions;
using Xunit;

namespace SAWP.UnitTests;

/// <summary>
/// OVR-12 (BR-12): a student may have several contacts, but only the managing guardian's Parent account sees the child
/// and is notified about it. These tests pin the shared scope and stop new code from testing a guardian's account on a
/// student link directly.
/// </summary>
public class ParentScopeTests
{
    private static StudentGuardian Link(int studentId, int? userId, bool manages) => new()
    {
        StudentId = studentId,
        GuardianId = userId ?? 0,
        ManagesInApp = manages,
        Guardian = new Guardian { Id = userId ?? 0, UserId = userId }
    };

    [Fact]
    public void OVR12_ManagedBy_OnlyTheManagingLinkOfThatAccount()
    {
        var links = new List<StudentGuardian>
        {
            Link(1, 20, manages: true),   // mother manages child 1
            Link(1, 21, manages: false),  // father is a contact of child 1
            Link(2, 21, manages: true),   // father manages child 2
            Link(3, null, manages: true)  // grandmother without an account manages child 3
        };

        links.AsQueryable().Where(ParentScope.ManagedBy(20)).Select(l => l.StudentId).Should().Equal(1);
        links.AsQueryable().Where(ParentScope.ManagedBy(21)).Select(l => l.StudentId).Should().Equal(2);
        links.AsQueryable().Where(ParentScope.ManagedByAnAccount()).Select(l => l.Guardian.UserId).Should().Equal(20, 21);
        ParentScope.IsManagedBy(links[1], 21).Should().BeFalse("a contact who does not manage the child does not see it");
    }

    [Fact]
    public void OVR12_Manages_LoadedGuardianRecord()
    {
        var father = new Guardian { Id = 2, UserId = 21 };
        father.StudentGuardians = new List<StudentGuardian>
        {
            new() { StudentId = 1, GuardianId = 2, ManagesInApp = false },
            new() { StudentId = 2, GuardianId = 2, ManagesInApp = true }
        };

        ParentScope.Manages(father, 1).Should().BeFalse();
        ParentScope.Manages(father, 2).Should().BeTrue();
        ParentScope.ManagedStudentIds(father).Should().Equal(2);
    }

    /// <summary>
    /// Every "is this the Parent's child" and "which Parents to notify" check goes through <see cref="ParentScope"/>:
    /// a direct test of a link's guardian account (<c>sg.Guardian.UserId == …</c>), an account test without the manager
    /// flag nearby, or a guardian's links searched by student without the flag would show a child to a contact.
    /// </summary>
    [Fact]
    public void OVR12_NoServiceChecksAGuardianAccountOnALinkDirectly()
    {
        var backend = new DirectoryInfo(AppContext.BaseDirectory);
        while (backend != null && !Directory.Exists(Path.Combine(backend.FullName, "Services", "Implementations")))
        {
            backend = backend.Parent;
        }
        backend.Should().NotBeNull("the test runs inside SAWP.Backend");

        var files = Directory.GetFiles(Path.Combine(backend!.FullName, "Services"), "*.cs", SearchOption.AllDirectories)
            .Concat(Directory.GetFiles(Path.Combine(backend.FullName, "Infrastructure", "Repositories"), "*.cs"));
        var direct = new Regex(@"\.Guardian!?\.UserId\s*==");
        var hasAccount = new Regex(@"\.Guardian!?\.UserId\s*!=\s*null|\.Guardian!?\.UserId\.HasValue");
        var byStudent = new Regex(@"StudentGuardians\.Any\(sg => sg\.StudentId ==");
        var problems = new List<string>();
        foreach (var file in files)
        {
            var lines = File.ReadAllLines(file);
            for (var i = 0; i < lines.Length; i++)
            {
                var near = string.Join(" ", lines.Skip(Math.Max(0, i - 3)).Take(Math.Min(i, 3) + 1));
                var flagged = near.Contains("ManagesInApp") || near.Contains("ParentScope.");
                if (direct.IsMatch(lines[i])
                    || (hasAccount.IsMatch(lines[i]) && !flagged)
                    || (byStudent.IsMatch(lines[i]) && !lines[i].Contains("ManagesInApp")))
                {
                    problems.Add($"{Path.GetFileName(file)}:{i + 1}: {lines[i].Trim()}");
                }
            }
        }

        problems.Should().BeEmpty("use ParentScope (OVR-12) so that only the managing guardian's account sees a child");
    }
}
