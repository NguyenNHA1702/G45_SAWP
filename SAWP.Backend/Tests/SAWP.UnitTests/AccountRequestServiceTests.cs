using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Core.Constants;
using Core.DTOs;
using Core.Entities;
using Core.Enums;
using FluentAssertions;
using Infrastructure.ExternalServices;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging.Abstractions;
using MockQueryable;
using MockQueryable.Moq;
using Moq;
using Services.Implementations;
using Services.Interfaces;
using Xunit;

namespace SAWP.UnitTests;

/// <summary>
/// UC-67 Create Parent Accounts (OVR-25): Office Staff create the accounts directly, with no request and no approval
/// (BR-63, BR-64, BR-66, BR-67, BR-68, BR-76); the System Administrator reads the list of created accounts.
/// </summary>
public class AccountRequestServiceTests : TestBase
{
    private const int OfficeId = 3;
    private const int OtherOfficeId = 7;

    private readonly Mock<IAccountLinkService> _links = new();
    private readonly Mock<IEmailService> _email = new();
    private readonly List<User> _users = new();
    private readonly List<Guardian> _guardians = new();
    private readonly List<AccountRequest> _creations = new();
    private readonly AccountRequestService _service;

    private static readonly Role AdminRole = new() { Id = 1, Name = "Admin" };
    private static readonly Role TeacherRole = new() { Id = 4, Name = "Teacher" };
    private static readonly Role ParentRole = new() { Id = 6, Name = "Parent" };

