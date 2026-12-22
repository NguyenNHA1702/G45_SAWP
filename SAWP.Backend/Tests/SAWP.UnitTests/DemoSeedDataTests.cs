using Core.Common;
using FluentAssertions;
using Infrastructure.Data;

namespace SAWP.UnitTests;

/// <summary>
/// The demo data rules of SeedData/demo-data.yaml. docs/demo/seed_demo_via_api.py applies the same rules;
/// Dump_matches_the_python_script (run with SAWP_SEED_DUMP=path) writes the lines that
/// `python3 docs/demo/seed_demo_via_api.py --dump-rules` prints, so the two can be compared with diff.
/// </summary>
public class DemoSeedDataTests
{
    private readonly DemoSeedData _data = DemoSeedData.Load();

    [Fact]
    public void Yaml_describes_all_classes_and_students()
    {
        _data.Classes.Should().HaveCount(8);
        _data.AssignedStudentCount.Should().Be(194);
        _data.StudentCount.Should().Be(200);
        _data.Accounts.Select(a => a.Email).Should().Contain(new[] { "admin@sawp.edu.vn", "hieutruong@sawp.edu.vn", "giaovu@sawp.edu.vn", DemoSeedData.Kitchen1Email, DemoSeedData.Parent1Email });
        _data.Accounts.Count(a => a.Role == "Parent").Should().Be(4);
        _data.Teachers.Should().HaveCount(14);
    }

    [Fact]
    public void Class_1D_is_full_and_comes_after_the_other_classes()
    {
        // 1D is listed last, so the students of the other classes keep their numbers (HS001-HS159)
        var full = _data.Classes.Single(c => c.Name == "1D");
        full.Grade.Should().Be(1);
        full.Students.Should().Be(full.Capacity);
        full.Capacity.Should().Be(35);
        _data.Student(159).ClassName.Should().Be("5A");
        _data.Student(160).ClassName.Should().Be("1D");
        _data.Student(194).ClassName.Should().Be("1D");
        _data.Student(195).ClassName.Should().BeNull();
    }

    [Fact]
    public void Demo_child_belongs_to_parent1_and_the_sibling_links_point_at_existing_students()
    {
        var first = _data.Student(1);
        first.ClassName.Should().Be("1A");
        first.GuardianEmail.Should().Be("parent1@gmail.com");
        foreach (var link in _data.Students.SiblingLinks)
        {
            link.Student.Should().BeInRange(1, _data.StudentCount);
            link.GuardianOf.Should().BeInRange(1, _data.StudentCount);
        }
        _data.Student(31).ClassName.Should().Be("1B");
        // A sibling has its sibling's guardian, the one guardian of the student
        _data.Student(31).GuardianEmail.Should().Be("parent1@gmail.com");
        _data.Student(200).ClassName.Should().BeNull();
    }

    [Fact]
    public void Every_phone_number_is_one_of_the_teams_own_numbers()
    {
        // A demo opens calls and Zalo chats from these numbers: a made-up number could reach a stranger
        var teamPhones = new[] { "0965481905", "0363263505", "0325708358", "0973660589" };

        foreach (var account in _data.Accounts)
        {
            if (account.Phone != null)
            {
                teamPhones.Should().Contain(account.Phone, "account {0} uses it", account.Email);
            }
        }
        foreach (var teacher in _data.Teachers)
        {
            teamPhones.Should().Contain(teacher.Phone, "teacher {0} uses it", teacher.N);
        }
        for (var number = 1; number <= _data.StudentCount; number++)
        {
            teamPhones.Should().Contain(_data.Student(number).GuardianPhone, "the guardian of student {0} uses it", number);
        }
    }

    [Fact]
    public void Every_demo_parent_account_manages_a_child()
    {
        foreach (var child in _data.Students.ParentChildren)
        {
            _data.Accounts.Should().Contain(a => a.Email == child.Account && a.Role == "Parent");
            _data.Student(child.N).GuardianEmail.Should().Be(child.Account);
        }
    }

