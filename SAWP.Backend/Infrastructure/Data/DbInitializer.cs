using Core.Common;
using Core.Configuration;
using Core.Constants;
using Core.Entities;
using Core.Enums;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.Data;

public enum FirstAdminResult
{
    AdminExists,
    NotConfigured,
    Created
}

public static class DbInitializer
{
    // Reference data every environment needs. Safe to run on every startup.
    public static async Task SeedRolesAsync(ApplicationDbContext context)
    {
        // ====================================================================
        // 1. ROLES
        // ====================================================================
        var roleNames = Enum.GetNames<UserRoles>();
        foreach (var rName in roleNames)
        {
            if (!await context.Roles.AnyAsync(r => r.Name == rName))
            {
                context.Roles.Add(new Role { Name = rName, Description = $"System role for {rName}" });
            }
        }
        await context.SaveChangesAsync();
    }

    // Creates the first Admin account from configuration while no Admin account exists.
    // Throws when the settings are incomplete, the password breaks the password policy,
    // or the email already belongs to another account.
    public static async Task<FirstAdminResult> SeedFirstAdminAsync(ApplicationDbContext context, FirstAdminOptions? options)
    {
        var adminRoleName = UserRoles.Admin.ToString();
        if (await context.UserRoles.AnyAsync(ur => ur.Role.Name == adminRoleName))
        {
            return FirstAdminResult.AdminExists;
        }

        if (options == null || !options.IsConfigured)
        {
            return FirstAdminResult.NotConfigured;
        }

        var section = FirstAdminOptions.SectionName;
        var email = options.Email?.Trim();
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(options.Password))
        {
            throw new InvalidOperationException($"{section}: Email and Password are both required to create the first admin account.");
        }

        if (!PasswordPolicy.IsValid(options.Password))
        {
            throw new InvalidOperationException($"{section}:Password must have at least {PasswordPolicy.MinLength} characters with an upper-case letter, a lower-case letter, a digit and a special character.");
        }

        // OVR-16: the same name rule as every other account; the name is read in the composed Unicode form (NFC)
        var fullName = FirstAdminOptions.DefaultFullName;
        if (!string.IsNullOrWhiteSpace(options.FullName))
        {
            fullName = UnicodeText.Nfc(options.FullName.Trim())!;
        }

        var fullNameError = StudentValidationHelper.ValidateFullName(fullName, "họ và tên");
        if (fullNameError != null)
        {
            throw new InvalidOperationException($"{section}:FullName is not a valid person name: {fullNameError}");
        }

        var taken = await context.Users.AnyAsync(u => u.Email.ToLower() == email.ToLower());
        if (taken)
        {
            throw new InvalidOperationException($"{section}: the email already belongs to another account.");
        }

        var adminRoleId = await context.Roles.Where(r => r.Name == adminRoleName).Select(r => r.Id).SingleAsync();
        var admin = new User
        {
            Email = email,
            FullName = fullName,
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(options.Password),
            Status = AccountStatus.Active
        };
        admin.UserRoles.Add(new UserRole { RoleId = adminRoleId });
        context.Users.Add(admin);
        await context.SaveChangesAsync();

