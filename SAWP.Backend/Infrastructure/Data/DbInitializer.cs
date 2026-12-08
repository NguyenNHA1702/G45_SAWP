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
        await SeedSystemMetadataAsync(context);
    }

    private static async Task SeedSystemMetadataAsync(ApplicationDbContext context)
    {
        var permSeed = new (string Code, string Name, string Module, string Desc)[]
        {
            ("STUDENTS_VIEW", "Xem hồ sơ học sinh", "Học sinh", "Xem danh sách và thông tin học sinh"),
            ("STUDENTS_MANAGE", "Quản lý hồ sơ học sinh", "Học sinh", "Thêm, sửa, nhập Excel và cập nhật phụ huynh"),
            ("CLASSES_MANAGE", "Quản lý lớp học & năm học", "Lớp học", "Tạo, sửa lớp, gán GVCN và xếp lớp"),
            ("ATTENDANCE_RECORD", "Điểm danh học sinh", "Chuyên cần", "Thực hiện điểm danh và chỉnh sửa theo quy định"),
            ("LEAVE_APPROVE", "Duyệt đơn xin nghỉ học", "Đơn nghỉ", "GVCN duyệt <= 3 ngày; BGH duyệt > 3 ngày"),
            ("REQUESTS_PROCESS", "Xử lý đơn hành chính", "Đơn hành chính", "Tiếp nhận, thẩm định, phát hành hoặc phê duyệt"),
            ("LUNCH_OPERATE", "Vận hành bếp ăn bán trú", "Bán trú", "Cấu hình thực đơn, ngày phục vụ và chốt suất"),
            ("CONTACT_BOOK_POST", "Đăng bảng tin & nhận xét lớp", "Sổ liên lạc", "GVCN đăng bài và viết phiếu nhận xét tuần"),
            ("REPORTS_VIEW", "Xem báo cáo thống kê", "Báo cáo", "Tra cứu báo cáo chuyên cần, bán trú, đơn từ"),
            ("BROADCAST_SEND", "Phát thông báo nhà trường", "Thông báo", "Gửi thông báo chung toàn trường/khối/lớp"),
            ("USERS_MANAGE", "Quản lý tài khoản & vai trò", "Quản trị", "Tạo tài khoản, gán vai trò, khóa/mở và liên kết hồ sơ"),
            ("SYSTEM_CONFIG", "Cấu hình danh mục & mẫu thông báo", "Quản trị", "Quản lý lịch năm học, danh mục tham chiếu và mẫu thông báo"),
        };

        foreach (var p in permSeed)
        {
            if (!await context.Permissions.AnyAsync(x => x.Code == p.Code))
            {
                context.Permissions.Add(new Permission { Code = p.Code, Name = p.Name, Module = p.Module, Description = p.Desc });
            }
        }
        await context.SaveChangesAsync();

        if (!await context.RolePermissions.AnyAsync())
        {
            var roleMap = await context.Roles.ToDictionaryAsync(r => r.Name, r => r.Id);
            var permMap = await context.Permissions.ToDictionaryAsync(p => p.Code, p => p.Id);

            var defaultGrants = new Dictionary<string, string[]>
            {
                ["Admin"] = new[] { "USERS_MANAGE", "SYSTEM_CONFIG" },
                ["SchoolBoard"] = new[] { "STUDENTS_VIEW", "LEAVE_APPROVE", "REQUESTS_PROCESS", "REPORTS_VIEW", "BROADCAST_SEND" },
                ["OfficeStaff"] = new[] { "STUDENTS_VIEW", "STUDENTS_MANAGE", "CLASSES_MANAGE", "ATTENDANCE_RECORD", "REQUESTS_PROCESS", "REPORTS_VIEW", "BROADCAST_SEND" },
                ["Teacher"] = new[] { "STUDENTS_VIEW", "ATTENDANCE_RECORD", "LEAVE_APPROVE", "CONTACT_BOOK_POST", "REPORTS_VIEW" },
                ["ServiceStaff"] = new[] { "LUNCH_OPERATE", "REPORTS_VIEW" },
                ["Parent"] = Array.Empty<string>()
            };

            foreach (var (rName, pCodes) in defaultGrants)
            {
                if (!roleMap.TryGetValue(rName, out var rId)) continue;
                foreach (var pCode in pCodes)
                {
                    if (permMap.TryGetValue(pCode, out var pId))
                    {
                        context.RolePermissions.Add(new RolePermission { RoleId = rId, PermissionId = pId, IsGranted = true });
                    }
                }
            }
            await context.SaveChangesAsync();
        }

        var refSeed = new (string Category, string Code, string Label, int Sort)[]
        {
            ("DocumentType", "DOC_XAC_NHAN_HS", "Giấy xác nhận học sinh", 1),
            ("DocumentType", "DOC_BANG_DIEM_REN_LUYEN", "Giấy xác nhận kết quả rèn luyện", 2),
            ("DocumentType", "DOC_MIEN_GIAM_HOC_PHI", "Đơn đề nghị miễn, giảm học phí", 3),
            ("Relationship", "REL_CHA", "Cha", 1),
            ("Relationship", "REL_ME", "Mẹ", 2),
            ("Relationship", "REL_ONG_BA", "Ông/Bà", 3),
            ("Relationship", "REL_NGUOI_GIAM_HO", "Người giám hộ", 4),
            ("Allergen", "ALG_HAI_SAN", "Hải sản (Tôm, Cua, Cá)", 1),
            ("Allergen", "ALG_DAU_PHONG", "Đậu phộng / Hạt", 2),
            ("Allergen", "ALG_TRUNG_SUA", "Trứng & Sữa", 3),
            ("Allergen", "ALG_DAU_NANH", "Đậu nành", 4),
        };

        foreach (var r in refSeed)
        {
            if (!await context.ReferenceItems.AnyAsync(x => x.Category == r.Category && x.Code == r.Code))
            {
                context.ReferenceItems.Add(new ReferenceItem { Category = r.Category, Code = r.Code, Label = r.Label, SortOrder = r.Sort, IsActive = true });
            }
        }

        var tplSeed = new (string Code, string Title, string Body)[]
        {
            ("LEAVE_APPROVED", "Đơn xin nghỉ học đã được duyệt", "Đơn {RequestNumber} cho học sinh {StudentName} đã được phê duyệt."),
            ("LUNCH_WINDOW_OPEN", "Mở kỳ đăng ký suất ăn bán trú", "Kính mời phụ huynh đăng ký suất ăn tháng {TargetMonth} cho học sinh trước ngày 28 hàng tháng."),
            ("EVALUATION_CREATED", "Phiếu nhận xét tuần mới", "GVCN đã gửi phiếu nhận xét tuần {WeekNumber} của em {StudentName}. Vui lòng xem và ký xác nhận."),
            ("REQUEST_AMENDMENT", "Yêu cầu bổ sung hồ sơ đơn hành chính", "Đơn {RequestNumber} cần bổ sung thông tin: {AmendmentNotes}."),
            ("EMAIL_CHANGE_CONFIRM", "Xác nhận thay đổi Email đăng nhập", "Yêu cầu đổi email sang {NewEmail} đang chờ xác nhận qua liên kết bảo mật."),
        };

        foreach (var t in tplSeed)
        {
            if (!await context.NotificationTemplates.AnyAsync(x => x.Code == t.Code))
            {
                context.NotificationTemplates.Add(new NotificationTemplate { Code = t.Code, TitleTemplate = t.Title, BodyTemplate = t.Body, IsActive = true });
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
                    ClassName = c.Name, Grade = c.Grade, RoomNumber = c.Room, Capacity = c.Capacity, Status = "Active"
                });
            }
            else if (c.Teacher == 1 && cls.HomeroomTeacherId == null && teacherStaff != null)
            {
                cls.HomeroomTeacherId = teacherStaff.Id;
            }
            await context.SaveChangesAsync();
        }

        // 4. Class schedule: teacher1 teaches period 1 of class 1B.
        var class1B = await context.Classes.FirstOrDefaultAsync(c => c.ClassName == "1B" && c.SchoolYearId == schoolYear.Id);
        if (class1B != null && teacherStaff != null && !await context.ClassSchedules.AnyAsync(cs => cs.ClassId == class1B.Id && cs.TeacherStaffId == teacherStaff.Id))
        {
            foreach (var dow in new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday })
            {
                context.ClassSchedules.Add(new ClassSchedule
                {
                    ClassId = class1B.Id, SchoolYearId = schoolYear.Id, DayOfWeek = dow, Period = 1, Subject = "Tiếng Việt",
                    TeacherStaffId = teacherStaff.Id, EffectiveFrom = DemoSeedData.Date(data.SchoolYear.Start), IsActive = true
                });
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
        var staffByCode = await context.StaffProfiles.ToDictionaryAsync(sp => sp.StaffCode, sp => sp);
        var classByName = new Dictionary<string, Class>();
        foreach (var c in data.Classes)
        {
            var cls = await context.Classes.FirstOrDefaultAsync(x => x.ClassName == c.Name && x.SchoolYearId == schoolYear.Id);
            if (cls == null)
            {
                cls = new Class { SchoolYearId = schoolYear.Id, ClassName = c.Name, Grade = c.Grade, RoomNumber = c.Room, Capacity = c.Capacity, Status = "Active" };
                context.Classes.Add(cls);
            }
            if (cls.HomeroomTeacherId == null && staffByCode.TryGetValue($"GV{c.Teacher:000}", out var staff)) cls.HomeroomTeacherId = staff.Id;
            classByName[c.Name] = cls;
        }
        await context.SaveChangesAsync();

        // Students, their guardians and class assignments.
        var parent1Guardian = await context.Guardians.FirstAsync(g => g.User!.Email == DemoSeedData.Parent1Email);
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
            var guardian = n == data.Students.Parent1Student.N
                ? parent1Guardian
                : new Guardian { FullName = row.GuardianName, PhoneNumber = row.GuardianPhone, Email = row.GuardianEmail, Occupation = row.GuardianOccupation, Address = row.GuardianAddress };
            student.StudentGuardians.Add(new StudentGuardian { Guardian = guardian, Relationship = (RelationshipTypes)row.Relationship, IsPrimaryContact = true, ContactOrder = 1, ManagesInApp = true });
            student.ClassAssignments.Add(new ClassAssignment { Class = classByName[row.ClassName], AcademicYear = schoolYear.YearName, StartDate = yearStart, IsActive = true });
            context.Students.Add(student);
            students[n] = student;
            guardians[n] = guardian;
        }
        // A sibling link makes the sibling's guardian the child's first contact and its manager in the app; the child's
        // own guardian stays as contact 2 (OVR-12: one managing guardian per student)
        foreach (var link in data.Students.SiblingLinks)
        {
            var child = students[link.Student];
            foreach (var own in child.StudentGuardians)
            {
                own.ContactOrder = 2;
                own.IsPrimaryContact = false;
                own.ManagesInApp = false;
            }
            child.StudentGuardians.Add(new StudentGuardian
            {
                Guardian = guardians[link.GuardianOf], Relationship = (RelationshipTypes)data.Student(link.GuardianOf).Relationship,
                IsPrimaryContact = true, ContactOrder = 1, ManagesInApp = true
            });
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

        // Lunch registrations and attendance sheets.
        for (var n = 1; n <= data.StudentCount; n++)
        {
            var student = students[n];
            var className = data.Student(n).ClassName;
            if (data.LunchRegistered(n))
            {
                var meal = data.LunchMeal(n);
                foreach (var day in days)
                {
                    context.LunchRegistrations.Add(new LunchRegistration
                    {
                        StudentId = student.Id, Date = day, MealType = Enum.Parse<MealType>(meal), IsActive = true,
                        Remarks = meal == "SpecialDiet" ? data.Lunch.SpecialDietRemarks : null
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
        var reviewerId = teacherUserByClass[data.Student(data.Leave.Student).ClassName];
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
                    context.LunchServiceDayDishes.Add(new LunchServiceDayDish { LunchServiceDay = serviceDay, MealType = item.MealType, DishId = item.DishId, SortOrder = item.SortOrder });
            }
            await context.SaveChangesAsync();
        }
    }

    private static async Task SeedLunchMenuCatalogAsync(ApplicationDbContext context, DemoSeedData data)
    {
        if (!await context.Dishes.AnyAsync())
        {
            string MealCodes(List<string> meals) => string.Join(",", meals.Select(m => m switch { "S" => "StandardLunch", "V" => "VegetarianLunch", _ => "SpecialDiet" }));
            context.Dishes.AddRange(data.Dishes.Select(d => new Dish
            {
                Name = d.Name, Category = Enum.Parse<DishCategory>(d.Category), SuitableMealTypes = MealCodes(d.Meals), AllergenTags = d.Allergens
            }));
            await context.SaveChangesAsync();
        }

        if (await context.WeeklyMenuTemplates.AnyAsync()) return;
        var dishByName = await context.Dishes.ToDictionaryAsync(d => d.Name, d => d.Id);
        var week = data.MenuWeeks;
        foreach (var spec in data.MenuTemplates)
        {
            var template = new WeeklyMenuTemplate { Name = spec.Name, Description = spec.Description, IsActive = true };
            for (var day = 1; day <= 5; day++)
            {
                void AddItems(MealType meal, List<string> names)
                {
                    for (var i = 0; i < names.Count; i++)
                    {
                        if (!dishByName.TryGetValue(names[i], out var dishId)) continue;
                        template.Items.Add(new WeeklyMenuTemplateItem { DayOfWeek = day, MealType = meal, DishId = dishId, SortOrder = i + 1 });
                    }
                }
                AddItems(MealType.StandardLunch, week.StandardWeek[(day - 1 + spec.Shift) % 5]);
                AddItems(MealType.VegetarianLunch, week.Vegetarian);
                AddItems(MealType.SpecialDiet, week.SpecialDiet);
            }
            context.WeeklyMenuTemplates.Add(template);
        }
        await context.SaveChangesAsync();
    }
}
