using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Core.Common;
using Core.Constants;
using Core.DTOs;
using Core.Entities;
using Core.Enums;
using FluentAssertions;
using Moq;
using Services.Implementations;
using Services.Interfaces;
using Xunit;

namespace SAWP.UnitTests;

/// <summary>SSAWP-98: account creation (UC-53, BR-63), status changes (BR-48) and administrator-assisted reset (UC-60, BR-65).</summary>
public class AdminServiceTests : TestBase
{
    private readonly Mock<IAccountLinkService> _linksMock = new();
    private readonly AdminService _service;
    private readonly List<User> _users = new();
    private readonly List<StaffProfile> _staffProfiles = new();

    public AdminServiceTests()
    {
        _linksMock.Setup(l => l.SendActivationLinkAsync(It.IsAny<User>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        SetupRepository(_users);
        SetupRepository(_staffProfiles);
        SetupRepository(new List<Role>
        {
            new() { Id = 1, Name = "Admin" }, new() { Id = 3, Name = "OfficeStaff" }, new() { Id = 4, Name = "Teacher" },
            new() { Id = 6, Name = "Parent" }
        });
        _service = new AdminService(UnitOfWorkMock.Object, AuditServiceMock.Object, _linksMock.Object);
    }

    private static CreateUserRequestDto NewTeacher(string role = "Teacher", bool enableNow = true) => new()
    {
        Email = "gv01@school.vn", FullName = "Nguyễn Thị Lan", Roles = new List<string> { role }, EnableNow = enableNow,
        // OVR-66 (BR-83): a Teacher account needs a staff code
        StaffCode = role == "Teacher" ? "GV101" : null
    };

    private static User Account(int id, string role, AccountStatus status, string hash = "hash") => new()
    {
        Id = id, Email = $"u{id}@school.vn", FullName = "U", PasswordHash = hash, Status = status,
        UserRoles = new List<UserRole> { new() { Role = new Role { Name = role } } }
    };

    [Fact]
    public async Task UTCID01_CreateUser_EnableNowTrue_StartsPendingActivationWithoutPassword_SendsActivationLink()
    {
        var result = await _service.CreateUserAsync(1, NewTeacher(enableNow: true));

        result.Code.Should().Be(SystemMessages.MSG38.Code);
        result.Errors.Should().BeNull();
        var user = _users.Should().ContainSingle().Subject;
        user.Status.Should().Be(AccountStatus.PendingActivation);
        user.PasswordHash.Should().BeEmpty();
        _linksMock.Verify(l => l.SendActivationLinkAsync(user, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UTCID01b_CreateUser_DefaultDisabled_StaysDeactivatedWithoutSendingLink()
    {
        var result = await _service.CreateUserAsync(1, NewTeacher(enableNow: false));

        result.Code.Should().Be(SystemMessages.MSG38.Code);
        var user = _users.Should().ContainSingle().Subject;
        user.Status.Should().Be(AccountStatus.Deactivated);
        user.PasswordHash.Should().BeEmpty();
        _linksMock.Verify(l => l.SendActivationLinkAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UTCID02_CreateUser_EmailFails_AccountKeptAndMSG59Reported()
    {
        _linksMock.Setup(l => l.SendActivationLinkAsync(It.IsAny<User>(), It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var result = await _service.CreateUserAsync(1, NewTeacher(enableNow: true));

        result.Success.Should().BeTrue();
        result.Code.Should().Be(SystemMessages.MSG38.Code);
        result.Errors.Should().ContainSingle().Which.Should().Be(SystemMessages.MSG59.Content);
        _users.Should().ContainSingle();
    }

    [Fact]
    public async Task UTCID03_CreateUser_ParentRole_RefusedWithMSG01()
    {
        var result = await _service.CreateUserAsync(1, NewTeacher("Parent"));

        result.Code.Should().Be(SystemMessages.MSG01.Code);
        _users.Should().BeEmpty();
        _linksMock.VerifyNoOtherCalls();
    }

    [Theory]
    [InlineData(0)]
    [InlineData(2)]
    public async Task UTCID03b_CreateUser_NotExactlyOneRole_RefusedWithMSG01(int roleCount)
    {
        var request = NewTeacher();
        request.Roles = new List<string> { nameof(UserRoles.Teacher), nameof(UserRoles.Admin) }.Take(roleCount).ToList();

        var result = await _service.CreateUserAsync(1, request);

        result.Code.Should().Be(SystemMessages.MSG01.Code);
        _users.Should().BeEmpty();
    }

    [Fact]
    public async Task UTCID06_Deactivate_EndsSessions_ReturnsMSG39()
    {
        var user = Account(7, "Teacher", AccountStatus.Active);
        _users.Add(user);

        var result = await _service.UpdateUserStatusAsync(1, 7, false);

        result.Code.Should().Be(SystemMessages.MSG39.Code);
        user.Status.Should().Be(AccountStatus.Deactivated);
        user.SessionVersion.Should().Be(1);
    }

    [Fact]
    public async Task UTCID07_Activate_PendingActivationAccount_RefusedWithMSG09()
    {
        var user = Account(7, "Teacher", AccountStatus.PendingActivation, hash: "");
        _users.Add(user);

        var result = await _service.UpdateUserStatusAsync(1, 7, true);

        result.Code.Should().Be(SystemMessages.MSG09.Code);
        user.Status.Should().Be(AccountStatus.PendingActivation);
    }

    [Theory]
    [InlineData("hash", AccountStatus.Active)]
    [InlineData("", AccountStatus.PendingActivation)]
    public async Task UTCID08_Reactivate_DeactivatedAccount_ActiveOnlyWithPassword(string hash, AccountStatus expected)
    {
        var user = Account(7, "Teacher", AccountStatus.Deactivated, hash);
        _users.Add(user);

        var result = await _service.UpdateUserStatusAsync(1, 7, true);

        result.Success.Should().BeTrue();
        user.Status.Should().Be(expected);
    }

    [Fact]
    public async Task ATT6_UpsertCalendarDay_DefaultDate_FailsWithMSG01()
    {
        var result = await _service.UpsertCalendarDayAsync(1, new UpdateCalendarDayDto { Date = default, IsSchoolDay = false });
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG01.Code);
    }

    [Fact]
    public async Task ATT6_UpsertCalendarDay_NoteExceeds500_FailsWithMSG01()
    {
        var result = await _service.UpsertCalendarDayAsync(1, new UpdateCalendarDayDto
        {
            Date = new DateTime(2026, 11, 24),
            IsSchoolDay = false,
            Note = new string('x', 501)
        });
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG01.Code);
    }

    [Fact]
    public async Task ATT6_UpsertCalendarDay_NonExistentSchoolYear_FailsWithMSG43()
    {
        SetupRepository(new List<SchoolYear>
        {
            new() { Id = 1, YearName = "2026-2027", IsActive = true, StartDate = new DateTime(2026, 9, 1), EndDate = new DateTime(2027, 5, 31) }
        });

        var result = await _service.UpsertCalendarDayAsync(1, new UpdateCalendarDayDto
        {
            SchoolYearId = 999,
            Date = new DateTime(2026, 11, 24),
            IsSchoolDay = false
        });
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG43.Code);
    }

    [Fact]
    public async Task ATT6_UpsertCalendarDay_NoActiveSchoolYear_FailsWithMSG14()
    {
        SetupRepository(new List<SchoolYear>());

        var result = await _service.UpsertCalendarDayAsync(1, new UpdateCalendarDayDto
        {
            Date = new DateTime(2026, 11, 24),
            IsSchoolDay = false
        });
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG14.Code);
    }

    [Fact]
    public async Task ATT6_UpsertCalendarDay_DateOutsideSchoolYear_FailsWithMSG01()
    {
        SetupRepository(new List<SchoolYear>
        {
            new() { Id = 1, YearName = "2026-2027", IsActive = true, StartDate = new DateTime(2026, 9, 1), EndDate = new DateTime(2027, 5, 31) }
        });

        var result = await _service.UpsertCalendarDayAsync(1, new UpdateCalendarDayDto
        {
            SchoolYearId = 1,
            Date = new DateTime(2090, 1, 3),
            IsSchoolDay = false
        });
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG01.Code);
    }

    [Theory]
    [InlineData("Nguyen Van An", "", "0912345678")] // no email: the email address is the sign-in name (OVR-09)
    [InlineData("Nguyen Van 123", "gv01@school.vn", "0912345678")]
    [InlineData("Nguyen <b>An</b>", "gv01@school.vn", "0912345678")]
    [InlineData("Nguyen Van An", "gv01@school.vn", "123")]
    [InlineData("Nguyen Van An", "invalid-email", "0912345678")]
    public async Task UI04_CreateUser_InvalidFields_RefusedWithMSG01(string fullName, string email, string phone)
    {
        var result = await _service.CreateUserAsync(1, new CreateUserRequestDto
        {
            FullName = fullName,
            Email = email,
            PhoneNumber = phone,
            Roles = new List<string> { "Teacher" }
        });

        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG01.Code);
        _users.Should().BeEmpty();
    }

    [Fact]
    public async Task UI04_DeleteUser_PendingActivation_DeletesAndLogsAudit()
    {
        var user = Account(266, "Teacher", AccountStatus.PendingActivation, hash: "");
        _users.Add(user);

        var result = await _service.DeleteUserAsync(1, 266);

        result.Success.Should().BeTrue();
        _users.Should().BeEmpty();
        AuditServiceMock.Verify(a => a.LogActionAsync(1, AuditActions.UserDelete, nameof(User), "266", It.IsAny<object?>(), null, null, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UI04_DeleteUser_ActiveAccount_RefusedWithMSG09()
    {
        var user = Account(7, "Teacher", AccountStatus.Active, hash: "hash");
        _users.Add(user);

        var result = await _service.DeleteUserAsync(1, 7);

        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG09.Code);
        _users.Should().ContainSingle();
    }

    [Fact]
    public async Task UI04_ResendActivationLink_PendingActivation_SendsLink()
    {
        var user = Account(266, "Teacher", AccountStatus.PendingActivation, hash: "");
        _users.Add(user);

        var result = await _service.ResendActivationLinkAsync(1, 266);

        result.Success.Should().BeTrue();
        _linksMock.Verify(l => l.SendActivationLinkAsync(user, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UI04_ResendActivationLink_ActiveAccount_RefusedWithMSG09()
    {
        var user = Account(7, "Teacher", AccountStatus.Active, hash: "hash");
        _users.Add(user);

        var result = await _service.ResendActivationLinkAsync(1, 7);

        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG09.Code);
        _linksMock.Verify(l => l.SendActivationLinkAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task N08_DeleteUser_PendingActivationAdmin_DeletesDirectlyWithoutDemotingRole()
    {
        var adminDraft = Account(300, "Admin", AccountStatus.PendingActivation, hash: "");
        _users.Add(adminDraft);

        var result = await _service.DeleteUserAsync(1, 300);

        result.Success.Should().BeTrue();
        _users.Should().BeEmpty();
    }

    // BR-64, UC-53 A5: a Disabled account does not reserve its email, so an account disabled for a wrong role can be
    // created again with the same address
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task BR64_01_CreateUser_EmailOfADisabledAccount_IsAccepted(bool enableNow)
    {
        var oldUser = Account(90, "Teacher", AccountStatus.Deactivated, hash: "hash");
        oldUser.Email = "reused@school.vn";
        _users.Add(oldUser);
        var request = NewTeacher(enableNow: enableNow);
        request.Email = "reused@school.vn";

        var result = await _service.CreateUserAsync(1, request);

        result.Success.Should().BeTrue();
        result.Code.Should().Be(SystemMessages.MSG38.Code);
        _users.Should().HaveCount(2);
    }

    // BR-64: an enabled account keeps its email; enabling the new account at once is refused with MSG66 (UC-53 E2)
    [Theory]
    [InlineData(AccountStatus.Active, true)]
    [InlineData(AccountStatus.PendingActivation, true)]
    [InlineData(AccountStatus.Active, false)]
    public async Task BR64_02_CreateUser_EmailOfAnEnabledAccount_IsRefused(AccountStatus oldStatus, bool enableNow)
    {
        var oldUser = Account(90, "Teacher", oldStatus);
        oldUser.Email = "Reused@school.vn";
        _users.Add(oldUser);
        var request = NewTeacher(enableNow: enableNow);
        request.Email = "reused@school.vn";

        var result = await _service.CreateUserAsync(1, request);

        result.Success.Should().BeFalse();
        if (enableNow)
        {
            result.Code.Should().Be(SystemMessages.MSG66.Code);
        }
        else
        {
            result.Code.Should().Be(SystemMessages.MSG01.Code);
            result.Errors.Should().ContainSingle().Which.Should().Be("Email đã được một tài khoản đang hoạt động khác sử dụng.");
        }
        _users.Should().HaveCount(1);
    }

    // OVR-54: the account form keeps the staff code, position and department it is given, invents none, and a new
    // Teacher is not a homeroom Teacher until a class is assigned
    [Fact]
    public async Task OVR54_02_CreateUser_StaffFieldsSavedAsGiven_NotAHomeroomTeacherYet()
    {
        var request = NewTeacher(enableNow: false);
        request.StaffCode = " GV101 ";
        request.Position = "Giáo viên";

        var result = await _service.CreateUserAsync(1, request);

        result.Success.Should().BeTrue();
        var profile = _users.Should().ContainSingle().Subject.StaffProfile!;
        profile.StaffCode.Should().Be("GV101");
        profile.Position.Should().Be("Giáo viên");
        profile.Department.Should().BeNull();
        profile.IsHomeroomTeacher.Should().BeFalse();
    }

    // OVR-54: the staff code is unique (letter case ignored, e.g. against an older code in lower case), as in the import
    [Fact]
    public async Task OVR54_03_CreateUser_StaffCodeOfAnotherStaffMember_IsRefused()
    {
        _staffProfiles.Add(new StaffProfile { Id = 3, UserId = 40, StaffCode = "gv101" });
        var request = NewTeacher(enableNow: false);
        request.StaffCode = "GV101";

        var result = await _service.CreateUserAsync(1, request);

        result.Code.Should().Be(SystemMessages.MSG01.Code);
        result.Errors.Should().ContainSingle().Which.Should().Be("Mã nhân viên 'GV101' đã có trong hệ thống.");
        _users.Should().BeEmpty();
    }

    // OVR-54: a value longer than its column gets a message instead of a database error
    [Theory]
    [InlineData("Position", 101, "Chức vụ không được vượt quá 100 ký tự.")]
    [InlineData("Department", 101, "Tổ / bộ phận không được vượt quá 100 ký tự.")]
    public async Task OVR54_04_CreateUser_StaffFieldTooLong_IsRefused(string field, int length, string expected)
    {
        var request = NewTeacher(enableNow: false);
        var value = new string('A', length);
        if (field == "StaffCode") request.StaffCode = value;
        if (field == "Position") request.Position = value;
        if (field == "Department") request.Department = value;

        var result = await _service.CreateUserAsync(1, request);

        result.Code.Should().Be(SystemMessages.MSG01.Code);
        result.Errors.Should().ContainSingle().Which.Should().Be(expected);
        _users.Should().BeEmpty();
    }

    // ---- OVR-66 (BR-83): a Teacher account has a staff code in a fixed format; the Administrator can correct it ----

    [Fact]
    public async Task OVR66_01_CreateUser_TeacherWithoutStaffCode_RefusedWithMSG343()
    {
        var request = NewTeacher(enableNow: false);
        request.StaffCode = "  ";

        var result = await _service.CreateUserAsync(1, request);

        result.Success.Should().BeFalse();
        result.Errors.Should().ContainSingle().Which.Should().Be(SystemMessages.MSG343.Content);
        _users.Should().BeEmpty();
    }

    [Fact]
    public async Task OVR66_02_CreateUser_OtherRoleWithoutStaffCode_IsAccepted()
    {
        var request = NewTeacher("OfficeStaff", enableNow: false);

        var result = await _service.CreateUserAsync(1, request);

        result.Success.Should().BeTrue();
        _users.Should().ContainSingle().Which.StaffProfile!.StaffCode.Should().BeNull();
    }

    [Theory]
    [InlineData("gv101")]      // lower case
    [InlineData("GV 101")]     // space
    [InlineData("101GV")]      // starts with a digit
    [InlineData("GV")]         // too short
    [InlineData("GVĐ01")]      // accented letter
    [InlineData("GV<b>1")]     // markup
    [InlineData("GV01234567890123456789012345678")] // 31 characters
    public async Task OVR66_03_CreateUser_StaffCodeFormatInvalid_RefusedWithMSG342(string code)
    {
        var request = NewTeacher(enableNow: false);
        request.StaffCode = code;

        var result = await _service.CreateUserAsync(1, request);

        result.Errors.Should().ContainSingle().Which.Should().Be(SystemMessages.MSG342.Content);
        _users.Should().BeEmpty();
    }

    [Theory]
    [InlineData("GV001")]
    [InlineData("NV-12")]
    [InlineData("GV_TOAN_01")]
    [InlineData("GV012345678901234567890123456")] // 29 characters
    public void OVR66_04_StaffCodeFormat_AcceptsTheFixedFormat(string code)
    {
        StaffCodeValidation.HasValidFormat(code).Should().BeTrue();
    }

    [Fact]
    public async Task OVR66_05_ChangeRole_ToTeacherWithoutStaffCode_RefusedWithMSG343()
    {
        var office = Account(78, "OfficeStaff", AccountStatus.PendingActivation, hash: "");
        office.StaffProfile = new StaffProfile { Id = 8, UserId = 78 };
        _users.Add(office);

        var result = await _service.UpdateUserRolesAsync(1, 78, new UpdateUserRolesRequestDto { Roles = new List<string> { "Teacher" } });

        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG343.Code);
    }

    [Fact]
    public async Task OVR66_06_EditStaffProfile_SavesTheFields_AuditsOldAndNewValues_MSG47()
    {
        var teacher = Account(79, "Teacher", AccountStatus.Active);
        teacher.StaffProfile = new StaffProfile { Id = 9, UserId = 79, StaffCode = "GV009", Position = "Giáo viên" };
        _users.Add(teacher);
        _staffProfiles.Add(teacher.StaffProfile);

        var result = await _service.UpdateStaffProfileAsync(1, 79,
            new UpdateStaffProfileRequestDto { StaffCode = " GV009 ", Position = "Tổ trưởng", Department = "" });

        result.Success.Should().BeTrue("the account's own code is not a duplicate");
        result.Code.Should().Be(SystemMessages.MSG47.Code);
        teacher.StaffProfile.StaffCode.Should().Be("GV009");
        teacher.StaffProfile.Position.Should().Be("Tổ trưởng");
        teacher.StaffProfile.Department.Should().BeNull();
        AuditServiceMock.Verify(a => a.LogActionAsync(1, AuditActions.StaffProfileUpdate, nameof(StaffProfile), "79",
            It.IsAny<object>(), It.IsAny<object>(), null, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task OVR66_07_EditStaffProfile_RemovingATeachersCode_RefusedWithMSG343()
    {
        var teacher = Account(79, "Teacher", AccountStatus.Active);
        teacher.StaffProfile = new StaffProfile { Id = 9, UserId = 79, StaffCode = "GV009" };
        _users.Add(teacher);

        var result = await _service.UpdateStaffProfileAsync(1, 79, new UpdateStaffProfileRequestDto { StaffCode = "" });

        result.Errors.Should().ContainSingle().Which.Should().Be(SystemMessages.MSG343.Content);
        teacher.StaffProfile.StaffCode.Should().Be("GV009");
    }

    [Fact]
    public async Task OVR66_08_EditStaffProfile_CodeOfAnotherStaffMember_Refused()
    {
        var teacher = Account(79, "Teacher", AccountStatus.Active);
        teacher.StaffProfile = new StaffProfile { Id = 9, UserId = 79, StaffCode = "GV009" };
        _users.Add(teacher);
        _staffProfiles.Add(teacher.StaffProfile);
        _staffProfiles.Add(new StaffProfile { Id = 10, UserId = 80, StaffCode = "GV010" });

        var result = await _service.UpdateStaffProfileAsync(1, 79, new UpdateStaffProfileRequestDto { StaffCode = "GV010" });

        result.Errors.Should().ContainSingle().Which.Should().Be("Mã nhân viên 'GV010' đã có trong hệ thống.");
        teacher.StaffProfile.StaffCode.Should().Be("GV009");
    }

    [Theory]
    [InlineData("Parent")]
    [InlineData("Admin")]
    public async Task OVR66_09_EditStaffProfile_NotAStaffAccount_Refused(string role)
    {
        _users.Add(Account(81, role, AccountStatus.Active));

        var result = await _service.UpdateStaffProfileAsync(1, 81, new UpdateStaffProfileRequestDto { StaffCode = "GV081" });

        result.Errors.Should().ContainSingle().Which.Should().Be("Chỉ sửa được hồ sơ nhân sự của tài khoản nhân sự.");
    }

    [Fact]
    public async Task BUG_AUTH_04_UpdateUserRoles_ActiveAccountWithData_ReturnsMSG64()
    {
        var user = Account(77, "Teacher", AccountStatus.Active, hash: "hash");
        _users.Add(user);

        var result = await _service.UpdateUserRolesAsync(1, 77, new UpdateUserRolesRequestDto { Roles = new List<string> { "Admin" } });

        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG64.Code);
    }

    [Fact]
    public async Task BUG_AUTH_04_UpdateUserRoles_SelfChange_ReturnsMSG10()
    {
        var admin = Account(1, "Admin", AccountStatus.Active, hash: "hash");
        _users.Add(admin);

        var result = await _service.UpdateUserRolesAsync(1, 1, new UpdateUserRolesRequestDto { Roles = new List<string> { "Teacher" } });

        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG10.Code);
    }

    [Fact]
    public async Task GAP_05_UC54_Permissions_AndProfileLink()
    {
        SetupRepository(new List<Permission> { new() { Id = 1, Code = "STUDENTS_VIEW", Name = "Xem HS", Module = "HS" } });
        var rolePerms = new List<RolePermission>();
        SetupRepository(rolePerms);

        var permRes = await _service.UpdateRolePermissionsAsync(1, 4, new UpdateRolePermissionsDto
        {
            GrantedPermissionCodes = new List<string> { "STUDENTS_VIEW" }
        });
        permRes.Success.Should().BeTrue();
        rolePerms.Should().ContainSingle(rp => rp.RoleId == 4 && rp.PermissionId == 1 && rp.IsGranted);

        var user = Account(88, "Parent", AccountStatus.Active);
        _users.Add(user);
        var guardian = new Guardian { Id = 5, FullName = "PH Test", PhoneNumber = "0909123123" };
        SetupRepository(new List<Guardian> { guardian });
        guardian.UserId = 88; // linked when the account was created (OVR-61)
        var linkRes = await _service.GetUserProfileLinksAsync(88);
        linkRes.Success.Should().BeTrue();
        linkRes.Data!.LinkedGuardianId.Should().Be(5);
    }

    [Fact]
    public async Task GAP_03_BroadcastNotification_SendsToTargetRoleUsers()
    {
        var users = new List<User>
        {
            new() { Id = 20, Status = AccountStatus.Active, UserRoles = new List<UserRole> { new() { Role = new Role { Name = "Parent" } } } },
            new() { Id = 21, Status = AccountStatus.Active, UserRoles = new List<UserRole> { new() { Role = new Role { Name = "Teacher" } } } },
        };
        SetupRepository(users);
        var notifs = new List<Notification>();
        SetupRepository(notifs);

        var notifService = new NotificationService(UnitOfWorkMock.Object, AuditServiceMock.Object);
        var res = await notifService.BroadcastAsync(10, new BroadcastNotificationRequestDto
        {
            TargetScope = "Role",
            TargetRole = "Parent",
            Title = "Thông báo họp phụ huynh",
            Content = "Kính mời quý phụ huynh tham dự họp đầu năm học."
        });

        res.Success.Should().BeTrue();
        res.Data!.RecipientCount.Should().Be(1);
        notifs.Should().ContainSingle(n => n.UserId == 20 && n.Type == "SchoolBroadcast");
    }

    [Fact]
    public async Task BUG28_GetUsersPaged_FiltersStatusSeparately_AndExcludesAdminFromCanDelete()
    {
        _users.Add(Account(10, "Admin", AccountStatus.PendingActivation, hash: ""));
        _users.Add(Account(11, "Teacher", AccountStatus.PendingActivation, hash: ""));
        _users.Add(Account(12, "Teacher", AccountStatus.Deactivated, hash: "hash"));
        _users.Add(Account(13, "Teacher", AccountStatus.Active, hash: "hash"));

        var pendingRes = await _service.GetUsersPagedAsync(1, 20, null, null, null, default, "PendingActivation");
        pendingRes.Success.Should().BeTrue();
        pendingRes.Data!.Items.Should().HaveCount(2);
        pendingRes.Data.Items.Single(u => u.Id == 10).CanDelete.Should().BeFalse("Admin không bao giờ được phép xóa");
        pendingRes.Data.Items.Single(u => u.Id == 11).CanDelete.Should().BeTrue();

        var deactivatedRes = await _service.GetUsersPagedAsync(1, 20, null, null, null, default, "Deactivated");
        deactivatedRes.Success.Should().BeTrue();
        deactivatedRes.Data!.Items.Should().ContainSingle(u => u.Id == 12);
    }

    [Fact]
    public async Task BUG26_UpsertCalendarRange_Exceeds90Days_FailsWithMSG01()
    {
        var res = await _service.UpsertCalendarRangeAsync(1, new UpdateCalendarRangeDto
        {
            StartDate = new DateTime(2026, 9, 1),
            EndDate = new DateTime(2026, 9, 1).AddDays(90), // 91 ngày inclusive
            IsSchoolDay = false
        });

        res.Success.Should().BeFalse();
        res.Code.Should().Be(SystemMessages.MSG01.Code);
    }

    [Fact]
    public async Task BUG26_UpsertCalendarRange_ValidRangeWithSchoolYearId_SavesAtomically()
    {
        var year = new SchoolYear
        {
            Id = 5,
            YearName = "2026-2027",
            StartDate = new DateTime(2026, 9, 1),
            EndDate = new DateTime(2027, 5, 31),
            IsActive = true
        };
        var calendarDays = new List<SchoolCalendarDay>();
        var lunchDays = new List<LunchServiceDay>();
        SetupRepository(new List<SchoolYear> { year });
        SetupRepository(calendarDays);
        SetupRepository(lunchDays);

        var res = await _service.UpsertCalendarRangeAsync(1, new UpdateCalendarRangeDto
        {
            SchoolYearId = 5,
            StartDate = new DateTime(2026, 9, 2),
            EndDate = new DateTime(2026, 9, 4),
            IsSchoolDay = false,
            Note = "Nghỉ lễ Quốc khánh"
        });

        res.Success.Should().BeTrue();
        res.Code.Should().Be(SystemMessages.MSG44.Code);
        res.Data.Should().HaveCount(3);
        calendarDays.Should().HaveCount(3);
        calendarDays.Should().OnlyContain(d => d.SchoolYearId == 5 && !d.IsSchoolDay);
        lunchDays.Should().HaveCount(3);
        lunchDays.Should().OnlyContain(d => !d.IsServing);
        UnitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task CheckBug2nd_02_03_ProfileLinkRoleSeparation_AndNoManualParentRole()
    {
        var teacherUser = Account(50, "Teacher", AccountStatus.Active);
        var parentUser = Account(51, "Parent", AccountStatus.Active);
        _users.AddRange(new[] { teacherUser, parentUser });
        SetupRepository(new List<Guardian> { new() { Id = 10, FullName = "PH Test", PhoneNumber = "0909000111" } });
        SetupRepository(new List<StaffProfile> { new() { Id = 12, UserId = 50, StaffCode = "STF050", Position = "Teacher", Department = "TH" } });

        // #2 (linking a profile by hand) is gone: accounts are linked at creation and the link never changes (OVR-61)

        // #3: Cannot assign Parent role manually via UpdateUserRolesAsync or convert Parent to Teacher
        var cleanTeacher = Account(52, "Teacher", AccountStatus.PendingActivation, hash: "");
        var cleanParent = Account(53, "Parent", AccountStatus.PendingActivation, hash: "");
        _users.AddRange(new[] { cleanTeacher, cleanParent });

        var assignParent = await _service.UpdateUserRolesAsync(1, 52, new UpdateUserRolesRequestDto { Roles = new List<string> { "Parent" } });
        assignParent.Success.Should().BeFalse();
        assignParent.Code.Should().Be(SystemMessages.MSG01.Code);

        var convertParent = await _service.UpdateUserRolesAsync(1, 53, new UpdateUserRolesRequestDto { Roles = new List<string> { "Teacher" } });
        convertParent.Success.Should().BeFalse();
        convertParent.Code.Should().Be(SystemMessages.MSG01.Code);
    }

    // OVR-16: a staff account's name follows the same person-name rule as every other name in SAWP
    [Theory]
    [InlineData("An")]                       // one word
    [InlineData("Cô Phạm Thu Hà (Giáo vụ)")] // a role in brackets is not part of a name
    [InlineData("Phạm  Thu Hà")]             // two spaces in a row
    public async Task OVR16_CreateUser_NameBreaksTheRule_IsRefused_NothingSaved(string name)
    {
        var request = NewTeacher();
        request.FullName = name;

        var result = await _service.CreateUserAsync(1, request);

        result.Success.Should().BeFalse();
        result.Errors.Should().ContainSingle().Which.Should().StartWith("Trường họ và tên");
        _users.Should().BeEmpty();
    }

    [Fact]
    public async Task OVR16_CreateUser_NameIsStoredTrimmedOnly()
    {
        var request = NewTeacher();
        request.FullName = "  Phạm Thu Hà  ";

        await _service.CreateUserAsync(1, request);

        _users.Should().ContainSingle().Which.FullName.Should().Be("Phạm Thu Hà");
    }

    // ---- OVR-24 (BR-80): within SAWP no one creates a System Administrator account or grants the role ----

    [Fact]
    public async Task OVR24_CreateUser_SystemAdministratorRole_Refused()
    {
        var result = await _service.CreateUserAsync(1, NewTeacher(role: "Admin"));

        result.Code.Should().Be(SystemMessages.MSG01.Code);
        result.Errors.Should().ContainSingle().Which.Should().Be("Vai trò Quản trị hệ thống chỉ do đơn vị vận hành SAWP cấp hoặc thu hồi, ngoài giao diện SAWP.");
        _users.Should().BeEmpty();
    }

    [Fact]
    public async Task OVR24_ChangeRole_ToSystemAdministrator_Refused()
    {
        var teacher = Account(60, "Teacher", AccountStatus.PendingActivation, hash: "");
        _users.Add(teacher);

        var result = await _service.UpdateUserRolesAsync(1, 60, new UpdateUserRolesRequestDto { Roles = new List<string> { "Admin" } });

        result.Code.Should().Be(SystemMessages.MSG01.Code);
        result.Errors.Should().ContainSingle().Which.Should().Be("Vai trò Quản trị hệ thống chỉ do đơn vị vận hành SAWP cấp hoặc thu hồi, ngoài giao diện SAWP.");
        teacher.UserRoles.Should().ContainSingle(ur => ur.Role.Name == "Teacher");
    }

    [Fact]
    public async Task OVR24_ChangeRole_OfASystemAdministratorAccount_Refused()
    {
        var otherAdministrator = Account(61, "Admin", AccountStatus.PendingActivation, hash: "");
        _users.Add(otherAdministrator);

        var result = await _service.UpdateUserRolesAsync(1, 61, new UpdateUserRolesRequestDto { Roles = new List<string> { "Teacher" } });

        result.Code.Should().Be(SystemMessages.MSG01.Code);
        otherAdministrator.UserRoles.Should().ContainSingle(ur => ur.Role.Name == "Admin");
    }

    // ---- OVR-50 (BR-73): an account has exactly one role ----

    [Fact]
    public async Task OVR50_CreateUser_WithTwoRoles_RefusedWithoutAnAccount()
    {
        var request = NewTeacher();
        request.Roles = new List<string> { "Teacher", "OfficeStaff" };

        var result = await _service.CreateUserAsync(1, request);

        result.Code.Should().Be(SystemMessages.MSG01.Code);
        result.Errors.Should().Contain("Vui lòng chọn đúng một vai trò.");
        _users.Should().BeEmpty();
    }

    [Fact]
    public async Task OVR50_ChangeRole_WithTwoRoles_RefusedAndTheRoleStays()
    {
        var account = Account(70, "Teacher", AccountStatus.PendingActivation, hash: "");
        _users.Add(account);

        var result = await _service.UpdateUserRolesAsync(1, 70, new UpdateUserRolesRequestDto { Roles = new List<string> { "Teacher", "OfficeStaff" } });

        result.Code.Should().Be(SystemMessages.MSG01.Code);
        result.Errors.Should().Contain("Vui lòng chọn đúng một vai trò.");
        account.UserRoles.Should().ContainSingle(ur => ur.Role.Name == "Teacher");
    }

    [Fact]
    public async Task OVR50_ChangeRole_WithOneRole_ReplacesTheRole()
    {
        var account = Account(71, "Teacher", AccountStatus.PendingActivation, hash: "");
        _users.Add(account);
        SetupRepository(new List<UserRole>(account.UserRoles));

        var result = await _service.UpdateUserRolesAsync(1, 71, new UpdateUserRolesRequestDto { Roles = new List<string> { "OfficeStaff" } });

        result.Success.Should().BeTrue();
        account.UserRoles.Should().ContainSingle(ur => ur.Role.Name == "OfficeStaff");
    }

    // ---- OVR-51: a school notice reaches the five school roles, never the System Administrator or the sender ----

    private static User ActiveWithRole(int id, string role) => new()
    {
        Id = id, Status = AccountStatus.Active, UserRoles = new List<UserRole> { new() { Role = new Role { Name = role } } }
    };

    [Fact]
    public async Task OVR51_WholeSchoolNotice_LeavesOutTheSystemAdministratorAndTheSender()
    {
        const int senderId = 30;
        SetupRepository(new List<User>
        {
            ActiveWithRole(20, "Parent"), ActiveWithRole(21, "Teacher"), ActiveWithRole(22, "Admin"), ActiveWithRole(senderId, "OfficeStaff")
        });
        var notifications = new List<Notification>();
        SetupRepository(notifications);
        var notificationService = new NotificationService(UnitOfWorkMock.Object, AuditServiceMock.Object);

        var result = await notificationService.BroadcastAsync(senderId, new BroadcastNotificationRequestDto
        {
            TargetScope = "All", Title = "Thông báo nghỉ lễ", Content = "Nhà trường thông báo lịch nghỉ lễ."
        });

        result.Success.Should().BeTrue();
        result.Data!.RecipientCount.Should().Be(2);
        notifications.Select(n => n.UserId).Should().BeEquivalentTo(new[] { 20, 21 });
    }

    [Fact]
    public async Task OVR51_RoleNotice_ToTheSystemAdministrator_Refused()
    {
        SetupRepository(new List<User> { ActiveWithRole(22, "Admin") });
        SetupRepository(new List<Notification>());
        var notificationService = new NotificationService(UnitOfWorkMock.Object, AuditServiceMock.Object);

        var result = await notificationService.BroadcastAsync(30, new BroadcastNotificationRequestDto
        {
            TargetScope = "Role", TargetRole = "Admin", Title = "Thông báo", Content = "Nội dung thông báo."
        });

        result.Code.Should().Be(SystemMessages.MSG01.Code);
    }
}
