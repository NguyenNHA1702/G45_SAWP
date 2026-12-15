using System.Globalization;
using System.Reflection;
using YamlDotNet.Serialization;
using YamlDotNet.Serialization.NamingConventions;

namespace Infrastructure.Data;

/// <summary>
/// The demo data described by SeedData/demo-data.yaml (embedded resource). The same file is read by
/// docs/demo/seed_demo_via_api.py; both apply the rules below in the same way, so they generate the same data.
/// Rule notation: pick = pool[(n * mul + add) % pool.Count]; "every k" = n % k == 0.
/// </summary>
public sealed class DemoSeedData
{
    public string Password { get; set; } = "Password@123";
    public SchoolYearSpec SchoolYear { get; set; } = new();
    public HistorySpec History { get; set; } = new();
    public List<AccountSpec> Accounts { get; set; } = new();
    public List<TeacherSpec> Teachers { get; set; } = new();
    public List<ClassSpec> Classes { get; set; } = new();
    public StudentRules Students { get; set; } = new();
    public LunchRules Lunch { get; set; } = new();
    public AttendanceRules Attendance { get; set; } = new();
    public LeaveSpec Leave { get; set; } = new();
    public List<DishSpec> Dishes { get; set; } = new();
    public List<MenuTemplateSpec> MenuTemplates { get; set; } = new();
    public MenuWeeksSpec MenuWeeks { get; set; } = new();

    public sealed class SchoolYearSpec { public string Name { get; set; } = ""; public string Start { get; set; } = ""; public string End { get; set; } = ""; }
    public sealed class HistorySpec
    {
        public string Start { get; set; } = ""; public string End { get; set; } = ""; public string DemoTime { get; set; } = "";
        public Dictionary<string, string> Holidays { get; set; } = new();
        public Dictionary<string, string> MakeupSaturdays { get; set; } = new();
    }
    public sealed class StaffSpec { public string Code { get; set; } = ""; public string Position { get; set; } = ""; public string Department { get; set; } = ""; }
    public sealed class GuardianSpec { public string? Occupation { get; set; } public string? Address { get; set; } }
    public sealed class AccountSpec
    {
        public string Email { get; set; } = ""; public string Role { get; set; } = "";
        public string Name { get; set; } = ""; public string? Phone { get; set; }
        public StaffSpec? Staff { get; set; } public GuardianSpec? Guardian { get; set; }
    }
    public sealed class TeacherSpec { public int N { get; set; } public int Grade { get; set; } public string Name { get; set; } = ""; public string? Phone { get; set; } }
    public sealed class ClassSpec
    {
        public string Name { get; set; } = ""; public int Grade { get; set; }
        public int Capacity { get; set; } public int Teacher { get; set; } public int Students { get; set; } public bool Bootstrap { get; set; }
    }
    public sealed class PickRule { public int Mul { get; set; } = 1; public int Add { get; set; } }
    public sealed class BirthRule { public int MonthMul { get; set; } public int DayMul { get; set; } }
    public sealed class NameRule { public PickRule Surname { get; set; } = new(); public PickRule Middle { get; set; } = new(); public PickRule Given { get; set; } = new(); }
    public sealed class GuardianNameRule { public PickRule Prefix { get; set; } = new(); public PickRule Given { get; set; } = new(); }
    public sealed class GuardianRules
    {
        public GuardianNameRule Name { get; set; } = new(); public PickRule Phone { get; set; } = new(); public PickRule Occupation { get; set; } = new();
        public PickRule Address { get; set; } = new(); public List<int> RelationshipCycle { get; set; } = new();
        public string EmailFormat { get; set; } = ""; public int NoEmailEvery { get; set; }
    }
    /// <summary>A child of a demo Parent account: student N's guardian record is the account's.</summary>
    public sealed class ParentChild { public int N { get; set; } public string Account { get; set; } = ""; public int Relationship { get; set; } }
    /// <summary>Student `Student` has the guardian of student `GuardianOf` as its one guardian.</summary>
    public sealed class SiblingLink { public int Student { get; set; } public int GuardianOf { get; set; } }
    /// <summary>Active students without a class, numbered after the students of the classes.</summary>
    public sealed class UnassignedSpec { public int Count { get; set; } public int Grade { get; set; } = 1; }
    public sealed class StudentRules
    {
        public string CodeFormat { get; set; } = "HS{0:000}";
        public Dictionary<string, List<string>> Pools { get; set; } = new();
        public BirthRule Birth { get; set; } = new(); public NameRule Name { get; set; } = new();
        public bool GenderMaleIfOdd { get; set; } public PickRule Area { get; set; } = new();
        public int SpecialNeedsEvery { get; set; } public string SpecialNeedsNote { get; set; } = "";
        public GuardianRules Guardian { get; set; } = new();
        public List<ParentChild> ParentChildren { get; set; } = new();
        public List<SiblingLink> SiblingLinks { get; set; } = new();
        public UnassignedSpec Unassigned { get; set; } = new();
    }
    public sealed class LunchRules
    {
        public string Cutoff { get; set; } = "08:15"; public List<string> Menus { get; set; } = new();
        public int NotRegisteredEvery { get; set; } public bool LockHistoryDays { get; set; }
    }
    public sealed class FrequentAbsentee { public int NMod { get; set; } public int NRem { get; set; } public int Modulus { get; set; } public int LowModulus { get; set; } }
    public sealed class ExcusedIf { public int Mod { get; set; } public int Below { get; set; } }
    public sealed class AttendanceRules
    {
        public FrequentAbsentee FrequentAbsentee { get; set; } = new(); public ExcusedIf ExcusedIf { get; set; } = new();
        public int LateModulus { get; set; } public string ExcusedRemarks { get; set; } = ""; public string LateRemarks { get; set; } = "";
    }
    public sealed class LeaveSpec { public int Student { get; set; } public List<int> DayIndices { get; set; } = new(); public string Reason { get; set; } = ""; public string ReviewerNotes { get; set; } = ""; }
    public sealed class DishSpec { public string Name { get; set; } = ""; public string Category { get; set; } = "";  }
    public sealed class MenuTemplateSpec { public string Name { get; set; } = ""; public string Description { get; set; } = ""; public int Shift { get; set; } }
    public sealed class MenuWeeksSpec { public List<List<string>> StandardWeek { get; set; } = new(); }