    public AccountRequestServiceTests()
    {
        _users.Add(new User { Id = 1, Email = "admin@school.vn", FullName = "Quản Trị", Status = AccountStatus.Active, UserRoles = { new() { Role = AdminRole } } });
        _users.Add(new User { Id = OfficeId, Email = "office@school.vn", FullName = "Giáo Vụ", Status = AccountStatus.Active, UserRoles = { new() { Role = new Role { Name = "OfficeStaff" } } } });
        _users.Add(new User { Id = 4, Email = "teacher@school.vn", FullName = "Giáo Viên", Status = AccountStatus.Active, UserRoles = { new() { Role = TeacherRole } } });
        _users.Add(new User { Id = 5, Email = "used@example.com", FullName = "Phụ Huynh Cũ", Status = AccountStatus.Active, UserRoles = { new() { Role = ParentRole } } });
        _users.Add(new User { Id = OtherOfficeId, Email = "office2@school.vn", FullName = "Giáo Vụ Hai", Status = AccountStatus.Active, UserRoles = { new() { Role = new Role { Name = "OfficeStaff" } } } });

        SetupRepository(_users);
        UserRepoMock.Setup(r => r.Query()).Returns(() => _users.BuildMock());
        UserRepoMock.Setup(r => r.GetByIdAsync(It.IsAny<int>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((int id, CancellationToken _) => _users.FirstOrDefault(u => u.Id == id));
        SetupRepository(_guardians);
        SetupRepository(_creations);
        // Rows live in their creation's collection, as EF loads them
        var rows = SetupRepository(new List<AccountRequestItem>());
        rows.Setup(r => r.Query()).Returns(() => _creations.SelectMany(c => c.Items).ToList().BuildMock());
        SetupRepository(new List<Role> { AdminRole, TeacherRole, ParentRole });
        SetupRepository(new List<UserRole>());

        _email.Setup(e => e.IsAvailableAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _links.Setup(l => l.SendActivationLinkAsync(It.IsAny<User>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _service = new AccountRequestService(UnitOfWorkMock.Object, AuditServiceMock.Object, _links.Object, _email.Object,
            NullLogger<AccountRequestService>.Instance);
    }

    /// <summary>A guardian record; by default it manages one student in the app (BR-76).</summary>
    private Guardian AddGuardian(int id, string? email, int? userId = null, bool managesAStudent = true)
    {
        var guardian = new Guardian { Id = id, FullName = $"Phụ Huynh {id}", Email = email, UserId = userId, PhoneNumber = "09000000" + id };
        var student = new Student { Id = 1000 + id, StudentCode = "HS" + id, FullName = $"Học Sinh {id}" };
        guardian.StudentGuardians.Add(new StudentGuardian
        {
            Guardian = guardian, GuardianId = id, Student = student, StudentId = student.Id, ManagesInApp = managesAStudent
        });
        _guardians.Add(guardian);
        return guardian;
    }

    private static CreateParentAccountsDto Create(params int[] guardianIds) => new() { GuardianIds = guardianIds.ToList() };

    /// <summary>The rows of the saved creations get ids, as the database would give them.</summary>
    private void NumberTheRows()
    {
        var nextId = 1;
        foreach (var row in _creations.SelectMany(c => c.Items))
        {
            row.Id = nextId;
            row.AccountRequestId = row.AccountRequest.Id;
            nextId++;
        }
    }

    [Fact]
    public async Task UC67_Check_ReportsEveryRule()
    {
        AddGuardian(10, "ok@example.com");
        AddGuardian(11, "x@example.com", userId: 5);
        AddGuardian(12, null);
        AddGuardian(13, "khong-hop-le");
        AddGuardian(14, "TEACHER@school.vn");
        AddGuardian(15, "used@example.com");
        AddGuardian(16, "OK@example.com");
        AddGuardian(17, "nostudent@example.com", managesAStudent: false);

        var rows = (await _service.CheckRowsAsync(new List<int> { 10, 11, 12, 13, 14, 15, 16, 17 })).Data!;

        rows.Select(r => r.CheckResult).Should().Equal(
            "Passed", "AlreadyHasAccount", "MissingEmail", "InvalidEmail", "EmailOfStaffAccount", "EmailInUse",
            "DuplicateInRequest", "NoManagedStudent");
        rows.Single(r => r.GuardianId == 14).Message.Should().Be(SystemMessages.MSG135.Content);
        rows.Single(r => r.GuardianId == 16).Message.Should().Be(SystemMessages.MSG138.Content);
    }

    [Fact]
    public async Task UC67_Create_EnabledPendingAccountsLinkedToTheirRecords_NoApproval_MSG60()
    {
        var first = AddGuardian(10, "a@example.com");
        AddGuardian(11, "b@example.com");

        var result = await _service.CreateParentAccountsAsync(OfficeId, Create(10, 11));

        result.Success.Should().BeTrue();
        result.Code.Should().Be(SystemMessages.MSG60.Code);
        result.Message.Should().Be("Đã tạo 2 tài khoản phụ huynh; liên kết kích hoạt đã được gửi qua email.");
        result.Data!.Created.Should().Be(2);

        var created = _users.Single(u => u.Email == "a@example.com");
        created.Status.Should().Be(AccountStatus.PendingActivation, "BR-63: enabled at creation, active after the password is set");
        created.PasswordHash.Should().BeEmpty("BR-63: no password until activation");
        created.UserRoles.Should().ContainSingle(r => r.RoleId == ParentRole.Id);
        first.User.Should().BeSameAs(created, "BR-66: linked to its guardian record at creation");
        _links.Verify(l => l.SendActivationLinkAsync(created, It.IsAny<CancellationToken>()), Times.Once);

        var creation = _creations.Single();
        creation.CreatedByUserId.Should().Be(OfficeId);
        creation.Source.Should().Be(AccountRequestSource.Manual);
        creation.Items.Should().HaveCount(2);
        creation.Items.Should().OnlyContain(i => i.Status == AccountRequestItemStatus.AccountCreated
                                                 && i.CheckResult == AccountRequestCheckResult.Passed);
        AuditServiceMock.Verify(a => a.LogActionAsync(OfficeId, AuditActions.ParentAccountCreate, nameof(User), It.IsAny<string>(),
            It.IsAny<object?>(), It.IsAny<object?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task UC67_E1_RowThatFailsACheck_RecordedNotCreated_OtherRowsCreated()
    {
        AddGuardian(10, "a@example.com");
        AddGuardian(12, null);

        var result = await _service.CreateParentAccountsAsync(OfficeId, Create(10, 12));

        result.Data!.Created.Should().Be(1);
        result.Data.NotCreated.Should().Be(1);
        var failed = _creations.Single().Items.Single(i => i.GuardianId == 12);
        failed.Status.Should().Be(AccountRequestItemStatus.NotCreated);
        failed.CheckResult.Should().Be(AccountRequestCheckResult.MissingEmail);
        failed.Reason.Should().Be(SystemMessages.MSG133.Content);
        _users.Should().NotContain(u => u.FullName == "Phụ Huynh 12");
    }

    [Fact]
    public async Task UC67_E1_NoRowPasses_NothingSaved_MSG139PerRow()
    {
        AddGuardian(12, null);
        AddGuardian(17, "nostudent@example.com", managesAStudent: false);

        var result = await _service.CreateParentAccountsAsync(OfficeId, Create(12, 17));

        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG139.Code);
        result.Errors.Should().HaveCount(2);
        result.Errors![0].Should().Be("Phụ Huynh 12: Hồ sơ người giám hộ chưa có email (BR-64) – không tạo tài khoản.");
        _creations.Should().BeEmpty();
    }

    [Fact]
    public async Task UC67_E1_NoGuardianSelected_MSG131()
    {
        var result = await _service.CreateParentAccountsAsync(OfficeId, Create());

        result.Code.Should().Be(SystemMessages.MSG131.Code);
        _creations.Should().BeEmpty();
    }

    [Fact]
    public async Task UC67_E2_EmailTakenMeanwhile_RowNotCreated_NextRowStillCreated_BR67()
    {
        AddGuardian(10, "late@example.com");
        AddGuardian(11, "b@example.com");
        // Saves: the creation, row 10 (refused by the database), row 10's failure, row 11, row 11's email result
        UnitOfWorkMock.SetupSequence(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(1)
            .ThrowsAsync(new DbUpdateException("duplicate email"))
            .ReturnsAsync(1)
            .ReturnsAsync(1)
            .ReturnsAsync(1);

        var result = await _service.CreateParentAccountsAsync(OfficeId, Create(10, 11));

        result.Data!.Created.Should().Be(1);
        var rows = _creations.Single().Items;
        rows.Single(i => i.GuardianId == 10).Status.Should().Be(AccountRequestItemStatus.NotCreated);
        rows.Single(i => i.GuardianId == 10).Reason.Should().Be(SystemMessages.MSG291.Content);
        rows.Single(i => i.GuardianId == 11).Status.Should().Be(AccountRequestItemStatus.AccountCreated);
    }

    [Fact]
    public async Task UC67_E3_EmailServiceDown_AccountsStillCreated_RowsEmailFailed_MSG292()
    {
        _email.Setup(e => e.IsAvailableAsync(It.IsAny<CancellationToken>())).ReturnsAsync(false);
        AddGuardian(10, "a@example.com");

        var result = await _service.CreateParentAccountsAsync(OfficeId, Create(10));

        result.Success.Should().BeTrue();
        result.Data!.EmailFailed.Should().Be(1);
        _users.Should().Contain(u => u.Email == "a@example.com");
        var row = _creations.Single().Items.Single();
        row.Status.Should().Be(AccountRequestItemStatus.EmailFailed);
        row.Reason.Should().Be(SystemMessages.MSG292.Content);
        _links.Verify(l => l.SendActivationLinkAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UC67_Create_FromImport_RecordsTheSource()
    {
        AddGuardian(10, "a@example.com");

        await _service.CreateParentAccountsAsync(OfficeId,
            new CreateParentAccountsDto { GuardianIds = { 10 }, Source = "Import", SourceReference = "hoc_sinh.xlsx" });

        _creations.Single().Source.Should().Be(AccountRequestSource.Import);
        _creations.Single().SourceReference.Should().Be("hoc_sinh.xlsx");
    }

    [Fact]
    public async Task UC67_A1_OfficeStaffSeeTheirOwnRows_AdministratorSeesAll_ActiveShownFromTheAccount()
    {
        AddGuardian(10, "a@example.com");
        AddGuardian(11, "b@example.com");
        await _service.CreateParentAccountsAsync(OfficeId, Create(10));
        await _service.CreateParentAccountsAsync(OtherOfficeId, Create(11));
        foreach (var creation in _creations)
        {
            creation.CreatedByUser = _users.Single(u => u.Id == creation.CreatedByUserId);
        }
        // The holder of the first account has set the password
        _users.Single(u => u.Email == "a@example.com").Status = AccountStatus.Active;

        var mine = (await _service.GetCreatedAccountsPagedAsync(OfficeId, null)).Data!;
        var all = (await _service.GetCreatedAccountsPagedAsync(null, null)).Data!;

        mine.Items.Should().ContainSingle(r => r.GuardianId == 10 && r.Status == "Active" && r.CreatedByName == "Giáo Vụ");
        all.Items.Select(r => r.GuardianId).Should().BeEquivalentTo(new[] { 10, 11 });
    }

    [Fact]
    public async Task UC67_A2_ResendActivation_CorrectedEmail_UpdatesAccountAndRecord_StaffEmailRefused()
    {
        var guardian = AddGuardian(10, "sai@example.com");
        await _service.CreateParentAccountsAsync(OfficeId, Create(10));
        NumberTheRows();
        var row = _creations.Single().Items.Single();
        var user = _users.Single(u => u.Email == "sai@example.com");

        var refused = await _service.ResendActivationAsync(OfficeId, row.Id, new ResendActivationDto { Email = "teacher@school.vn" });
        refused.Errors.Should().ContainSingle().Which.Should().Be(SystemMessages.MSG135.Content);

        var ok = await _service.ResendActivationAsync(OfficeId, row.Id, new ResendActivationDto { Email = "dung@example.com" });

        ok.Success.Should().BeTrue();
        user.Email.Should().Be("dung@example.com");
        guardian.Email.Should().Be("dung@example.com");
        _links.Verify(l => l.SendActivationLinkAsync(user, It.IsAny<CancellationToken>()), Times.Exactly(2));
    }

    [Fact]
    public async Task UC67_A2_ResendActivation_ActiveAccount_MSG127()
    {
        AddGuardian(10, "a@example.com");
        await _service.CreateParentAccountsAsync(OfficeId, Create(10));
        NumberTheRows();
        _users.Single(u => u.Email == "a@example.com").Status = AccountStatus.Active;

        var result = await _service.ResendActivationAsync(OfficeId, 1, new ResendActivationDto());

        result.Code.Should().Be(SystemMessages.MSG127.Code);
    }

    [Fact]
    public async Task UC67_A2_ResendActivation_ByAnotherOfficeStaffMember_Succeeds()
    {
        AddGuardian(10, "ph@example.com");
        await _service.CreateParentAccountsAsync(OfficeId, Create(10));
        NumberTheRows();

        var result = await _service.ResendActivationAsync(OtherOfficeId, 1, new ResendActivationDto());

        result.Success.Should().BeTrue();
    }

    [Fact]
    public async Task UC67_A2_ResendActivation_AllowsEmailOfADeactivatedAccount_BR64()
    {
        var guardian = AddGuardian(10, "sai@example.com");
        await _service.CreateParentAccountsAsync(OfficeId, Create(10));
        NumberTheRows();
        _users.Add(new User
        {
            Id = 999, Email = "old_ph@example.com", FullName = "Đã Khóa", Status = AccountStatus.Deactivated,
            UserRoles = { new UserRole { Role = ParentRole } }
        });

        var result = await _service.ResendActivationAsync(OfficeId, 1, new ResendActivationDto { Email = "old_ph@example.com" });

        result.Success.Should().BeTrue();
        guardian.Email.Should().Be("old_ph@example.com");
    }

    // ---- UC-11 A2, OVR-21: Office Staff change a Parent account's email, with no review ----

    /// <summary>A guardian record with an active Parent account.</summary>
    private (Guardian Guardian, User Account) AddGuardianWithAccount(int id, string email)
    {
        var account = new User { Id = 100 + id, Email = email, FullName = $"Phụ Huynh {id}", Status = AccountStatus.Active, UserRoles = { new() { Role = ParentRole } } };
        _users.Add(account);
        var guardian = AddGuardian(id, email, userId: account.Id);
        guardian.User = account;
        return (guardian, account);
    }

    [Fact]
    public async Task OVR21_ChangeParentEmail_SendsTheLinkToTheNewAddress_NoReview_Audited()
    {
        var (guardian, account) = AddGuardianWithAccount(20, "cu@example.com");
        _links.Setup(l => l.SendEmailChangeLinkAsync(account, "moi@example.com", It.IsAny<CancellationToken>())).ReturnsAsync(true);

        var result = await _service.ChangeParentEmailAsync(OfficeId, new ChangeParentEmailDto { GuardianId = guardian.Id, NewEmail = " moi@example.com " });

        result.Success.Should().BeTrue();
        result.Message.Should().Be("Đã gửi liên kết xác nhận đổi email tới moi@example.com.");
        account.Email.Should().Be("cu@example.com", "BR-69: the new address replaces the old one only when the link is opened");
        _links.Verify(l => l.SendEmailChangeLinkAsync(account, "moi@example.com", It.IsAny<CancellationToken>()), Times.Once);
        AuditServiceMock.Verify(a => a.LogActionAsync(OfficeId, AuditActions.UserChangeEmail, nameof(User), account.Id.ToString(),
            It.IsAny<object?>(), It.IsAny<object?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("khong-hop-le", "MSG134")]
    [InlineData("teacher@school.vn", "MSG135")]
    [InlineData("used@example.com", "MSG136")]
    public async Task OVR21_ChangeParentEmail_RefusesAnInvalidOrTakenAddress_BR64_BR68(string newEmail, string message)
    {
        var (guardian, _) = AddGuardianWithAccount(20, "cu@example.com");

        var result = await _service.ChangeParentEmailAsync(OfficeId, new ChangeParentEmailDto { GuardianId = guardian.Id, NewEmail = newEmail });

        result.Success.Should().BeFalse();
        result.Errors.Should().ContainSingle().Which.Should().Be(SystemMessages.All[message].Content);
        _links.Verify(l => l.SendEmailChangeLinkAsync(It.IsAny<User>(), It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task OVR21_ChangeParentEmail_SameAddressOrNoAccount_Refused()
    {
        var (guardian, _) = AddGuardianWithAccount(20, "cu@example.com");
        AddGuardian(21, "khong-tk@example.com");

        (await _service.ChangeParentEmailAsync(OfficeId, new ChangeParentEmailDto { GuardianId = guardian.Id, NewEmail = "CU@example.com" }))
            .Success.Should().BeFalse();
        (await _service.ChangeParentEmailAsync(OfficeId, new ChangeParentEmailDto { GuardianId = 21, NewEmail = "moi@example.com" }))
            .Code.Should().Be(SystemMessages.MSG11.Code);
    }

    [Fact]
    public async Task OVR21_ChangeParentEmail_LinkCannotBeSent_MSG59()
    {
        var (guardian, account) = AddGuardianWithAccount(20, "cu@example.com");
        _links.Setup(l => l.SendEmailChangeLinkAsync(account, "moi@example.com", It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var result = await _service.ChangeParentEmailAsync(OfficeId, new ChangeParentEmailDto { GuardianId = guardian.Id, NewEmail = "moi@example.com" });

        result.Code.Should().Be(SystemMessages.MSG59.Code);
    }

    [Fact]
    public async Task OVR21_GuardiansWithAccount_ShowThePendingNewEmailFromTheOpenLink()
    {
        var (_, account) = AddGuardianWithAccount(20, "cu@example.com");
        AddGuardianWithAccount(21, "khac@example.com");
        SetupRepository(new List<VerificationToken>
        {
            new() { Id = 1, UserId = account.Id, Purpose = VerificationTokenPurpose.EmailChange, NewEmail = "moi@example.com", ExpiresAt = DateTime.UtcNow.AddHours(1) },
            // An expired link of the other account is not a pending change
            new() { Id = 2, UserId = 121, Purpose = VerificationTokenPurpose.EmailChange, NewEmail = "het-han@example.com", ExpiresAt = DateTime.UtcNow.AddHours(-1) },
        });

        var page = (await _service.GetGuardiansWithAccountPagedAsync(null)).Data!;

        page.Items.Single(g => g.GuardianId == 20).PendingNewEmail.Should().Be("moi@example.com");
        page.Items.Single(g => g.GuardianId == 21).PendingNewEmail.Should().BeNull();
    }
}
