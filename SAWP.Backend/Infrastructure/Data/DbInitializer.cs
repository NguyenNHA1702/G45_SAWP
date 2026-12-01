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
            ("DocumentType", "DOC_CHUYEN_TRUONG", "Đơn xin chuyển trường", 3),
            ("DocumentType", "DOC_MIEN_GIAM_HOC_PHI", "Đơn đề nghị miễn, giảm học phí", 4),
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
    // or the username/email already belongs to another account.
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
        var username = options.Username?.Trim();
        var email = options.Email?.Trim();
        if (string.IsNullOrWhiteSpace(username) || string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(options.Password))
        {
            throw new InvalidOperationException($"{section}: Username, Email and Password are all required to create the first admin account.");
        }

        if (!PasswordPolicy.IsValid(options.Password))
        {
            throw new InvalidOperationException($"{section}:Password must have at least {PasswordPolicy.MinLength} characters with an upper-case letter, a lower-case letter, a digit and a special character.");
        }

        var taken = await context.Users.AnyAsync(u => u.Username.ToLower() == username.ToLower() || u.Email.ToLower() == email.ToLower());
        if (taken)
        {
            throw new InvalidOperationException($"{section}: the username or email already belongs to another account.");
        }

        var adminRoleId = await context.Roles.Where(r => r.Name == adminRoleName).Select(r => r.Id).SingleAsync();
        var admin = new User
        {
            Username = username,
            Email = email,
            FullName = string.IsNullOrWhiteSpace(options.FullName) ? username : options.FullName.Trim(),
            PasswordHash = BCrypt.Net.BCrypt.HashPassword(options.Password),
            Status = AccountStatus.Active
        };
        admin.UserRoles.Add(new UserRole { RoleId = adminRoleId });
        context.Users.Add(admin);
        await context.SaveChangesAsync();

        return FirstAdminResult.Created;
    }

    // Demo accounts (shared default password) and sample school data.
    // Development and demo environments only; never run against production.
    public static async Task SeedDemoDataAsync(ApplicationDbContext context)
    {
        await SeedRolesAsync(context);

        var rolesMap = await context.Roles.ToDictionaryAsync(r => r.Name, r => r.Id);
        var defaultPasswordHash = BCrypt.Net.BCrypt.HashPassword("Password@123");

        // ====================================================================
        // 2. USERS & STAFF/GUARDIAN PROFILES
        // ====================================================================

        // 1. Admin
        var adminUser = await context.Users.FirstOrDefaultAsync(u => u.Username == "admin");
        if (adminUser == null)
        {
            adminUser = new User
            {
                Username = "admin",
                Email = "admin@sawp.edu.vn",
                FullName = "Quản trị viên Hệ thống",
                PasswordHash = defaultPasswordHash,
                Status = AccountStatus.Active
            };
            context.Users.Add(adminUser);
            await context.SaveChangesAsync();
            context.UserRoles.Add(new UserRole { UserId = adminUser.Id, RoleId = rolesMap[UserRoles.Admin.ToString()] });
        }

        // 2. SchoolBoard
        var boardUser = await context.Users.FirstOrDefaultAsync(u => u.Username == "board1");
        if (boardUser == null)
        {
            boardUser = new User
            {
                Username = "board1",
                Email = "hieutruong@sawp.edu.vn",
                FullName = "Thầy Trần Đức Minh (Hiệu trưởng)",
                PhoneNumber = "0901234567",
                PasswordHash = defaultPasswordHash,
                Status = AccountStatus.Active
            };
            context.Users.Add(boardUser);
            await context.SaveChangesAsync();
            context.UserRoles.Add(new UserRole { UserId = boardUser.Id, RoleId = rolesMap[UserRoles.SchoolBoard.ToString()] });

            var staffProfile = new StaffProfile
            {
                UserId = boardUser.Id,
                StaffCode = "BGH001",
                Position = "Hiệu trưởng",
                Department = "Ban Giám hiệu",
                IsHomeroomTeacher = false
            };
            context.StaffProfiles.Add(staffProfile);
        }

        // 3. OfficeStaff
        var officeUser = await context.Users.FirstOrDefaultAsync(u => u.Username == "office1");
        if (officeUser == null)
        {
            officeUser = new User
            {
                Username = "office1",
                Email = "giaovu@sawp.edu.vn",
                FullName = "Cô Phạm Thu Hà (Giáo vụ)",
                PhoneNumber = "0944556677",
                PasswordHash = defaultPasswordHash,
                Status = AccountStatus.Active
            };
            context.Users.Add(officeUser);
            await context.SaveChangesAsync();
            context.UserRoles.Add(new UserRole { UserId = officeUser.Id, RoleId = rolesMap[UserRoles.OfficeStaff.ToString()] });

            var staffProfile = new StaffProfile
            {
                UserId = officeUser.Id,
                StaffCode = "GVU001",
                Position = "Chuyên viên Giáo vụ",
                Department = "Phòng Giáo vụ",
                IsHomeroomTeacher = false
            };
            context.StaffProfiles.Add(staffProfile);
        }

        // 4. Teacher (teacher1 - GVCN lớp 1A)
        var teacherUser = await context.Users.FirstOrDefaultAsync(u => u.Username == "teacher1");
        if (teacherUser == null)
        {
            teacherUser = new User
            {
                Username = "teacher1",
                Email = "teacher1@sawp.edu.vn",
                FullName = "Cô Nguyễn Mai Hương (GVCN)",
                PhoneNumber = "0987654321",
                PasswordHash = defaultPasswordHash,
                Status = AccountStatus.Active
            };
            context.Users.Add(teacherUser);
            await context.SaveChangesAsync();
            context.UserRoles.Add(new UserRole { UserId = teacherUser.Id, RoleId = rolesMap[UserRoles.Teacher.ToString()] });

            var staffProfile = new StaffProfile
            {
                UserId = teacherUser.Id,
                StaffCode = "GV001",
                Position = "Giáo viên chủ nhiệm",
                Department = "Khối 1",
                IsHomeroomTeacher = true
            };
            context.StaffProfiles.Add(staffProfile);
        }

        // 4b. Demo teachers 2-13 (teacher2..teacher13, staff codes GV002..GV013): one homeroom teacher per demo class
        // (the class-to-teacher map is the same in scripts/demo/seed_demo_via_api.py and make_demo_import_data.py).
        var demoTeacherNames = new[]
        {
            "Thầy Lê Hoàng Nam (GVCN 1B)", "Cô Vũ Thị Lan Anh (GVCN 1C)", "Cô Đỗ Thu Trang (GVCN 2A)",
            "Thầy Phan Quốc Việt (GVCN 2B)", "Cô Hoàng Thị Ngọc (GVCN 3A)", "Thầy Bùi Anh Tuấn (GVCN 3B)",
            "Cô Đặng Thanh Hà (GVCN 3C)", "Thầy Trịnh Minh Đức (GVCN 4A)", "Cô Lý Mỹ Linh (GVCN 4B)",
            "Thầy Ngô Gia Khánh (GVCN 5A)", "Cô Đinh Thùy Dương (GVCN 5B)", "Cô Mai Thanh Thảo (GVCN 5C)",
        };
        for (var i = 0; i < demoTeacherNames.Length; i++)
        {
            var n = i + 2;
            var username = $"teacher{n}";
            if (await context.Users.AnyAsync(u => u.Username == username)) continue;
            var teacher = new User
            {
                Username = username,
                Email = $"teacher{n}@sawp.edu.vn",
                FullName = demoTeacherNames[i],
                PhoneNumber = $"09876543{n:00}",
                PasswordHash = defaultPasswordHash,
                Status = AccountStatus.Active
            };
            context.Users.Add(teacher);
            await context.SaveChangesAsync();
            context.UserRoles.Add(new UserRole { UserId = teacher.Id, RoleId = rolesMap[UserRoles.Teacher.ToString()] });
            context.StaffProfiles.Add(new StaffProfile
            {
                UserId = teacher.Id,
                StaffCode = $"GV{n:000}",
                Position = "Giáo viên chủ nhiệm",
                Department = $"Khối {new[] { 1, 1, 2, 2, 3, 3, 3, 4, 4, 5, 5, 5 }[i]}",
                IsHomeroomTeacher = true
            });
            await context.SaveChangesAsync();
        }

        // 5. ServiceStaff
        var kitchenUser = await context.Users.FirstOrDefaultAsync(u => u.Username == "kitchen1");
        if (kitchenUser == null)
        {
            kitchenUser = new User
            {
                Username = "kitchen1",
                Email = "kitchen1@sawp.edu.vn",
                FullName = "Bếp trưởng Lê Thị Bích",
                PhoneNumber = "0933221100",
                PasswordHash = defaultPasswordHash,
                Status = AccountStatus.Active
            };
            context.Users.Add(kitchenUser);
            await context.SaveChangesAsync();
            context.UserRoles.Add(new UserRole { UserId = kitchenUser.Id, RoleId = rolesMap[UserRoles.ServiceStaff.ToString()] });

            var staffProfile = new StaffProfile
            {
                UserId = kitchenUser.Id,
                StaffCode = "NV001",
                Position = "Bếp trưởng",
                Department = "Tổ Bán trú",
                IsHomeroomTeacher = false
            };
            context.StaffProfiles.Add(staffProfile);
        }

        // 6. Parent (parent1)
        var parentUser = await context.Users.FirstOrDefaultAsync(u => u.Username == "parent1");
        if (parentUser == null)
        {
            parentUser = new User
            {
                Username = "parent1",
                Email = "parent1@gmail.com",
                FullName = "Phụ huynh Trần Văn Nam",
                PhoneNumber = "0912345678",
                PasswordHash = defaultPasswordHash,
                Status = AccountStatus.Active
            };
            context.Users.Add(parentUser);
            await context.SaveChangesAsync();
            context.UserRoles.Add(new UserRole { UserId = parentUser.Id, RoleId = rolesMap[UserRoles.Parent.ToString()] });

            var guardian = new Guardian
            {
                UserId = parentUser.Id,
                FullName = parentUser.FullName,
                PhoneNumber = parentUser.PhoneNumber,
                Email = parentUser.Email,
                IdentityCardNumber = "001200123456",
                Occupation = "Kỹ sư",
                Address = "Hà Nội"
            };
            context.Guardians.Add(guardian);
        }

        await context.SaveChangesAsync();

        var teacherStaff = await context.StaffProfiles.FirstOrDefaultAsync(sp => sp.UserId == teacherUser.Id);
        var guardianObj = await context.Guardians.FirstOrDefaultAsync(g => g.UserId == parentUser.Id);

        // ====================================================================
        // 3. SCHOOL YEAR & CALENDAR
        // ====================================================================
        var schoolYear = await context.SchoolYears.FirstOrDefaultAsync(sy => sy.YearName == "2026-2027" || sy.YearName == "Năm học 2026-2027" || sy.IsActive);
        if (schoolYear == null)
        {
            schoolYear = new SchoolYear
            {
                YearName = "2026-2027",
                StartDate = new DateTime(2026, 9, 1),
                EndDate = new DateTime(2027, 6, 30),
                IsActive = true
            };
            context.SchoolYears.Add(schoolYear);
            await context.SaveChangesAsync();
        }
        else if (schoolYear.YearName != "2026-2027" && !schoolYear.YearName.Contains("2026-2027"))
        {
            schoolYear.YearName = "2026-2027";
            await context.SaveChangesAsync();
        }

        // Đảm bảo ngày hôm nay là ngày học (nếu rơi vào cuối tuần thì đánh dấu học bù để luôn có dữ liệu vận hành hôm nay)
        var today = DateTime.Today;
        var existingTodayCal = await context.SchoolCalendarDays
            .FirstOrDefaultAsync(d => d.Date == today && d.SchoolYearId == schoolYear.Id);
        bool isWeekendToday = today.DayOfWeek == DayOfWeek.Saturday || today.DayOfWeek == DayOfWeek.Sunday;
        if (existingTodayCal == null)
        {
            context.SchoolCalendarDays.Add(new SchoolCalendarDay
            {
                SchoolYearId = schoolYear.Id,
                Date = today,
                IsSchoolDay = true,
                Note = isWeekendToday ? "Ngày học bù" : "Ngày học bình thường"
            });
            await context.SaveChangesAsync();
        }
        else if (!existingTodayCal.IsSchoolDay)
        {
            existingTodayCal.IsSchoolDay = true;
            existingTodayCal.Note = isWeekendToday ? "Ngày học bù" : "Ngày học bình thường";
            await context.SaveChangesAsync();
        }


        // ====================================================================
        // 4. CLASSES
        // ====================================================================
        var class1A = await context.Classes.FirstOrDefaultAsync(c => c.ClassName == "1A" && c.SchoolYearId == schoolYear.Id);
        if (class1A == null)
        {
            class1A = new Class
            {
                SchoolYearId = schoolYear.Id,
                HomeroomTeacherId = teacherStaff?.Id,
                ClassName = "1A",
                Grade = 1,
                RoomNumber = "P101",
                Capacity = 35,
                Status = "Active"
            };
            context.Classes.Add(class1A);
            await context.SaveChangesAsync();
        }
        else if (class1A.HomeroomTeacherId == null && teacherStaff != null)
        {
            class1A.HomeroomTeacherId = teacherStaff.Id;
            await context.SaveChangesAsync();
        }

        var class1B = await context.Classes.FirstOrDefaultAsync(c => c.ClassName == "1B" && c.SchoolYearId == schoolYear.Id);
        if (class1B == null)
        {
            class1B = new Class
            {
                SchoolYearId = schoolYear.Id,
                HomeroomTeacherId = null,
                ClassName = "1B",
                Grade = 1,
                RoomNumber = "P102",
                Capacity = 35,
                Status = "Active"
            };
            context.Classes.Add(class1B);
            await context.SaveChangesAsync();
        }

        var class1C = await context.Classes.FirstOrDefaultAsync(c => c.ClassName == "1C" && c.SchoolYearId == schoolYear.Id);
        if (class1C == null)
        {
            class1C = new Class
            {
                SchoolYearId = schoolYear.Id,
                HomeroomTeacherId = null,
                ClassName = "1C",
                Grade = 1,
                RoomNumber = "P103",
                Capacity = 35,
                Status = "Active"
            };
            context.Classes.Add(class1C);
            await context.SaveChangesAsync();
        }


        // ====================================================================
        // 5. CLASS SCHEDULES (Phân công thời khóa biểu tiết 1 cho teacher1)
        // ====================================================================
        if (teacherStaff != null && !await context.ClassSchedules.AnyAsync(cs => cs.ClassId == class1B.Id && cs.TeacherStaffId == teacherStaff.Id))
        {
            foreach (DayOfWeek dow in new[] { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday })
            {
                context.ClassSchedules.Add(new ClassSchedule
                {
                    ClassId = class1B.Id,
                    SchoolYearId = schoolYear.Id,
                    DayOfWeek = dow,
                    Period = 1,
                    Subject = "Tiếng Việt",
                    TeacherStaffId = teacherStaff.Id,
                    EffectiveFrom = new DateTime(2026, 9, 1),
                    IsActive = true
                });
            }
            await context.SaveChangesAsync();
        }

    }

    private static async Task SeedLunchMenuCatalogAsync(ApplicationDbContext context)
    {
        if (!await context.Dishes.AnyAsync())
        {
            var defaultDishes = new List<Dish>
            {
                // Tinh bột
                new() { Name = "Cơm trắng dẻo", Category = DishCategory.Starch, SuitableMealTypes = "StandardLunch,VegetarianLunch" },
                new() { Name = "Cơm mềm / Cháo dinh dưỡng", Category = DishCategory.Starch, SuitableMealTypes = "SpecialDiet" },
                // Món mặn
                new() { Name = "Thịt gà kho nấm hương", Category = DishCategory.MainDish, SuitableMealTypes = "StandardLunch" },
                new() { Name = "Cá basa sốt cà chua", Category = DishCategory.MainDish, SuitableMealTypes = "StandardLunch", AllergenTags = "seafood" },
                new() { Name = "Thịt lợn rim tiêu", Category = DishCategory.MainDish, SuitableMealTypes = "StandardLunch" },
                new() { Name = "Trứng đúc thịt hấp", Category = DishCategory.MainDish, SuitableMealTypes = "StandardLunch", AllergenTags = "egg" },
                new() { Name = "Bò hầm khoai tây cà rốt", Category = DishCategory.MainDish, SuitableMealTypes = "StandardLunch" },
                new() { Name = "Thịt nạc thăn hấp mềm", Category = DishCategory.MainDish, SuitableMealTypes = "StandardLunch,SpecialDiet" },
                new() { Name = "Đậu phụ sốt cà chua", Category = DishCategory.MainDish, SuitableMealTypes = "VegetarianLunch,StandardLunch", AllergenTags = "soy" },
                new() { Name = "Nấm đùi gà kho xì dầu", Category = DishCategory.MainDish, SuitableMealTypes = "VegetarianLunch", AllergenTags = "soy" },
                // Món rau / phụ
                new() { Name = "Rau cải ngọt xào tỏi", Category = DishCategory.SideDish, SuitableMealTypes = "StandardLunch,VegetarianLunch" },
                new() { Name = "Đậu cove xào thịt băm", Category = DishCategory.SideDish, SuitableMealTypes = "StandardLunch" },
                new() { Name = "Su su xào cà rốt", Category = DishCategory.SideDish, SuitableMealTypes = "StandardLunch,VegetarianLunch" },
                new() { Name = "Rau củ luộc thập cẩm", Category = DishCategory.SideDish, SuitableMealTypes = "StandardLunch,VegetarianLunch,SpecialDiet" },
                // Canh
                new() { Name = "Canh bí đỏ nấu tôm tươi", Category = DishCategory.Soup, SuitableMealTypes = "StandardLunch", AllergenTags = "seafood" },
                new() { Name = "Canh cua mồng tơi", Category = DishCategory.Soup, SuitableMealTypes = "StandardLunch", AllergenTags = "seafood" },
                new() { Name = "Canh rau ngót thịt băm", Category = DishCategory.Soup, SuitableMealTypes = "StandardLunch,SpecialDiet" },
                new() { Name = "Canh sườn non hầm củ quả", Category = DishCategory.Soup, SuitableMealTypes = "StandardLunch" },
                new() { Name = "Canh nấm hạt sen", Category = DishCategory.Soup, SuitableMealTypes = "VegetarianLunch,SpecialDiet" },
                // Tráng miệng
                new() { Name = "Chuối tiêu tráng miệng", Category = DishCategory.Dessert, SuitableMealTypes = "StandardLunch,VegetarianLunch,SpecialDiet" },
                new() { Name = "Sữa chua men sống", Category = DishCategory.Dessert, SuitableMealTypes = "StandardLunch,VegetarianLunch,SpecialDiet", AllergenTags = "dairy" },
                new() { Name = "Dưa hấu tươi", Category = DishCategory.Dessert, SuitableMealTypes = "StandardLunch,VegetarianLunch" },
                new() { Name = "Cam tươi", Category = DishCategory.Dessert, SuitableMealTypes = "StandardLunch,VegetarianLunch,SpecialDiet" },
                new() { Name = "Bánh flan caramel", Category = DishCategory.Dessert, SuitableMealTypes = "StandardLunch", AllergenTags = "egg,dairy" },
            };

            context.Dishes.AddRange(defaultDishes);
            await context.SaveChangesAsync();
        }

        var dishByName = await context.Dishes.ToDictionaryAsync(d => d.Name, d => d.Id);

        if (!await context.WeeklyMenuTemplates.AnyAsync())
        {
            var templateA = new WeeklyMenuTemplate
            {
                Name = "Thực đơn Tuần A – Cân bằng dinh dưỡng",
                Description = "Thực đơn chuẩn 5 ngày Thứ 2 – Thứ 6, đầy đủ 3 chế độ (Tiêu chuẩn, Ăn chay, Đặc biệt).",
                IsActive = true
            };
            var templateB = new WeeklyMenuTemplate
            {
                Name = "Thực đơn Tuần B – Đổi vị nhẹ bụng",
                Description = "Thực đơn tuần luân phiên ưu tiên món hấp, canh thanh mát cho học sinh tiểu học.",
                IsActive = true
            };
            context.WeeklyMenuTemplates.AddRange(templateA, templateB);
            await context.SaveChangesAsync();

            var stdWeekA = new Dictionary<int, string[]>
            {
                [1] = new[] { "Cơm trắng dẻo", "Thịt gà kho nấm hương", "Rau cải ngọt xào tỏi", "Canh bí đỏ nấu tôm tươi", "Chuối tiêu tráng miệng" },
                [2] = new[] { "Cơm trắng dẻo", "Cá basa sốt cà chua", "Đậu cove xào thịt băm", "Canh cua mồng tơi", "Sữa chua men sống" },
                [3] = new[] { "Cơm trắng dẻo", "Thịt lợn rim tiêu", "Đậu phụ sốt cà chua", "Canh rau ngót thịt băm", "Dưa hấu tươi" },
                [4] = new[] { "Cơm trắng dẻo", "Trứng đúc thịt hấp", "Su su xào cà rốt", "Canh sườn non hầm củ quả", "Cam tươi" },
                [5] = new[] { "Cơm trắng dẻo", "Bò hầm khoai tây cà rốt", "Rau củ luộc thập cẩm", "Canh rau ngót thịt băm", "Bánh flan caramel" },
            };

            var vegCommon = new[] { "Cơm trắng dẻo", "Đậu phụ sốt cà chua", "Nấm đùi gà kho xì dầu", "Rau củ luộc thập cẩm", "Canh nấm hạt sen", "Chuối tiêu tráng miệng" };
            var spcCommon = new[] { "Cơm mềm / Cháo dinh dưỡng", "Thịt nạc thăn hấp mềm", "Rau củ luộc thập cẩm", "Canh rau ngót thịt băm", "Cam tươi" };

            void AddDayItems(WeeklyMenuTemplate tpl, int dayOfWeek, MealType mealType, string[] names)
            {
                for (int i = 0; i < names.Length; i++)
                {
                    if (!dishByName.TryGetValue(names[i], out var dishId)) continue;
                    tpl.Items.Add(new WeeklyMenuTemplateItem
                    {
                        DayOfWeek = dayOfWeek,
                        MealType = mealType,
                        DishId = dishId,
                        SortOrder = i + 1
                    });
                }
            }

            foreach (var kv in stdWeekA)
            {
                AddDayItems(templateA, kv.Key, MealType.StandardLunch, kv.Value);
                AddDayItems(templateA, kv.Key, MealType.VegetarianLunch, vegCommon);
                AddDayItems(templateA, kv.Key, MealType.SpecialDiet, spcCommon);

                var shiftedDay = kv.Key == 5 ? 1 : kv.Key + 1;
                AddDayItems(templateB, kv.Key, MealType.StandardLunch, stdWeekA[shiftedDay]);
                AddDayItems(templateB, kv.Key, MealType.VegetarianLunch, vegCommon);
                AddDayItems(templateB, kv.Key, MealType.SpecialDiet, spcCommon);
            }

            await context.SaveChangesAsync();
        }
        else
        {
            var legacyTemplates = await context.WeeklyMenuTemplates
                .Where(t => t.Name.StartsWith("Mẫu Tuần "))
                .ToListAsync();
            if (legacyTemplates.Count > 0)
            {
                foreach (var lt in legacyTemplates)
                {
                    lt.Name = "Thực đơn " + lt.Name["Mẫu ".Length..];
                }
                await context.SaveChangesAsync();
            }
        }

        // Gắn thực đơn chi tiết cho các LunchServiceDay đang phục vụ chưa có món trong DB
        var serviceDaysWithoutDishes = await context.LunchServiceDays
            .Include(d => d.Dishes)
            .Where(d => d.IsServing && !d.Dishes.Any())
            .ToListAsync();

        if (serviceDaysWithoutDishes.Count > 0)
        {
            var templateA = await context.WeeklyMenuTemplates
                .Include(t => t.Items)
                .FirstOrDefaultAsync();
            if (templateA != null)
            {
                foreach (var sDay in serviceDaysWithoutDishes)
                {
                    var dow = sDay.Date.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)sDay.Date.DayOfWeek;
                    var effectiveDow = dow is >= 1 and <= 5 ? dow : 1;
                    var matchingItems = templateA.Items.Where(i => i.DayOfWeek == effectiveDow).ToList();
                    foreach (var item in matchingItems)
                    {
                        context.LunchServiceDayDishes.Add(new LunchServiceDayDish
                        {
                            LunchServiceDayId = sDay.Id,
                            MealType = item.MealType,
                            DishId = item.DishId,
                            SortOrder = item.SortOrder
                        });
                    }
                }
                await context.SaveChangesAsync();
            }
        }
    }
}