    /// <summary>A generated student with its guardian. ClassName is null for a student without a class.</summary>
    public sealed record StudentRow(
        int N, string Code, string FullName, DateTime BirthDate, string Gender, string Area, bool SpecialNeeds, string? SpecialNeedsNote,
        string? ClassName, int Grade, string GuardianName, string GuardianPhone, string? GuardianEmail,
        string GuardianOccupation, string GuardianAddress, int Relationship);

    public static DemoSeedData Load()
    {
        using var stream = typeof(DemoSeedData).Assembly.GetManifestResourceStream("demo-data.yaml")
            ?? throw new InvalidOperationException(
                "The embedded resource demo-data.yaml is missing: this build has no demo data (a Release build leaves it out). " +
                "Set Seed:DemoData to false, or build with -p:IncludeDemoData=true for a demo server.");
        using var reader = new StreamReader(stream);
        var deserializer = new DeserializerBuilder()
            .WithNamingConvention(UnderscoredNamingConvention.Instance)
            .IgnoreUnmatchedProperties()
            .Build();
        return deserializer.Deserialize<DemoSeedData>(reader);
    }

    public static DateTime Date(string iso) => DateTime.ParseExact(iso, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    // Demo accounts the seed looks up by their email address, the sign-in name (OVR-09). The addresses are those of
    // the accounts list in demo-data.yaml.
    public const string Parent1Email = "parent1@gmail.com";
    public const string Kitchen1Email = "kitchen1@sawp.edu.vn";

    /// <summary>The email address of the demo homeroom teacher number <paramref name="number"/>, e.g. teacher1@sawp.edu.vn.</summary>
    public static string TeacherEmail(int number)
    {
        return "teacher" + number + "@sawp.edu.vn";
    }

    /// <summary>The students placed in the demo classes.</summary>
    public int AssignedStudentCount => Classes.Sum(c => c.Students);

    /// <summary>All demo students: those of the classes, then the students without a class.</summary>
    public int StudentCount => AssignedStudentCount + Students.Unassigned.Count;

    private static string Pick(List<string> pool, PickRule r, int n) => pool[(int)(((long)n * r.Mul + r.Add) % pool.Count)];

    /// <summary>The class of student n, or null for a student without a class.</summary>
    private ClassSpec? ClassOf(int n)
    {
        var upTo = 0;
        foreach (var cls in Classes)
        {
            upTo += cls.Students;
            if (n <= upTo)
            {
                return cls;
            }
        }
        return null;
    }

    public StudentRow Student(int n)
    {
        var rules = Students;
        var p = rules.Pools;
        var cls = ClassOf(n);
        var grade = cls?.Grade ?? rules.Unassigned.Grade;
        var name = $"{Pick(p["surnames"], rules.Name.Surname, n)} {Pick(p["middle"], rules.Name.Middle, n)} {Pick(p["given"], rules.Name.Given, n)}";
        var birthYear = Date(SchoolYear.Start).Year - (grade + 5);
        var birth = new DateTime(birthYear, (n * rules.Birth.MonthMul) % 12 + 1, (n * rules.Birth.DayMul) % 28 + 1);
        var special = rules.SpecialNeedsEvery > 0 && n % rules.SpecialNeedsEvery == 0;
        var (gName, gPhone, gEmail, gOccupation, gAddress, relationship) = GuardianOf(n);
        return new StudentRow(n, string.Format(rules.CodeFormat, n), name, birth, rules.GenderMaleIfOdd && n % 2 == 1 ? "Nam" : "Nữ",
            Pick(p["areas"], rules.Area, n), special, special ? rules.SpecialNeedsNote : null, cls?.Name, grade,
            gName, gPhone, gEmail, gOccupation, gAddress, relationship);
    }

    /// <summary>
    /// The one guardian of student n: a sibling's guardian, a demo Parent account, or a guardian generated from the rules.
    /// </summary>
    private (string Name, string Phone, string? Email, string Occupation, string Address, int Relationship) GuardianOf(int n)
    {
        foreach (var link in Students.SiblingLinks)
        {
            if (link.Student == n)
            {
                return GuardianOf(link.GuardianOf);
            }
        }

        foreach (var child in Students.ParentChildren)
        {
            if (child.N == n)
            {
                var account = Accounts.First(a => a.Email == child.Account);
                return (account.Name, account.Phone ?? "", account.Email, account.Guardian?.Occupation ?? "", account.Guardian?.Address ?? "",
                    child.Relationship);
            }
        }

        var p = Students.Pools;
        var g = Students.Guardian;
        var name = $"{Pick(p["guardian_prefix"], g.Name.Prefix, n)} {Pick(p["given"], g.Name.Given, n)}";
        string? email = g.NoEmailEvery > 0 && n % g.NoEmailEvery == 0 ? null : string.Format(g.EmailFormat, n);
        return (name, Pick(p["phones"], g.Phone, n), email, Pick(p["occupations"], g.Occupation, n), Pick(p["areas"], g.Address, n),
            g.RelationshipCycle[n % g.RelationshipCycle.Count]);
    }

    /// <summary>The student whose guardian record student n uses (itself unless it is a sibling).</summary>
    public int GuardianOwner(int n)
    {
        foreach (var link in Students.SiblingLinks)
        {
            if (link.Student == n)
            {
                return GuardianOwner(link.GuardianOf);
            }
        }
        return n;
    }

    /// <summary>School days of the demo history: Monday to Friday except holidays, plus the makeup Saturdays.</summary>
    public List<DateTime> SchoolDays()
    {
        var days = new List<DateTime>();
        var holidays = History.Holidays.Keys.Select(Date).ToHashSet();
        var makeup = History.MakeupSaturdays.Keys.Select(Date).ToHashSet();
        for (var d = Date(History.Start); d <= Date(History.End); d = d.AddDays(1))
        {
            if (makeup.Contains(d) || (d.DayOfWeek is not (DayOfWeek.Saturday or DayOfWeek.Sunday) && !holidays.Contains(d))) days.Add(d);
        }
        return days;
    }

    /// <summary>Whether student n eats at school: students without a class are not registered.</summary>
    public bool LunchRegistered(int n)
    {
        if (n > AssignedStudentCount)
        {
            return false;
        }
        return Lunch.NotRegisteredEvery <= 0 || n % Lunch.NotRegisteredEvery != 0;
    }

    /// <summary>"Present", "Late", "ExcusedAbsence" or "UnexcusedAbsence" for student n on school day d, session s (0 morning, 1 afternoon).</summary>
    public string AttendanceStatus(int n, int d, int s)
    {
        if (n == Leave.Student && Leave.DayIndices.Contains(d)) return "ExcusedAbsence";
        var a = Attendance;
        var frequent = n % a.FrequentAbsentee.NMod == a.FrequentAbsentee.NRem;
        var modulus = frequent ? a.FrequentAbsentee.Modulus : a.FrequentAbsentee.LowModulus;
        if ((n * 7 + d * 13 + s * 5) % modulus == 0)
            return (n + d) % a.ExcusedIf.Mod < a.ExcusedIf.Below ? "ExcusedAbsence" : "UnexcusedAbsence";
        if ((n * 3 + d * 5 + s * 11) % a.LateModulus == 0) return "Late";
        return "Present";
    }
}