        return FirstAdminResult.Created;
    }

    // Bootstrap data of Development and demo environments: the demo accounts (shared default password), the school year,
    // the bootstrap classes and the lunch menu catalog, all from SeedData/demo-data.yaml.
    // Never run against production.
    public static async Task SeedBootstrapAsync(ApplicationDbContext context)
    {
        await SeedRolesAsync(context);
        var data = DemoSeedData.Load();

        var rolesMap = await context.Roles.ToDictionaryAsync(r => r.Name, r => r.Id);
        var passwordHash = BCrypt.Net.BCrypt.HashPassword(data.Password);

        // 1. Accounts
        // Demo accounts are found by their email address, the sign-in name (OVR-09).
        async Task<User> EnsureUserAsync(string email, string fullName, string? phone, string role)
        {
            var user = await context.Users.FirstOrDefaultAsync(u => u.Email == email);
            if (user != null) return user;
            user = new User { Email = email, FullName = fullName, PhoneNumber = phone, PasswordHash = passwordHash, Status = AccountStatus.Active };
            context.Users.Add(user);
            await context.SaveChangesAsync();
            context.UserRoles.Add(new UserRole { UserId = user.Id, RoleId = rolesMap[role] });
            await context.SaveChangesAsync();
            return user;
        }

        foreach (var a in data.Accounts)
        {
            var existed = await context.Users.AnyAsync(u => u.Email == a.Email);
            var user = await EnsureUserAsync(a.Email, a.Name, a.Phone, a.Role);
            if (existed) continue;
            if (a.Staff != null)
                context.StaffProfiles.Add(new StaffProfile { UserId = user.Id, StaffCode = a.Staff.Code, Position = a.Staff.Position, Department = a.Staff.Department, IsHomeroomTeacher = false });
            if (a.Guardian != null)
                context.Guardians.Add(new Guardian { UserId = user.Id, FullName = user.FullName, PhoneNumber = user.PhoneNumber, Email = user.Email, Occupation = a.Guardian.Occupation, Address = a.Guardian.Address });
            await context.SaveChangesAsync();
        }

        foreach (var t in data.Teachers)
        {
            var teacherEmail = DemoSeedData.TeacherEmail(t.N);
            var existed = await context.Users.AnyAsync(u => u.Email == teacherEmail);
            var user = await EnsureUserAsync(teacherEmail, t.Name, t.Phone ?? $"09876543{t.N:00}", UserRoles.Teacher.ToString());
            if (existed) continue;
            context.StaffProfiles.Add(new StaffProfile { UserId = user.Id, StaffCode = $"GV{t.N:000}", Position = "Giáo viên chủ nhiệm", Department = $"Khối {t.Grade}", IsHomeroomTeacher = true });
            await context.SaveChangesAsync();
        }

        // 2. School year
        var schoolYear = await context.SchoolYears.FirstOrDefaultAsync(sy => sy.YearName == data.SchoolYear.Name || sy.IsActive);
        if (schoolYear == null)
        {
            schoolYear = new SchoolYear { YearName = data.SchoolYear.Name, StartDate = DemoSeedData.Date(data.SchoolYear.Start), EndDate = DemoSeedData.Date(data.SchoolYear.End), IsActive = true };
            context.SchoolYears.Add(schoolYear);
            await context.SaveChangesAsync();
        }

        // Today is always a school day (a weekend day is marked as a makeup day) so there is operational data today.
        var today = DateTime.Today;
        var todayCal = await context.SchoolCalendarDays.FirstOrDefaultAsync(d => d.Date == today && d.SchoolYearId == schoolYear.Id);
        var todayNote = today.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? "Ngày học bù" : "Ngày học bình thường";
        if (todayCal == null)
            context.SchoolCalendarDays.Add(new SchoolCalendarDay { SchoolYearId = schoolYear.Id, Date = today, IsSchoolDay = true, Note = todayNote });
        else if (!todayCal.IsSchoolDay)
        {
            todayCal.IsSchoolDay = true;
            todayCal.Note = todayNote;
        }
        await context.SaveChangesAsync();

        // 3. Bootstrap classes; only 1A gets its homeroom teacher here (the others are assigned with the demo data).
        var teacherStaff = await context.StaffProfiles.FirstOrDefaultAsync(sp => sp.User.Email == DemoSeedData.TeacherEmail(1));
        foreach (var c in data.Classes.Where(c => c.Bootstrap))
        {
            var cls = await context.Classes.FirstOrDefaultAsync(x => x.ClassName == c.Name && x.SchoolYearId == schoolYear.Id);
            if (cls == null)
            {
                context.Classes.Add(new Class
                {
                    SchoolYearId = schoolYear.Id, HomeroomTeacherId = c.Teacher == 1 ? teacherStaff?.Id : null,
                    ClassName = c.Name, Grade = c.Grade, Capacity = c.Capacity, Status = "Active"
                });
            }
            else if (c.Teacher == 1 && cls.HomeroomTeacherId == null && teacherStaff != null)
            {
                cls.HomeroomTeacherId = teacherStaff.Id;
            }
            await context.SaveChangesAsync();
        }
    }

    // Demo data of Seed:DemoData: the other classes and homeroom teachers, the students with their guardians, the
    // school calendar, lunch service days and registrations, attendance, sample leave requests and the lunch menu
    // catalog. Everything is generated from the rules in SeedData/demo-data.yaml, the same ones the API script
    // docs/demo/seed_demo_via_api.py applies, so use one or the other, not both. Skipped when students already exist.
    public static async Task SeedFullDemoAsync(ApplicationDbContext context)
    {
        await SeedBootstrapAsync(context);
        var data = DemoSeedData.Load();
        await SeedLunchMenuCatalogAsync(context, data);
        if (await context.Students.AnyAsync()) return;

        var schoolYear = await context.SchoolYears.FirstAsync(sy => sy.YearName == data.SchoolYear.Name || sy.IsActive);
        var yearStart = DemoSeedData.Date(data.SchoolYear.Start);

        // Calendar: holidays and makeup days of the history.
        foreach (var (date, note) in data.History.Holidays)
            context.SchoolCalendarDays.Add(new SchoolCalendarDay { SchoolYearId = schoolYear.Id, Date = DemoSeedData.Date(date), IsSchoolDay = false, Note = note });
        foreach (var (date, note) in data.History.MakeupSaturdays)
            context.SchoolCalendarDays.Add(new SchoolCalendarDay { SchoolYearId = schoolYear.Id, Date = DemoSeedData.Date(date), IsSchoolDay = true, Note = note });
        await context.SaveChangesAsync();

        // Classes and homeroom teachers.
        // Staff without a code (OVR-54) cannot be found by code
        var staffByCode = await context.StaffProfiles
            .Where(sp => sp.StaffCode != null)
            .ToDictionaryAsync(sp => sp.StaffCode!, sp => sp);
        var classByName = new Dictionary<string, Class>();
        foreach (var c in data.Classes)
        {
            var cls = await context.Classes.FirstOrDefaultAsync(x => x.ClassName == c.Name && x.SchoolYearId == schoolYear.Id);
            if (cls == null)
            {
                cls = new Class { SchoolYearId = schoolYear.Id, ClassName = c.Name, Grade = c.Grade, Capacity = c.Capacity, Status = "Active" };
                context.Classes.Add(cls);
            }
            if (cls.HomeroomTeacherId == null && staffByCode.TryGetValue($"GV{c.Teacher:000}", out var staff)) cls.HomeroomTeacherId = staff.Id;
            classByName[c.Name] = cls;
        }
        await context.SaveChangesAsync();

        // Students, their one guardian each and class assignments. A child of a demo Parent account gets the account's
        // guardian record; a sibling gets the guardian record of its sibling (a student has one guardian).
        var accountGuardians = new Dictionary<string, Guardian>();
        foreach (var child in data.Students.ParentChildren)
        {
            accountGuardians[child.Account] = await context.Guardians.FirstAsync(g => g.User!.Email == child.Account);
        }
        var students = new Dictionary<int, Student>();
        var guardians = new Dictionary<int, Guardian>();
        for (var n = 1; n <= data.StudentCount; n++)
        {
            var row = data.Student(n);
            var student = new Student
            {
                StudentCode = row.Code, FullName = row.FullName, DateOfBirth = row.BirthDate, Gender = row.Gender, Status = "Active",
                ResidentialArea = row.Area, IsSpecialNeeds = row.SpecialNeeds, SpecialNeedsNotes = row.SpecialNeedsNote, EnrollmentDate = yearStart
            };

            Guardian guardian;
            var owner = data.GuardianOwner(n);
            if (owner != n)
            {
                guardian = guardians[owner];
            }
            else if (row.GuardianEmail != null && accountGuardians.TryGetValue(row.GuardianEmail, out var accountGuardian))
            {
                guardian = accountGuardian;
            }
            else
            {
                guardian = new Guardian
                {
                    FullName = row.GuardianName, PhoneNumber = row.GuardianPhone, Email = row.GuardianEmail,
                    Occupation = row.GuardianOccupation, Address = row.GuardianAddress
                };
            }
            student.StudentGuardians.Add(new StudentGuardian { Guardian = guardian, Relationship = (RelationshipTypes)row.Relationship, IsPrimaryContact = true, ContactOrder = 1, ManagesInApp = true });

            // Students without a class (UC-18) get no class assignment
            if (row.ClassName != null)
            {
                student.ClassAssignments.Add(new ClassAssignment { Class = classByName[row.ClassName], AcademicYear = schoolYear.YearName, StartDate = yearStart, IsActive = true });
            }
            context.Students.Add(student);
            students[n] = student;
            guardians[n] = guardian;
        }
        await context.SaveChangesAsync();

        var days = data.SchoolDays();
        var teacherUserByClass = new Dictionary<string, int>();
        foreach (var c in data.Classes)
            teacherUserByClass[c.Name] = (await context.Users.FirstAsync(u => u.Email == DemoSeedData.TeacherEmail(c.Teacher))).Id;
        var kitchenId = (await context.Users.FirstAsync(u => u.Email == DemoSeedData.Kitchen1Email)).Id;

        // Lunch service days, locked at the end of each history day, with the menu remark.
        var cutoff = TimeSpan.Parse(data.Lunch.Cutoff, System.Globalization.CultureInfo.InvariantCulture);
        for (var d = 0; d < days.Count; d++)
        {
            context.LunchServiceDays.Add(new LunchServiceDay
            {
                Date = days[d], IsServing = true, CutoffTime = cutoff, Remarks = data.Lunch.Menus[d % data.Lunch.Menus.Count],
                IsLocked = data.Lunch.LockHistoryDays, LockedAt = data.Lunch.LockHistoryDays ? DateTime.SpecifyKind(days[d].AddHours(10), DateTimeKind.Utc) : null,
                LockNotes = data.Lunch.LockHistoryDays ? "Khóa suất ăn cuối ngày." : null
            });
        }
        await context.SaveChangesAsync();

        // Lunch registrations and attendance sheets of the students in a class.
        for (var n = 1; n <= data.AssignedStudentCount; n++)
        {
            var student = students[n];
            var className = data.Student(n).ClassName!;
            if (data.LunchRegistered(n))
            {
                // One standard lunch for every registered student (OVR-14): no meal type, no diet remark.
                foreach (var day in days)
                {
                    context.LunchRegistrations.Add(new LunchRegistration
                    {
                        StudentId = student.Id, Date = day, IsActive = true
                    });
                }
            }
            for (var d = 0; d < days.Count; d++)
            {
                for (var s = 0; s < 2; s++)
                {
                    var status = data.AttendanceStatus(n, d, s);
                    context.AttendanceRecords.Add(new AttendanceRecord
                    {
                        StudentId = student.Id, ClassId = classByName[className].Id, Date = days[d],
                        Session = s == 0 ? AttendanceSession.Morning : AttendanceSession.Afternoon,
                        Status = Enum.Parse<AttendanceStatus>(status),
                        Remarks = status == "ExcusedAbsence" ? data.Attendance.ExcusedRemarks : status == "Late" ? data.Attendance.LateRemarks : null,
                        RecordedByUserId = teacherUserByClass[className],
                        CreatedAt = DateTime.SpecifyKind(days[d].AddHours(s == 0 ? 1 : 7), DateTimeKind.Utc)
                    });
                }
            }
            if (n % 20 == 0) await context.SaveChangesAsync();
        }
        await context.SaveChangesAsync();

        // Approved leave requests of the demo child (the attendance above already shows those days excused).
        var parentUser = await context.Users.FirstAsync(u => u.Email == DemoSeedData.Parent1Email);
        var reviewerId = teacherUserByClass[data.Student(data.Leave.Student).ClassName!];
        foreach (var d in data.Leave.DayIndices)
        {
            var request = new AdministrativeRequest
            {
                RequestNumber = $"DON-{days[d]:yyyyMMdd}-{data.Leave.Student:000}", RequesterUserId = parentUser.Id, StudentId = students[data.Leave.Student].Id,
                RequestType = RequestTypes.Leave, Status = RequestStatus.Approved, SubmissionDate = days[d].AddDays(-1).AddHours(11),
                ProcessedDate = days[d].AddHours(0), ReviewerUserId = reviewerId, ReviewerNotes = data.Leave.ReviewerNotes
            };
            context.AdministrativeRequests.Add(request);
            context.LeaveRequests.Add(new LeaveRequest
            {
                AdministrativeRequest = request, StartDate = days[d], EndDate = days[d], Session = LeaveSession.FullDay,
                KeepLunchService = false, IsLunchCancelled = false, Reason = data.Leave.Reason
            });
        }
        await context.SaveChangesAsync();

        // The service days show the dishes of the first weekly template (a makeup Saturday uses Monday's menu).
        var template = await context.WeeklyMenuTemplates.Include(t => t.Items).OrderBy(t => t.Id).FirstOrDefaultAsync();
        if (template != null)
        {
            foreach (var serviceDay in await context.LunchServiceDays.Where(d => d.IsServing).ToListAsync())
            {
                var dow = serviceDay.Date.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday ? 1 : (int)serviceDay.Date.DayOfWeek;
                foreach (var item in template.Items.Where(i => i.DayOfWeek == dow))
                    context.LunchServiceDayDishes.Add(new LunchServiceDayDish { LunchServiceDay = serviceDay, DishId = item.DishId, SortOrder = item.SortOrder });
            }
            await context.SaveChangesAsync();
        }
    }

    private static async Task SeedLunchMenuCatalogAsync(ApplicationDbContext context, DemoSeedData data)
    {
        if (!await context.Dishes.AnyAsync())
        {
            foreach (var dishSpec in data.Dishes)
            {
                context.Dishes.Add(new Dish
                {
                    Name = dishSpec.Name,
                    Category = Enum.Parse<DishCategory>(dishSpec.Category)
                });
            }
            await context.SaveChangesAsync();
        }

        if (await context.WeeklyMenuTemplates.AnyAsync()) return;
        var dishByName = await context.Dishes.ToDictionaryAsync(d => d.Name, d => d.Id);
        var week = data.MenuWeeks;
        foreach (var spec in data.MenuTemplates)
        {
            var template = new WeeklyMenuTemplate { Name = spec.Name, Description = spec.Description, IsActive = true };
            // One menu per weekday (OVR-14). Template B is template A shifted by spec.Shift weekdays.
            for (var day = 1; day <= 5; day++)
            {
                var weekIndex = (day - 1 + spec.Shift) % 5;
                var dishNames = week.StandardWeek[weekIndex];
                for (var i = 0; i < dishNames.Count; i++)
                {
                    if (!dishByName.TryGetValue(dishNames[i], out var dishId))
                    {
                        continue;
                    }
                    template.Items.Add(new WeeklyMenuTemplateItem { DayOfWeek = day, DishId = dishId, SortOrder = i + 1 });
                }
            }
            context.WeeklyMenuTemplates.Add(template);
        }
        await context.SaveChangesAsync();
    }
}