    [Fact]
    public void Generated_students_are_unique_and_valid()
    {
        var rows = Enumerable.Range(1, _data.StudentCount).Select(_data.Student).ToList();
        rows.Select(r => r.Code).Should().OnlyHaveUniqueItems();
        // One guardian record per email: siblings share their guardian's record
        rows.Where(r => r.GuardianEmail != null && _data.GuardianOwner(r.N) == r.N).Select(r => r.GuardianEmail).Should().OnlyHaveUniqueItems();
        foreach (var r in rows) r.FullName.Replace(" ", "").All(char.IsLetter).Should().BeTrue(r.FullName);
    }

    // OVR-16: the demo data follows the same person-name rule as everything typed into SAWP, so a demo user can edit
    // their own profile without first having to fix their name (no titles such as "Cô" or roles in brackets)
    [Fact]
    public void Every_person_name_in_the_demo_data_follows_the_name_rule()
    {
        var names = new List<string>();
        foreach (var account in _data.Accounts)
        {
            names.Add(account.Name);
        }
        foreach (var teacher in _data.Teachers)
        {
            names.Add(teacher.Name);
        }
        for (var studentNumber = 1; studentNumber <= _data.StudentCount; studentNumber++)
        {
            var student = _data.Student(studentNumber);
            names.Add(student.FullName);
            names.Add(student.GuardianName);
        }

        foreach (var name in names)
        {
            StudentValidationHelper.ValidateFullName(name, "họ và tên").Should().BeNull(name);
        }
    }

    [Fact]
    public void School_days_skip_holidays_and_include_makeup_saturdays()
    {
        var days = _data.SchoolDays();
        days.Should().NotContain(new DateTime(2026, 11, 20));
        days.Should().Contain(new DateTime(2026, 10, 17));
        days.Should().OnlyContain(d => d >= new DateTime(2026, 10, 5) && d <= new DateTime(2026, 11, 30));
    }

    [Fact]
    public void Leave_days_are_excused_for_the_demo_child()
    {
        foreach (var d in _data.Leave.DayIndices)
        {
            _data.AttendanceStatus(_data.Leave.Student, d, 0).Should().Be("ExcusedAbsence");
            _data.AttendanceStatus(_data.Leave.Student, d, 1).Should().Be("ExcusedAbsence");
        }
    }

    [Fact]
    public void Dump_matches_the_python_script()
    {
        var path = Environment.GetEnvironmentVariable("SAWP_SEED_DUMP");
        if (string.IsNullOrEmpty(path)) return;
        var days = _data.SchoolDays();
        var lines = new List<string> { $"days|{days.Count}|{days[0]:yyyy-MM-dd}|{days[^1]:yyyy-MM-dd}" };
        var letter = new Dictionary<string, string> { ["Present"] = "P", ["ExcusedAbsence"] = "E", ["UnexcusedAbsence"] = "U", ["Late"] = "L" };
        for (var n = 1; n <= _data.StudentCount; n++)
        {
            var r = _data.Student(n);
            var att = "";
            if (r.ClassName != null)
            {
                att = string.Concat(Enumerable.Range(0, days.Count).SelectMany(d => new[] { 0, 1 }.Select(s => letter[_data.AttendanceStatus(n, d, s)])));
            }
            lines.Add(string.Join("|", n, r.Code, r.FullName, r.BirthDate.ToString("yyyy-MM-dd"), r.Gender, r.Area, r.SpecialNeeds.ToString().ToLowerInvariant(),
                r.GuardianName, r.GuardianPhone, r.GuardianEmail ?? "-", r.GuardianOccupation, r.GuardianAddress, r.Relationship, r.ClassName ?? "-",
                _data.LunchRegistered(n).ToString().ToLowerInvariant(), att));
        }
        File.WriteAllLines(path, lines);
    }
}
