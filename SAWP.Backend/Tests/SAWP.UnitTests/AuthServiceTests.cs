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
using Core.Configuration;
using Infrastructure.ExternalServices;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Services.Interfaces;
using MockQueryable;
using MockQueryable.Moq;
using Moq;
using Services.Implementations;
using Xunit;

namespace SAWP.UnitTests;

public class AuthServiceTests : TestBase
{
    private readonly Mock<IConfiguration> _configurationMock;
    private readonly Mock<IAccountLinkService> _linksMock = new();
    private readonly Mock<IEmailService> _emailMock = new();
    private readonly RecordingWorkQueue _queue = new();
    private readonly FixedClientIpSource _clientIp = new();
    private readonly AuthService _authService;

    /// <summary>The client address of the request under test; null means "no request" (no per-client limit).</summary>
    private sealed class FixedClientIpSource : Core.Interfaces.IClientIpSource
    {
        public string? Address;

        public string? GetClientIp()
        {
            return Address;
        }
    }

    /// <summary>Keeps queued work so a test can check that the response did not wait for it, then run it.</summary>
    private sealed class RecordingWorkQueue : IBackgroundWorkQueue
    {
        public readonly List<(string Description, Func<IServiceProvider, CancellationToken, Task> Work)> Items = new();
        public void Enqueue(string description, Func<IServiceProvider, CancellationToken, Task> work) => Items.Add((description, work));
        public ValueTask<(string Description, Func<IServiceProvider, CancellationToken, Task> Work)> DequeueAsync(CancellationToken ct) =>
            throw new NotSupportedException();
    }

    /// <summary>Runs the queued work as the API's background worker would, with the test's mocks.</summary>
    private async Task RunQueuedWorkAsync()
    {
        var services = new ServiceCollection()
            .AddSingleton(UnitOfWorkMock.Object)
            .AddSingleton(_linksMock.Object)
            .BuildServiceProvider();
        foreach (var item in _queue.Items)
        {
            await item.Work(services, CancellationToken.None);
        }
        _queue.Items.Clear();
    }

    public AuthServiceTests()
    {
        _configurationMock = new Mock<IConfiguration>();
        _configurationMock.Setup(c => c["Jwt:Key"]).Returns("SAWP_SUPER_SECRET_SECURITY_KEY_2026_PRIMARY_SCHOOL_PLATFORM!");
        _configurationMock.Setup(c => c["Jwt:Issuer"]).Returns("SAWP.Backend");
        _configurationMock.Setup(c => c["Jwt:Audience"]).Returns("SAWP.Client");

        _emailMock.Setup(e => e.IsAvailableAsync(It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _linksMock.Setup(l => l.SendActivationLinkAsync(It.IsAny<User>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);
        _linksMock.Setup(l => l.SendRecoveryLinkAsync(It.IsAny<User>(), It.IsAny<CancellationToken>())).ReturnsAsync(true);

        _authService = new AuthService(UnitOfWorkMock.Object, _configurationMock.Object, NullLogger<AuthService>.Instance,
            _linksMock.Object, _queue, _emailMock.Object, AuditServiceMock.Object,
            new MemoryCache(new MemoryCacheOptions()), Options.Create(new AccountLinkOptions()),
            new MemorySignInAttemptStore(Options.Create(new SignInLimitOptions())), _clientIp);
    }

    [Fact]
    public async Task GetProfileAsync_WhenUserNotFound_ReturnsMSG07()
    {
        // Arrange
        var emptyUsers = new List<User>();
        UserRepoMock.Setup(r => r.Query()).Returns(() => emptyUsers.BuildMock());

        // Act
        var result = await _authService.GetProfileAsync(999);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG07.Code);
        result.Message.Should().Be(SystemMessages.MSG07.Content);
    }

    [Fact]
    public async Task GetProfileAsync_WhenUserExistsWithStaffAndGuardian_ReturnsPopulatedDto()
    {
        // Arrange
        var schoolClass = new Class
        {
            Id = 1,
            ClassName = "1A1",
            Grade = 1,
            Status = "Active"
        };

        var student = new Student
        {
            Id = 10,
            StudentCode = "HS001",
            FullName = "Nguyen Con",
            Gender = "Nam",
            DateOfBirth = new DateTime(2018, 5, 10),
            Status = "Active",
            ClassAssignments = new List<ClassAssignment>
            {
                new()
                {
                    Id = 100,
                    ClassId = 1,
                    Class = schoolClass,
                    IsActive = true
                }
            }
        };

        var user = new User
        {
            Id = 5,
            FullName = "Nguyen Van A",
            Email = "a@school.edu.vn",
            PhoneNumber = "0901234567",
            Status = AccountStatus.Active,
            CreatedAt = DateTime.UtcNow.AddMonths(-6),
            UserRoles = new List<UserRole>
            {
                new() { Role = new Role { Id = 1, Name = "Teacher" } },
                new() { Role = new Role { Id = 2, Name = "Parent" } }
            },
            StaffProfile = new StaffProfile
            {
                Id = 2,
                StaffCode = "GV001",
                Department = "Tieu hoc",
                Position = "Giao vien",
                IsHomeroomTeacher = true,
                HomeroomClasses = new List<Class> { schoolClass }
            },
            Guardian = new Guardian
            {
                Id = 3,
                Occupation = "Kỹ sư",
                Address = "123 Nguyen Trai, Ha Noi",
                StudentGuardians = new List<StudentGuardian>
                {
                    new()
                    {
                        ManagesInApp = true,
                        Student = student,
                        Relationship = RelationshipTypes.Father,
                        IsPrimaryContact = true
                    }
                }
            }
        };

        var users = new List<User> { user };
        UserRepoMock.Setup(r => r.Query()).Returns(() => users.BuildMock());

        // Act
        var result = await _authService.GetProfileAsync(5);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Data.Should().NotBeNull();
        result.Data!.UserId.Should().Be(5);
        result.Data.FullName.Should().Be("Nguyen Van A");
        result.Data.Email.Should().Be("a@school.edu.vn");
        result.Data.PhoneNumber.Should().Be("0901234567");
        result.Data.Roles.Should().Contain(new[] { "Teacher", "Parent" });

        // Staff profile assertions
        result.Data.StaffProfile.Should().NotBeNull();
        result.Data.StaffProfile!.StaffCode.Should().Be("GV001");
        result.Data.StaffProfile.Department.Should().Be("Tieu hoc");
        result.Data.StaffProfile.Position.Should().Be("Giao vien");
        result.Data.StaffProfile.IsHomeroomTeacher.Should().BeTrue();
        result.Data.StaffProfile.HomeroomClassName.Should().Be("1A1");

        // Guardian profile assertions
        result.Data.GuardianProfile.Should().NotBeNull();
        result.Data.GuardianProfile.Occupation.Should().Be("Kỹ sư");
        result.Data.GuardianProfile.Address.Should().Be("123 Nguyen Trai, Ha Noi");
        result.Data.GuardianProfile.Children.Should().HaveCount(1);

        var child = result.Data.GuardianProfile.Children[0];
        child.StudentId.Should().Be(10);
        child.StudentCode.Should().Be("HS001");
        child.FullName.Should().Be("Nguyen Con");
        child.ClassName.Should().Be("1A1");
        child.Relationship.Should().Be("Bố (Cha)");
        child.IsPrimaryContact.Should().BeTrue();
    }

    [Fact]
    public async Task UpdateProfileAsync_WhenFullNameIsEmpty_ReturnsMSG01()
    {
        // Act
        var result = await _authService.UpdateProfileAsync(1, new UpdateProfileRequestDto
        {
            FullName = "   "
        });

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG01.Code);
        result.Message.Should().Be(SystemMessages.MSG01.Content);
    }

    [Fact]
    public async Task UpdateProfileAsync_WhenUserNotFound_ReturnsMSG07()
    {
        // Arrange
        var emptyUsers = new List<User>();
        UserRepoMock.Setup(r => r.Query()).Returns(() => emptyUsers.BuildMock());

        // Act
        var result = await _authService.UpdateProfileAsync(999, new UpdateProfileRequestDto
        {
            FullName = "Nguyen Van B"
        });

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG07.Code);
        result.Message.Should().Be(SystemMessages.MSG07.Content);
    }

    [Fact]
    public async Task UpdateProfileAsync_WhenValidGuardianUser_UpdatesFieldsAndReturnsMSG47()
    {
        // Arrange
        var user = new User
        {
            Id = 7,
            FullName = "Ten Cu",
            Email = "cu@school.edu.vn",
            PhoneNumber = "0900000000",
            Status = AccountStatus.Active,
            UserRoles = new List<UserRole>
            {
                new() { Role = new Role { Id = 3, Name = "Parent" } }
            },
            Guardian = new Guardian
            {
                Id = 12,
                Address = "Dia Chi Cu",
                Occupation = "Nghe Cu"
            }
        };

        var users = new List<User> { user };
        UserRepoMock.Setup(r => r.Query()).Returns(() => users.BuildMock());

        var updateRequest = new UpdateProfileRequestDto
        {
            FullName = "Nguyen Van Moi",
            PhoneNumber = "0911223344",
            Email = "cu@school.edu.vn",
            Address = "456 Kim Ma, Ha Noi",
            Occupation = "Bac si"
        };

        // Act
        var result = await _authService.UpdateProfileAsync(7, updateRequest);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Code.Should().Be(SystemMessages.MSG47.Code);
        result.Message.Should().Be(SystemMessages.MSG47.Content);

        user.FullName.Should().Be("Nguyen Van Moi");
        user.PhoneNumber.Should().Be("0911223344");
        user.Email.Should().Be("cu@school.edu.vn");
        user.UpdatedAt.Should().NotBeNull();
        user.Guardian!.Address.Should().Be("456 Kim Ma, Ha Noi");
        user.Guardian.Occupation.Should().Be("Bac si");
        // The linked guardian record follows the Parent's own changes (SSAWP-151)
        user.Guardian.FullName.Should().Be("Nguyen Van Moi");
        user.Guardian.PhoneNumber.Should().Be("0911223344");

        result.Data.Should().NotBeNull();
        result.Data!.FullName.Should().Be("Nguyen Van Moi");
        result.Data.PhoneNumber.Should().Be("0911223344");
        result.Data.Email.Should().Be("cu@school.edu.vn");
        result.Data.GuardianProfile.Should().NotBeNull();
        result.Data.GuardianProfile!.Address.Should().Be("456 Kim Ma, Ha Noi");
        result.Data.GuardianProfile.Occupation.Should().Be("Bac si");

        UnitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>A Parent account with its guardian record, phone 0900000000, for the profile save tests.</summary>
    private User ParentWithPhone()
    {
        var user = new User
        {
            Id = 7,
            FullName = "Ten Cu",
            Email = "cu@school.edu.vn",
            PhoneNumber = "0900000000",
            Status = AccountStatus.Active,
            UserRoles = new List<UserRole> { new() { Role = new Role { Id = 3, Name = "Parent" } } },
            Guardian = new Guardian { Id = 12, FullName = "Ten Cu", PhoneNumber = "0900000000", Address = "Dia Chi Cu", Occupation = "Nghe Cu" }
        };
        var users = new List<User> { user };
        UserRepoMock.Setup(r => r.Query()).Returns(() => users.BuildMock());
        return user;
    }

    [Fact]
    public async Task UpdateProfileAsync_EmptyPhone_ClearsItOnTheAccountAndTheGuardianRecord()
    {
        var user = ParentWithPhone();

        var result = await _authService.UpdateProfileAsync(7, new UpdateProfileRequestDto
        {
            FullName = "Ten Cu", PhoneNumber = "  ", Address = "Dia Chi Cu", Occupation = "Nghe Cu"
        });

        result.Success.Should().BeTrue();
        user.PhoneNumber.Should().BeNull("an emptied phone box clears the number");
        user.Guardian!.PhoneNumber.Should().BeNull("the guardian record follows the Parent's profile");
    }

    [Fact]
    public async Task UpdateProfileAsync_PhoneNotSent_KeepsIt()
    {
        var user = ParentWithPhone();

        var result = await _authService.UpdateProfileAsync(7, new UpdateProfileRequestDto
        {
            FullName = "Ten Cu", PhoneNumber = null, Address = "Dia Chi Cu"
        });

        result.Success.Should().BeTrue();
        user.PhoneNumber.Should().Be("0900000000");
        user.Guardian!.PhoneNumber.Should().Be("0900000000");
    }

    [Fact]
    public async Task UpdateProfileAsync_EmptyAddress_IsRefused_OVR15()
    {
        var user = ParentWithPhone();

        var result = await _authService.UpdateProfileAsync(7, new UpdateProfileRequestDto
        {
            FullName = "Ten Cu", PhoneNumber = "0900000000", Address = " "
        });

        result.Success.Should().BeFalse();
        result.Errors.Should().Contain("Vui lòng nhập địa chỉ.");
        user.Guardian!.Address.Should().Be("Dia Chi Cu");
    }

    [Fact]
    public async Task UpdateProfileAsync_EmptyOccupation_ClearsIt()
    {
        var user = ParentWithPhone();

        var result = await _authService.UpdateProfileAsync(7, new UpdateProfileRequestDto
        {
            FullName = "Ten Cu", PhoneNumber = "0900000000", Address = "Dia Chi Cu", Occupation = ""
        });

        result.Success.Should().BeTrue();
        user.Guardian!.Occupation.Should().BeNull();
    }

    [Fact]
    public async Task UpdateProfileAsync_WhenStaffUserWithoutGuardian_UpdatesUserCoreFieldsOnly()
    {
        // Arrange
        var user = new User
        {
            Id = 8,
            FullName = "Can Bo Cu",
            Email = "canbo@school.edu.vn",
            PhoneNumber = "0911111111",
            Status = AccountStatus.Active,
            UserRoles = new List<UserRole>
            {
                new() { Role = new Role { Id = 4, Name = "Admin" } }
            },
            Guardian = null
        };

        var users = new List<User> { user };
        UserRepoMock.Setup(r => r.Query()).Returns(() => users.BuildMock());

        var updateRequest = new UpdateProfileRequestDto
        {
            FullName = "Can Bo Moi",
            PhoneNumber = "0922222222",
            Email = "canbo@school.edu.vn",
            Address = "Ignored Address",
            Occupation = "Ignored Occupation"
        };

        // Act
        var result = await _authService.UpdateProfileAsync(8, updateRequest);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Code.Should().Be(SystemMessages.MSG47.Code);

        user.FullName.Should().Be("Can Bo Moi");
        user.PhoneNumber.Should().Be("0922222222");
        user.Email.Should().Be("canbo@school.edu.vn");
        user.Guardian.Should().BeNull();

        result.Data.Should().NotBeNull();
        result.Data!.FullName.Should().Be("Can Bo Moi");
        result.Data.PhoneNumber.Should().Be("0922222222");
        result.Data.GuardianProfile.Should().BeNull();

        UnitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    private static User CreateUser(string passwordHash) => new()
    {
        Id = 7,
        Email = "teacher1@sawp.edu.vn",
        FullName = "Teacher One",
        PasswordHash = passwordHash,
        Status = AccountStatus.Active,
        UserRoles = new List<UserRole> { new() { Role = new Role { Name = "Teacher" } } }
    };

    [Theory]
    [InlineData(AccountStatus.PendingActivation)]
    [InlineData(AccountStatus.Deactivated)]
    public async Task LoginAsync_WhenAccountNotActive_ReturnsMSG03(AccountStatus status)
    {
        // Arrange: correct password, but only Active accounts may sign in (BR-01, BR-63); only the holder of the
        // password is told the account is not active
        var user = CreateUser(BCrypt.Net.BCrypt.HashPassword("Password@123", 4));
        user.Status = status;
        UserRepoMock.Setup(r => r.GetByEmailWithRolesAsync("teacher1@sawp.edu.vn", It.IsAny<CancellationToken>())).ReturnsAsync(user);

        // Act
        var result = await _authService.LoginAsync(new LoginRequestDto { Email = "teacher1@sawp.edu.vn", Password = "Password@123" });

        // Assert
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG03.Code);
    }

    [Fact]
    public async Task UpdateProfileAsync_WhenAttemptingSelfEmailChange_ReturnsMSG10()
    {
        // Arrange: BR-69 (BUG-SEC-05) - users cannot change their own login email
        var user = new User { Id = 7, FullName = "Ten Moi", Email = "a@school.edu.vn", Status = AccountStatus.Active };
        var users = new List<User> { user };
        UserRepoMock.Setup(r => r.Query()).Returns(() => users.BuildMock());

        // Act
        var result = await _authService.UpdateProfileAsync(7, new UpdateProfileRequestDto { FullName = "Ten Moi", Email = "moi@school.edu.vn" });

        // Assert
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG10.Code);
        user.Email.Should().Be("a@school.edu.vn");
        UnitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task LoginAsync_WhenPasswordMatchesBcryptHash_ReturnsToken()
    {
        // Arrange
        var user = CreateUser(BCrypt.Net.BCrypt.HashPassword("Password@123", 4));
        UserRepoMock.Setup(r => r.GetByEmailWithRolesAsync("teacher1@sawp.edu.vn", It.IsAny<CancellationToken>())).ReturnsAsync(user);

        // Act
        var result = await _authService.LoginAsync(new LoginRequestDto { Email = "teacher1@sawp.edu.vn", Password = "Password@123" });

        // Assert
        result.Success.Should().BeTrue();
        result.Data!.Token.Should().NotBeNullOrEmpty();
    }

    [Theory]
    [InlineData("Password@123", "Password@123")]
    [InlineData("", "Password@123")]
    public async Task LoginAsync_WhenStoredPasswordIsNotBcryptHash_ReturnsMSG02(string storedValue, string typedPassword)
    {
        // Arrange: the stored value equals the typed password but is plain text
        var user = CreateUser(storedValue);
        UserRepoMock.Setup(r => r.GetByEmailWithRolesAsync("teacher1@sawp.edu.vn", It.IsAny<CancellationToken>())).ReturnsAsync(user);

        // Act
        var result = await _authService.LoginAsync(new LoginRequestDto { Email = "teacher1@sawp.edu.vn", Password = typedPassword });

        // Assert
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG02.Code);
    }

    [Fact]
    public async Task ChangePasswordAsync_WhenStoredPasswordIsNotBcryptHash_ReturnsMSG02AndKeepsStoredValue()
    {
        // Arrange
        var user = CreateUser("Password@123");
        UserRepoMock.Setup(r => r.GetByIdWithRolesAsync(user.Id, It.IsAny<CancellationToken>())).ReturnsAsync(user);

        // Act
        var result = await _authService.ChangePasswordAsync(user.Id, new ChangePasswordRequestDto
        {
            CurrentPassword = "Password@123",
            NewPassword = "NewPassword@456",
            ConfirmPassword = "NewPassword@456"
        });

        // Assert
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG02.Code);
        user.PasswordHash.Should().Be("Password@123");
        // Only the audit entry of the refused change is saved; the password stays as it was
        AuditServiceMock.Verify(a => a.LogActionAsync(user.Id, AuditActions.UserChangePassword, It.IsAny<string>(),
            It.IsAny<string?>(), It.IsAny<object?>(), It.IsAny<object?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ChangePasswordAsync_WhenCurrentPasswordMatches_StoresNewBcryptHash()
    {
        // Arrange
        var user = CreateUser(BCrypt.Net.BCrypt.HashPassword("Password@123", 4));
        UserRepoMock.Setup(r => r.GetByIdWithRolesAsync(user.Id, It.IsAny<CancellationToken>())).ReturnsAsync(user);

        // Act
        var result = await _authService.ChangePasswordAsync(user.Id, new ChangePasswordRequestDto
        {
            CurrentPassword = "Password@123",
            NewPassword = "NewPassword@456",
            ConfirmPassword = "NewPassword@456"
        });

        // Assert
        result.Success.Should().BeTrue();
        BCrypt.Net.BCrypt.Verify("NewPassword@456", user.PasswordHash).Should().BeTrue();
        UnitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // ===================== SSAWP-98: UC-06, UC-04, BR-03 =====================

    private static User UserWithRole(int id, string email, string role, AccountStatus status, string passwordHash = "") => new()
    {
        Id = id,
        Email = email,
        FullName = "User " + id,
        PasswordHash = passwordHash,
        Status = status,
        UserRoles = new List<UserRole> { new() { Role = new Role { Name = role } } }
    };

    private void SetupUsers(params User[] users)
    {
        var list = users.ToList();
        UserRepoMock.Setup(r => r.Query()).Returns(() => list.BuildMock());
    }

    [Theory]
    [InlineData("")]
    [InlineData("not-an-email")]
    [InlineData("a b@school.vn")]
    public async Task RequestPasswordLink_InvalidEmail_ReturnsMSG01(string email)
    {
        var result = await _authService.RequestPasswordLinkAsync(new ForgotPasswordRequestDto { Email = email });

        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG01.Code);
    }

    [Fact]
    public async Task RequestPasswordLink_UnknownEmail_ReturnsMSG56WithoutLink()
    {
        SetupUsers(UserWithRole(1, "known@school.vn", "Teacher", AccountStatus.Active));

        var result = await _authService.RequestPasswordLinkAsync(new ForgotPasswordRequestDto { Email = "unknown@school.vn" });

        result.Success.Should().BeTrue();
        result.Code.Should().Be(SystemMessages.MSG56.Code);
        _queue.Items.Should().BeEmpty();
        _linksMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task RequestPasswordLink_ActiveAccount_SendsRecoveryLink_ReturnsMSG56()
    {
        var user = UserWithRole(1, "teacher@school.vn", "Teacher", AccountStatus.Active, "hash");
        SetupUsers(user);

        var result = await _authService.RequestPasswordLinkAsync(new ForgotPasswordRequestDto { Email = "TEACHER@school.vn" });

        result.Code.Should().Be(SystemMessages.MSG56.Code);
        // BR-04: the answer does not wait for the link, so its timing does not depend on the address
        _linksMock.Verify(l => l.SendRecoveryLinkAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()), Times.Never);
        _queue.Items.Should().ContainSingle();

        await RunQueuedWorkAsync();
        _linksMock.Verify(l => l.SendRecoveryLinkAsync(user, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RequestPasswordLink_PendingActivationAccount_SendsActivationLink()
    {
        var user = UserWithRole(1, "new@school.vn", "Teacher", AccountStatus.PendingActivation);
        SetupUsers(user);

        var result = await _authService.RequestPasswordLinkAsync(new ForgotPasswordRequestDto { Email = "new@school.vn" });
        await RunQueuedWorkAsync();

        result.Code.Should().Be(SystemMessages.MSG56.Code);
        _linksMock.Verify(l => l.SendActivationLinkAsync(user, It.IsAny<CancellationToken>()), Times.Once);
        _linksMock.Verify(l => l.SendRecoveryLinkAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData("Admin", AccountStatus.Active)]
    [InlineData("Teacher", AccountStatus.Deactivated)]
    public async Task RequestPasswordLink_AdministratorOrDeactivated_NoLink_SameMSG56(string role, AccountStatus status)
    {
        SetupUsers(UserWithRole(1, "x@school.vn", role, status, "hash"));

        var result = await _authService.RequestPasswordLinkAsync(new ForgotPasswordRequestDto { Email = "x@school.vn" });

        result.Success.Should().BeTrue();
        result.Code.Should().Be(SystemMessages.MSG56.Code);
        _queue.Items.Should().BeEmpty();
        _linksMock.VerifyNoOtherCalls();
    }

    [Fact]
    public async Task RequestPasswordLink_AccountDeactivatedBeforeTheQueuedWorkRuns_NoLink()
    {
        var user = UserWithRole(1, "t@school.vn", "Teacher", AccountStatus.Active, "hash");
        SetupUsers(user);

        await _authService.RequestPasswordLinkAsync(new ForgotPasswordRequestDto { Email = "t@school.vn" });
        user.Status = AccountStatus.Deactivated; // changed between the request and the background send
        await RunQueuedWorkAsync();

        _linksMock.Verify(l => l.SendRecoveryLinkAsync(It.IsAny<User>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task RequestPasswordLink_EmailServiceDown_ReturnsMSG59EvenForUnknownEmail()
    {
        _emailMock.Setup(e => e.IsAvailableAsync(It.IsAny<CancellationToken>())).ReturnsAsync(false);
        SetupUsers();

        var result = await _authService.RequestPasswordLinkAsync(new ForgotPasswordRequestDto { Email = "unknown@school.vn" });

        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG59.Code);
    }

    [Fact]
    public async Task RequestPasswordLink_FourthRequestForSameEmail_ReturnsMSG58()
    {
        SetupUsers();
        for (var i = 0; i < 3; i++)
        {
            (await _authService.RequestPasswordLinkAsync(new ForgotPasswordRequestDto { Email = "a@school.vn" })).Code
                .Should().Be(SystemMessages.MSG56.Code);
        }

        var fourth = await _authService.RequestPasswordLinkAsync(new ForgotPasswordRequestDto { Email = "A@school.vn" });
        var other = await _authService.RequestPasswordLinkAsync(new ForgotPasswordRequestDto { Email = "b@school.vn" });

        fourth.Code.Should().Be(SystemMessages.MSG58.Code);
        other.Code.Should().Be(SystemMessages.MSG56.Code, "the limit is per email address entered");
    }

    private VerificationToken SetupLink(VerificationTokenPurpose purpose, User user)
    {
        var token = new VerificationToken { Id = 5, UserId = user.Id, User = user, Purpose = purpose, ExpiresAt = DateTime.UtcNow.AddMinutes(10) };
        _linksMock.Setup(l => l.FindUsableAsync("raw-token", It.IsAny<CancellationToken>())).ReturnsAsync(token);
        SetupRepository(new List<VerificationToken> { token });
        return token;
    }

    [Theory]
    [InlineData(AccountStatus.PendingActivation, true)]
    [InlineData(AccountStatus.Active, false)]
    public async Task ConfirmEmailChange_EndsEveryOpenLinkOfTheOldAddress(AccountStatus status, bool pending)
    {
        var user = UserWithRole(1, "old@school.vn", "Parent", status);
        var change = new VerificationToken { Id = 5, UserId = 1, User = user, Purpose = VerificationTokenPurpose.EmailChange,
            NewEmail = "new@school.vn", ExpiresAt = DateTime.UtcNow.AddMinutes(30) };
        var activation = new VerificationToken { Id = 6, UserId = 1, User = user, Purpose = VerificationTokenPurpose.Activation,
            ExpiresAt = DateTime.UtcNow.AddHours(72) };
        var recovery = new VerificationToken { Id = 7, UserId = 1, User = user, Purpose = VerificationTokenPurpose.PasswordRecovery,
            ExpiresAt = DateTime.UtcNow.AddMinutes(15) };
        var otherUsers = new VerificationToken { Id = 8, UserId = 2, Purpose = VerificationTokenPurpose.Activation,
            ExpiresAt = DateTime.UtcNow.AddHours(72) };
        if (!pending)
        {
            activation.UsedAt = DateTime.UtcNow.AddDays(-1); // activated long ago
        }
        _linksMock.Setup(l => l.FindUsableAsync("raw-token", It.IsAny<CancellationToken>())).ReturnsAsync(change);
        SetupRepository(new List<VerificationToken> { change, activation, recovery, otherUsers });
        SetupRepository(new List<Guardian>());
        var users = new List<User> { user };
        UserRepoMock.Setup(r => r.Query()).Returns(() => users.BuildMock());

        var result = await _authService.ConfirmEmailChangeAsync("raw-token");

        result.Success.Should().BeTrue();
        user.Email.Should().Be("new@school.vn");
        recovery.ExpiresAt.Should().BeOnOrBefore(DateTime.UtcNow, "a recovery link sent to the old address must not work");
        if (pending)
        {
            activation.ExpiresAt.Should().BeOnOrBefore(DateTime.UtcNow, "an activation link sent to the old address must not work");
        }
        otherUsers.ExpiresAt.Should().BeAfter(DateTime.UtcNow, "links of other accounts stay open");
        _linksMock.Verify(l => l.SendActivationLinkAsync(It.Is<User>(u => u.Email == "new@school.vn"), It.IsAny<CancellationToken>()),
            pending ? Times.Once() : Times.Never(), "a pending account gets a new activation link at the new address");
        _linksMock.Verify(l => l.SendEmailChangedNoticeAsync(user, "old@school.vn", It.IsAny<DateTime>(), It.IsAny<CancellationToken>()),
            Times.Once(), "OVR-63: the old address is told (MSG340)");
    }

    /// <summary>A confirmed change of a Parent account: the guardian record keeps the same email as the account.</summary>
    private (User User, Guardian Guardian) SetupConfirmedEmailChange()
    {
        var user = UserWithRole(1, "old@school.vn", "Parent", AccountStatus.Active);
        var guardian = new Guardian { Id = 3, UserId = 1, FullName = "Phụ Huynh Ba", Email = "old@school.vn" };
        var change = new VerificationToken { Id = 5, UserId = 1, User = user, Purpose = VerificationTokenPurpose.EmailChange,
            NewEmail = "new@school.vn", ExpiresAt = DateTime.UtcNow.AddMinutes(30) };
        _linksMock.Setup(l => l.FindUsableAsync("raw-token", It.IsAny<CancellationToken>())).ReturnsAsync(change);
        SetupRepository(new List<VerificationToken> { change });
        SetupRepository(new List<Guardian> { guardian });
        var users = new List<User> { user };
        UserRepoMock.Setup(r => r.Query()).Returns(() => users.BuildMock());
        return (user, guardian);
    }

    [Fact]
    public async Task OVR63_ConfirmEmailChange_TellsTheOldAddress_AndAuditsTheNotice()
    {
        var (user, guardian) = SetupConfirmedEmailChange();
        _linksMock.Setup(l => l.SendEmailChangedNoticeAsync(user, "old@school.vn", It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        var result = await _authService.ConfirmEmailChangeAsync("raw-token");

        result.Success.Should().BeTrue();
        guardian.Email.Should().Be("new@school.vn", "BR-69: the guardian record changes with the account");
        _linksMock.Verify(l => l.SendEmailChangedNoticeAsync(user, "old@school.vn", It.IsAny<DateTime>(), It.IsAny<CancellationToken>()), Times.Once());
        AuditServiceMock.Verify(a => a.LogActionAsync(1, AuditActions.UserEmailChangeNotice, nameof(User), "1",
            It.IsAny<object?>(), It.Is<object?>(v => v!.ToString()!.Contains("Sent = True")), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Once());
    }

    [Fact]
    public async Task OVR63_ConfirmEmailChange_NoticeCannotBeSent_ChangeStands_FailureAudited()
    {
        var (user, _) = SetupConfirmedEmailChange();
        _linksMock.Setup(l => l.SendEmailChangedNoticeAsync(user, "old@school.vn", It.IsAny<DateTime>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await _authService.ConfirmEmailChangeAsync("raw-token");

        result.Success.Should().BeTrue();
        user.Email.Should().Be("new@school.vn");
        AuditServiceMock.Verify(a => a.LogActionAsync(1, AuditActions.UserEmailChangeNotice, nameof(User), "1",
            It.IsAny<object?>(), It.Is<object?>(v => v!.ToString()!.Contains("Sent = False")), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Once());
    }

    [Fact]
    public async Task CheckPasswordLink_UnknownOrUsedLink_ReturnsMSG57()
    {
        _linksMock.Setup(l => l.FindUsableAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync((VerificationToken?)null);

        var result = await _authService.CheckPasswordLinkAsync(new PasswordLinkCheckRequestDto { Token = "whatever" });

        result.Code.Should().Be(SystemMessages.MSG57.Code);
    }

    [Fact]
    public async Task CheckPasswordLink_ValidActivationLink_ReturnsPurposeWithoutUsingIt()
    {
        var token = SetupLink(VerificationTokenPurpose.Activation, UserWithRole(1, "n@school.vn", "Teacher", AccountStatus.PendingActivation));

        var result = await _authService.CheckPasswordLinkAsync(new PasswordLinkCheckRequestDto { Token = "raw-token" });

        result.Success.Should().BeTrue();
        result.Data!.Purpose.Should().Be("Activation");
        token.UsedAt.Should().BeNull();
        UnitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task SetPasswordWithLink_Activation_ActivatesAccountAndUsesLink_ReturnsMSG46()
    {
        var user = UserWithRole(1, "n@school.vn", "Teacher", AccountStatus.PendingActivation);
        var token = SetupLink(VerificationTokenPurpose.Activation, user);

        var result = await _authService.SetPasswordWithLinkAsync(new SetPasswordWithLinkRequestDto
        {
            Token = "raw-token", NewPassword = "NewPassword@456", ConfirmPassword = "NewPassword@456"
        });

        result.Code.Should().Be(SystemMessages.MSG46.Code);
        user.Status.Should().Be(AccountStatus.Active);
        user.EmailVerifiedAt.Should().NotBeNull();
        user.SessionVersion.Should().Be(1);
        BCrypt.Net.BCrypt.Verify("NewPassword@456", user.PasswordHash).Should().BeTrue();
        token.UsedAt.Should().NotBeNull();
        UnitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("NewPassword@456", "Different@456")]
    [InlineData("short", "short")]
    public async Task SetPasswordWithLink_BadPasswordOrConfirmation_ReturnsMSG04(string password, string confirm)
    {
        var user = UserWithRole(1, "t@school.vn", "Teacher", AccountStatus.Active, "hash");
        var token = SetupLink(VerificationTokenPurpose.PasswordRecovery, user);

        var result = await _authService.SetPasswordWithLinkAsync(new SetPasswordWithLinkRequestDto { Token = "raw-token", NewPassword = password, ConfirmPassword = confirm });

        result.Code.Should().Be(SystemMessages.MSG04.Code);
        token.UsedAt.Should().BeNull();
        user.PasswordHash.Should().Be("hash");
    }

    [Theory]
    [InlineData(VerificationTokenPurpose.PasswordRecovery, AccountStatus.Deactivated, "Teacher")]
    [InlineData(VerificationTokenPurpose.Activation, AccountStatus.Active, "Teacher")]
    [InlineData(VerificationTokenPurpose.PasswordRecovery, AccountStatus.Active, "Admin")]
    [InlineData(VerificationTokenPurpose.EmailChange, AccountStatus.Active, "Teacher")]
    public async Task SetPasswordWithLink_LinkNotForThisAccountState_ReturnsMSG57(VerificationTokenPurpose purpose, AccountStatus status, string role)
    {
        var user = UserWithRole(1, "t@school.vn", role, status, "hash");
        SetupLink(purpose, user);

        var result = await _authService.SetPasswordWithLinkAsync(new SetPasswordWithLinkRequestDto
        {
            Token = "raw-token", NewPassword = "NewPassword@456", ConfirmPassword = "NewPassword@456"
        });

        result.Code.Should().Be(SystemMessages.MSG57.Code);
        user.PasswordHash.Should().Be("hash");
    }

    // BR-01: an account waiting for activation has no password yet, so any password is wrong: the same MSG02 as an
    // unknown email, which tells the caller nothing about the account
    [Fact]
    public async Task LoginAsync_PendingActivationWithoutPassword_ReturnsMSG02()
    {
        var user = CreateUser(string.Empty);
        user.Status = AccountStatus.PendingActivation;
        UserRepoMock.Setup(r => r.GetByEmailWithRolesAsync("teacher1@sawp.edu.vn", It.IsAny<CancellationToken>())).ReturnsAsync(user);

        var result = await _authService.LoginAsync(new LoginRequestDto { Email = "teacher1@sawp.edu.vn", Password = "anything" });

        result.Code.Should().Be(SystemMessages.MSG02.Code);
    }

    // BR-01: the password is checked before the account status. A wrong password on a Pending Activation or Disabled
    // account gets MSG02, exactly as an unknown email does, so a caller without the password cannot learn that the
    // account exists or that it is not active.
    [Theory]
    [InlineData(AccountStatus.PendingActivation)]
    [InlineData(AccountStatus.Deactivated)]
    public async Task LoginAsync_WrongPasswordOnInactiveAccount_ReturnsMSG02_StatusNotRevealed(AccountStatus status)
    {
        var user = CreateUser(BCrypt.Net.BCrypt.HashPassword("Password@123", 4));
        user.Status = status;
        UserRepoMock.Setup(r => r.GetByEmailWithRolesAsync("teacher1@sawp.edu.vn", It.IsAny<CancellationToken>())).ReturnsAsync(user);
        UserRepoMock.Setup(r => r.GetByEmailWithRolesAsync("nobody@sawp.edu.vn", It.IsAny<CancellationToken>())).ReturnsAsync((User?)null);

        var wrongPassword = await _authService.LoginAsync(new LoginRequestDto { Email = "teacher1@sawp.edu.vn", Password = "Wrong@12345" });
        var unknownEmail = await _authService.LoginAsync(new LoginRequestDto { Email = "nobody@sawp.edu.vn", Password = "Wrong@12345" });

        wrongPassword.Code.Should().Be(SystemMessages.MSG02.Code);
        wrongPassword.Message.Should().Be(unknownEmail.Message, "the answer must not differ from that for an unknown email");
    }

    // An unknown email and an account without a password must cost about as long as a wrong password on a real
    // account: a quicker answer would tell a caller that no account uses the email. The real hash uses BCrypt's
    // default work factor, as stored passwords do.
    [Fact]
    public async Task LoginAsync_UnknownEmailAndNoPassword_TakeAsLongAsAWrongPassword()
    {
        var realAccount = CreateUser(BCrypt.Net.BCrypt.HashPassword("Password@123"));
        var noPasswordAccount = CreateUser(string.Empty);
        noPasswordAccount.Status = AccountStatus.PendingActivation;
        UserRepoMock.Setup(r => r.GetByEmailWithRolesAsync("teacher1@sawp.edu.vn", It.IsAny<CancellationToken>())).ReturnsAsync(realAccount);
        UserRepoMock.Setup(r => r.GetByEmailWithRolesAsync("pending@sawp.edu.vn", It.IsAny<CancellationToken>())).ReturnsAsync(noPasswordAccount);
        UserRepoMock.Setup(r => r.GetByEmailWithRolesAsync("nobody@sawp.edu.vn", It.IsAny<CancellationToken>())).ReturnsAsync((User?)null);

        // The first unknown-email call also builds the placeholder hash once; it is not measured
        await _authService.LoginAsync(new LoginRequestDto { Email = "nobody@sawp.edu.vn", Password = "Wrong@12345" });

        // The three cases run in turns, so that each round compares them under the same machine load (other tests
        // run at the same time). One round in which both take more than half the time of the wrong password is
        // enough; without the placeholder check they take ~0 ms in every round.
        bool similarInSomeRound = false;
        for (var round = 0; round < TimingRounds; round++)
        {
            var wrongPasswordTime = await MeasureLoginAsync("teacher1@sawp.edu.vn");
            var unknownEmailTime = await MeasureLoginAsync("nobody@sawp.edu.vn");
            var noPasswordTime = await MeasureLoginAsync("pending@sawp.edu.vn");
            if (unknownEmailTime > wrongPasswordTime / 2 && noPasswordTime > wrongPasswordTime / 2)
            {
                similarInSomeRound = true;
                break;
            }
        }

        similarInSomeRound.Should().BeTrue("an unknown email and an account without a password must cost a BCrypt check too");
    }

    // How many rounds the timing test may try before it fails
    private const int TimingRounds = 5;

    private async Task<TimeSpan> MeasureLoginAsync(string email)
    {
        var stopwatch = System.Diagnostics.Stopwatch.StartNew();
        var result = await _authService.LoginAsync(new LoginRequestDto { Email = email, Password = "Wrong@12345" });
        stopwatch.Stop();
        result.Code.Should().Be(SystemMessages.MSG02.Code);
        return stopwatch.Elapsed;
    }

    // Sign-ins are written to the audit log: a success under the account that signed in, a refusal with no user
    // (nobody signed in), the account as entity when one was found, and the reason
    [Fact]
    public async Task LoginAsync_Success_IsAudited()
    {
        var user = CreateUser(BCrypt.Net.BCrypt.HashPassword("Password@123", 4));
        UserRepoMock.Setup(r => r.GetByEmailWithRolesAsync("teacher1@sawp.edu.vn", It.IsAny<CancellationToken>())).ReturnsAsync(user);

        var result = await _authService.LoginAsync(new LoginRequestDto { Email = "teacher1@sawp.edu.vn", Password = "Password@123" });

        result.Success.Should().BeTrue();
        AuditServiceMock.Verify(a => a.LogActionAsync(user.Id, AuditActions.UserLogin, nameof(User), user.Id.ToString(),
            null, It.IsAny<object?>(), null, It.IsAny<CancellationToken>()), Times.Once);
        UnitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Theory]
    [InlineData("nobody@sawp.edu.vn", "Wrong@12345", AccountStatus.Active, "UnknownEmail")]
    [InlineData("teacher1@sawp.edu.vn", "Wrong@12345", AccountStatus.Active, "WrongPassword")]
    [InlineData("teacher1@sawp.edu.vn", "Password@123", AccountStatus.Deactivated, "AccountNotActive")]
    public async Task LoginAsync_Refused_IsAuditedWithReason(string email, string password, AccountStatus status, string reason)
    {
        var user = CreateUser(BCrypt.Net.BCrypt.HashPassword("Password@123", 4));
        user.Status = status;
        UserRepoMock.Setup(r => r.GetByEmailWithRolesAsync("teacher1@sawp.edu.vn", It.IsAny<CancellationToken>())).ReturnsAsync(user);
        UserRepoMock.Setup(r => r.GetByEmailWithRolesAsync("nobody@sawp.edu.vn", It.IsAny<CancellationToken>())).ReturnsAsync((User?)null);
        object? loggedValues = null;
        string? loggedEntityId = null;
        AuditServiceMock
            .Setup(a => a.LogActionAsync(null, AuditActions.UserLoginFailed, nameof(User), It.IsAny<string?>(),
                null, It.IsAny<object?>(), null, It.IsAny<CancellationToken>()))
            .Callback<int?, string, string, string?, object?, object?, string?, CancellationToken>(
                (_, _, _, entityId, _, newValues, _, _) => { loggedEntityId = entityId; loggedValues = newValues; })
            .Returns(Task.CompletedTask);

        var result = await _authService.LoginAsync(new LoginRequestDto { Email = email, Password = password });

        result.Success.Should().BeFalse();
        var json = AuditService.SerializeValues(loggedValues);
        json.Should().Contain($"\"Reason\":\"{reason}\"");
        json.Should().Contain($"\"Email\":\"{email}\"");
        if (reason == "UnknownEmail")
        {
            loggedEntityId.Should().BeNull();
        }
        else
        {
            loggedEntityId.Should().Be(user.Id.ToString());
        }
        UnitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    // A password typed into the email field by mistake is not a valid email address, so it is never stored
    [Fact]
    public async Task LoginAsync_Refused_DoesNotStoreATypedValueThatIsNoEmail()
    {
        UserRepoMock.Setup(r => r.GetByEmailWithRolesAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync((User?)null);
        object? loggedValues = null;
        AuditServiceMock
            .Setup(a => a.LogActionAsync(null, AuditActions.UserLoginFailed, nameof(User), null,
                null, It.IsAny<object?>(), null, It.IsAny<CancellationToken>()))
            .Callback<int?, string, string, string?, object?, object?, string?, CancellationToken>(
                (_, _, _, _, _, newValues, _, _) => { loggedValues = newValues; })
            .Returns(Task.CompletedTask);

        await _authService.LoginAsync(new LoginRequestDto { Email = "MySecret@2026", Password = "MySecret@2026" });

        var json = AuditService.SerializeValues(loggedValues);
        json.Should().NotContain("MySecret");
        json.Should().Contain("\"Email\":null");
    }

    // One audit entry as the tests see it: actor, entity id and the stored new values (JSON)
    private sealed record AuditEntry(int? UserId, string? EntityId, string? NewValuesJson);

    // Records every audit entry written with the given action
    private List<AuditEntry> RecordAudit(string action)
    {
        var entries = new List<AuditEntry>();
        AuditServiceMock
            .Setup(a => a.LogActionAsync(It.IsAny<int?>(), action, It.IsAny<string>(), It.IsAny<string?>(),
                It.IsAny<object?>(), It.IsAny<object?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .Callback<int?, string, string, string?, object?, object?, string?, CancellationToken>(
                (userId, _, _, entityId, _, newValues, _, _) =>
                    entries.Add(new AuditEntry(userId, entityId, AuditService.SerializeValues(newValues))))
            .Returns(Task.CompletedTask);
        return entries;
    }

    // A refused own password change is audited when the current password is wrong (someone using the session may
    // be guessing it) or the account is no longer active; input errors are not
    [Fact]
    public async Task ChangePasswordAsync_WrongCurrentPassword_IsAudited()
    {
        var user = CreateUser(BCrypt.Net.BCrypt.HashPassword("Password@123", 4));
        UserRepoMock.Setup(r => r.GetByIdWithRolesAsync(user.Id, It.IsAny<CancellationToken>())).ReturnsAsync(user);
        var entries = RecordAudit(AuditActions.UserChangePasswordFailed);

        var result = await _authService.ChangePasswordAsync(user.Id, new ChangePasswordRequestDto
        {
            CurrentPassword = "Guess@12345", NewPassword = "NewPassword@456", ConfirmPassword = "NewPassword@456"
        });

        result.Code.Should().Be(SystemMessages.MSG02.Code);
        entries.Should().ContainSingle();
        entries[0].UserId.Should().Be(user.Id);
        entries[0].EntityId.Should().Be(user.Id.ToString());
        entries[0].NewValuesJson.Should().Contain("\"Reason\":\"WrongCurrentPassword\"");
        UnitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task ChangePasswordAsync_InputError_IsNotAudited()
    {
        var entries = RecordAudit(AuditActions.UserChangePasswordFailed);

        var result = await _authService.ChangePasswordAsync(7, new ChangePasswordRequestDto
        {
            CurrentPassword = "Password@123", NewPassword = "weak", ConfirmPassword = "weak"
        });

        result.Code.Should().Be(SystemMessages.MSG04.Code);
        entries.Should().BeEmpty();
    }

    // Every "forgot password" request is audited with the typed email and the result. Nobody is signed in, so there
    // is no actor; the account is named when one uses the email. The caller's answer does not change (MSG56).
    [Theory]
    [InlineData("teacher@school.vn", "Teacher", "LinkSent")]
    [InlineData("admin2@school.vn", "Admin", "NoLinkForAccount")]
    [InlineData("nobody@school.vn", null, "NoAccount")]
    public async Task RequestPasswordLink_IsAuditedWithTheResult(string email, string? role, string expectedResult)
    {
        if (role != null)
        {
            SetupUsers(UserWithRole(1, email, role, AccountStatus.Active, "hash"));
        }
        else
        {
            SetupUsers(UserWithRole(1, "known@school.vn", "Teacher", AccountStatus.Active, "hash"));
        }
        var entries = RecordAudit(AuditActions.UserPasswordLinkRequest);

        var result = await _authService.RequestPasswordLinkAsync(new ForgotPasswordRequestDto { Email = email });

        result.Code.Should().Be(SystemMessages.MSG56.Code);
        entries.Should().ContainSingle();
        entries[0].UserId.Should().BeNull();
        entries[0].NewValuesJson.Should().Contain($"\"Email\":\"{email}\"").And.Contain($"\"Result\":\"{expectedResult}\"");
        if (role == null)
        {
            entries[0].EntityId.Should().BeNull();
        }
        else
        {
            entries[0].EntityId.Should().Be("1");
        }
    }

    [Fact]
    public async Task RequestPasswordLink_OverTheLimit_IsAuditedAsTooManyRequests()
    {
        SetupUsers();
        var entries = RecordAudit(AuditActions.UserPasswordLinkRequest);
        for (var i = 0; i < 4; i++)
        {
            await _authService.RequestPasswordLinkAsync(new ForgotPasswordRequestDto { Email = "a@school.vn" });
        }

        entries.Should().HaveCount(4);
        entries[3].NewValuesJson.Should().Contain("\"Result\":\"TooManyRequests\"");
    }

    // A refused link is audited with the reason and, when the link exists, its account and purpose; never its value
    [Fact]
    public async Task CheckPasswordLink_UnknownLink_IsAuditedWithoutAccount()
    {
        _linksMock.Setup(l => l.FindUsableAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync((VerificationToken?)null);
        var entries = RecordAudit(AuditActions.UserLinkRejected);

        var result = await _authService.CheckPasswordLinkAsync(new PasswordLinkCheckRequestDto { Token = "made-up-link-value" });

        result.Code.Should().Be(SystemMessages.MSG57.Code);
        entries.Should().ContainSingle();
        entries[0].UserId.Should().BeNull();
        entries[0].EntityId.Should().BeNull();
        entries[0].NewValuesJson.Should().Contain("\"Reason\":\"UnknownLink\"").And.Contain("\"Step\":\"Open\"");
        entries[0].NewValuesJson.Should().NotContain("made-up-link-value");
    }

    [Theory]
    [InlineData(true, false, "AlreadyUsed")]
    [InlineData(false, true, "Expired")]
    public async Task SetPasswordWithLink_UsedOrExpiredLink_IsAuditedWithReasonAndAccount(bool used, bool expired, string reason)
    {
        _linksMock.Setup(l => l.FindUsableAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync((VerificationToken?)null);
        var stored = new VerificationToken
        {
            Id = 5, UserId = 7, Purpose = VerificationTokenPurpose.PasswordRecovery,
            ExpiresAt = expired ? DateTime.UtcNow.AddMinutes(-1) : DateTime.UtcNow.AddMinutes(10),
            UsedAt = used ? DateTime.UtcNow.AddMinutes(-5) : null
        };
        _linksMock.Setup(l => l.FindAnyAsync("raw-token", It.IsAny<CancellationToken>())).ReturnsAsync(stored);
        var entries = RecordAudit(AuditActions.UserLinkRejected);

        var result = await _authService.SetPasswordWithLinkAsync(new SetPasswordWithLinkRequestDto
        {
            Token = "raw-token", NewPassword = "NewPassword@456", ConfirmPassword = "NewPassword@456"
        });

        result.Code.Should().Be(SystemMessages.MSG57.Code);
        entries.Should().ContainSingle();
        entries[0].EntityId.Should().Be("7");
        entries[0].NewValuesJson.Should().Contain($"\"Reason\":\"{reason}\"")
            .And.Contain("\"Purpose\":\"PasswordRecovery\"").And.Contain("\"Step\":\"Use\"");
    }

    [Fact]
    public async Task ConfirmEmailChange_RefusedLink_IsAudited()
    {
        _linksMock.Setup(l => l.FindUsableAsync(It.IsAny<string>(), It.IsAny<CancellationToken>())).ReturnsAsync((VerificationToken?)null);
        var entries = RecordAudit(AuditActions.UserLinkRejected);

        var result = await _authService.ConfirmEmailChangeAsync("old-link");

        result.Code.Should().Be(SystemMessages.MSG57.Code);
        entries.Should().ContainSingle();
        entries[0].NewValuesJson.Should().Contain("\"Step\":\"Use\"");
    }

    [Fact]
    public async Task LoginAsync_AfterAdminReset_FlagsMustChangePasswordAndCarriesSessionVersion()
    {
        var user = CreateUser(BCrypt.Net.BCrypt.HashPassword("Temp@12345", 4));
        user.MustChangePassword = true;
        user.SessionVersion = 3;
        UserRepoMock.Setup(r => r.GetByEmailWithRolesAsync("teacher1@sawp.edu.vn", It.IsAny<CancellationToken>())).ReturnsAsync(user);

        var result = await _authService.LoginAsync(new LoginRequestDto { Email = "teacher1@sawp.edu.vn", Password = "Temp@12345" });

        result.Success.Should().BeTrue();
        result.Data!.MustChangePassword.Should().BeTrue();
        var jwt = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().ReadJwtToken(result.Data.Token);
        jwt.Claims.Single(c => c.Type == AuthService.SessionVersionClaim).Value.Should().Be("3");
    }

    [Fact]
    public async Task ChangePasswordAsync_ClearsForcedChange_EndsOtherSessions_ReturnsNewToken()
    {
        var user = CreateUser(BCrypt.Net.BCrypt.HashPassword("Temp@12345", 4));
        user.MustChangePassword = true;
        UserRepoMock.Setup(r => r.GetByIdWithRolesAsync(user.Id, It.IsAny<CancellationToken>())).ReturnsAsync(user);

        var result = await _authService.ChangePasswordAsync(user.Id, new ChangePasswordRequestDto { CurrentPassword = "Temp@12345", NewPassword = "NewPassword@456", ConfirmPassword = "NewPassword@456" });

        result.Code.Should().Be(SystemMessages.MSG46.Code);
        user.MustChangePassword.Should().BeFalse();
        user.SessionVersion.Should().Be(1);
        result.Data!.MustChangePassword.Should().BeFalse();
        var jwt = new System.IdentityModel.Tokens.Jwt.JwtSecurityTokenHandler().ReadJwtToken(result.Data.Token);
        jwt.Claims.Single(c => c.Type == AuthService.SessionVersionClaim).Value.Should().Be("1");
    }

    [Fact]
    public async Task ChangePasswordAsync_SameAsTemporaryPassword_ReturnsMSG89()
    {
        var user = CreateUser(BCrypt.Net.BCrypt.HashPassword("Temp@12345", 4));
        user.MustChangePassword = true;
        UserRepoMock.Setup(r => r.GetByIdWithRolesAsync(user.Id, It.IsAny<CancellationToken>())).ReturnsAsync(user);

        var result = await _authService.ChangePasswordAsync(user.Id, new ChangePasswordRequestDto { CurrentPassword = "Temp@12345", NewPassword = "Temp@12345", ConfirmPassword = "Temp@12345" });

        result.Code.Should().Be(SystemMessages.MSG89.Code);
        user.MustChangePassword.Should().BeTrue();
    }

    [Theory]
    [InlineData("Nguyen 123 <b>", "0911223344", "123 Kim Ma")]
    [InlineData("Nguyen Van A", "123", "123 Kim Ma")]
    [InlineData("Nguyen Van A", "0911223344", "<script>alert(1)</script>")]
    public async Task UI05_UpdateProfileAsync_InvalidNamePhoneOrHtmlAddress_ReturnsMSG01AndDoesNotSave(string fullName, string phone, string address)
    {
        var user = new User
        {
            Id = 7,
            FullName = "Phụ huynh Một",
            Email = "parent1@school.edu.vn",
            PhoneNumber = "0900000000",
            Status = AccountStatus.Active,
            Guardian = new Guardian
            {
                Id = 12,
                FullName = "Phụ huynh Một",
                PhoneNumber = "0900000000",
                Address = "Hà Nội",
                Occupation = "Kỹ sư"
            }
        };
        SetupUsers(user);

        var result = await _authService.UpdateProfileAsync(7, new UpdateProfileRequestDto
        {
            FullName = fullName,
            PhoneNumber = phone,
            Address = address
        });

        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG01.Code);
        user.FullName.Should().Be("Phụ huynh Một");
        user.PhoneNumber.Should().Be("0900000000");
        user.Guardian!.Address.Should().Be("Hà Nội");
        UnitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // OVR-16: a user's own profile name follows the same person-name rule as every other name in SAWP
    [Theory]
    [InlineData("An")]                          // one word
    [InlineData("Cô Nguyễn Mai Hương (GVCN)")] // a role in brackets is not part of a name
    [InlineData("Nguyễn  Mai Hương")]           // two spaces in a row
    public async Task OVR16_UpdateProfile_NameBreaksTheRule_IsRefused_NothingSaved(string name)
    {
        var user = new User { Id = 7, FullName = "Nguyễn Mai Hương", Email = "a@school.edu.vn", Status = AccountStatus.Active };
        var users = new List<User> { user };
        UserRepoMock.Setup(r => r.Query()).Returns(() => users.BuildMock());

        var result = await _authService.UpdateProfileAsync(7, new UpdateProfileRequestDto { FullName = name });

        result.Success.Should().BeFalse();
        result.Errors.Should().ContainSingle().Which.Should().StartWith("Trường họ và tên");
        user.FullName.Should().Be("Nguyễn Mai Hương");
        UnitOfWorkMock.Verify(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    // OVR-33 (BR-82): failed sign-ins are limited per email address entered

    private const string LimitedEmail = "teacher1@sawp.edu.vn";
    private const string CorrectPassword = "Password@123";
    private const string WrongPassword = "Wrong@1234";

    private async Task<ApiResponse<LoginResponseDto>> SignInAsync(string email, string password)
    {
        return await _authService.LoginAsync(new LoginRequestDto { Email = email, Password = password });
    }

    [Fact]
    public async Task OVR33_Login_AfterFiveFailures_RefusedWithMSG332_EvenWithTheCorrectPassword()
    {
        var user = CreateUser(BCrypt.Net.BCrypt.HashPassword(CorrectPassword, 4));
        UserRepoMock.Setup(r => r.GetByEmailWithRolesAsync(LimitedEmail, It.IsAny<CancellationToken>())).ReturnsAsync(user);

        for (int attempt = 1; attempt <= 5; attempt++)
        {
            var failed = await SignInAsync(LimitedEmail, WrongPassword);
            failed.Code.Should().Be(SystemMessages.MSG02.Code, $"attempt {attempt} is still a normal failure");
        }

        var refused = await SignInAsync(LimitedEmail, CorrectPassword);

        refused.Success.Should().BeFalse();
        refused.Code.Should().Be(SystemMessages.MSG332.Code);
        // OVR-33 amended 11/12/2026: no waiting time in the message
        refused.Message.Should().Be("Bạn đã đăng nhập sai quá nhiều lần. Vui lòng thử lại sau ít phút.");
    }

    [Fact]
    public async Task OVR33_Login_UnknownEmail_IsLimitedTheSameWay()
    {
        // No account uses this address: the answer must not differ from a known address
        for (int attempt = 1; attempt <= 5; attempt++)
        {
            var failed = await SignInAsync("nobody@school.vn", WrongPassword);
            failed.Code.Should().Be(SystemMessages.MSG02.Code);
        }

        var refused = await SignInAsync("nobody@school.vn", WrongPassword);

        refused.Code.Should().Be(SystemMessages.MSG332.Code);
    }

    [Fact]
    public async Task OVR33_Login_TheAddressCountsWhateverItsLetterCaseAndSpaces()
    {
        string[] typedForms = { "Nobody@School.vn", " nobody@school.vn", "NOBODY@SCHOOL.VN ", "nobody@school.vn", "Nobody@school.VN" };
        foreach (var typed in typedForms)
        {
            await SignInAsync(typed, WrongPassword);
        }

        var refused = await SignInAsync("nobody@school.vn", WrongPassword);

        refused.Code.Should().Be(SystemMessages.MSG332.Code);
    }

    [Fact]
    public async Task OVR33_Login_ASuccessfulSignInClearsTheCount()
    {
        var user = CreateUser(BCrypt.Net.BCrypt.HashPassword(CorrectPassword, 4));
        UserRepoMock.Setup(r => r.GetByEmailWithRolesAsync(LimitedEmail, It.IsAny<CancellationToken>())).ReturnsAsync(user);

        for (int attempt = 1; attempt <= 4; attempt++)
        {
            await SignInAsync(LimitedEmail, WrongPassword);
        }
        var success = await SignInAsync(LimitedEmail, CorrectPassword);
        success.Success.Should().BeTrue();

        // Four more failures after the success are below the limit again
        for (int attempt = 1; attempt <= 4; attempt++)
        {
            var failed = await SignInAsync(LimitedEmail, WrongPassword);
            failed.Code.Should().Be(SystemMessages.MSG02.Code);
        }
        var stillAllowed = await SignInAsync(LimitedEmail, CorrectPassword);

        stillAllowed.Success.Should().BeTrue();
    }

    [Fact]
    public async Task OVR33_Login_OneLockedAddressDoesNotLockAnother()
    {
        for (int attempt = 1; attempt <= 5; attempt++)
        {
            await SignInAsync("nobody@school.vn", WrongPassword);
        }

        var other = await SignInAsync("someone.else@school.vn", WrongPassword);

        other.Code.Should().Be(SystemMessages.MSG02.Code);
    }

    // OVR-33 (BR-04): link requests are limited per client address too

    [Fact]
    public async Task OVR33_LinkRequest_OneClientIsLimitedWhateverAddressesItNames()
    {
        SetupUsers();
        _clientIp.Address = "203.0.113.7";

        for (int request = 1; request <= 10; request++)
        {
            var allowed = await _authService.RequestPasswordLinkAsync(new ForgotPasswordRequestDto { Email = $"person{request}@school.vn" });
            allowed.Code.Should().Be(SystemMessages.MSG56.Code, $"request {request} is within the limit");
        }

        var refused = await _authService.RequestPasswordLinkAsync(new ForgotPasswordRequestDto { Email = "person11@school.vn" });

        refused.Success.Should().BeFalse();
        refused.Code.Should().Be(SystemMessages.MSG58.Code);
    }

    [Fact]
    public async Task OVR33_LinkRequest_AnotherClientIsNotLimited()
    {
        SetupUsers();
        _clientIp.Address = "203.0.113.7";
        for (int request = 1; request <= 10; request++)
        {
            await _authService.RequestPasswordLinkAsync(new ForgotPasswordRequestDto { Email = $"person{request}@school.vn" });
        }

        _clientIp.Address = "198.51.100.20";
        var otherClient = await _authService.RequestPasswordLinkAsync(new ForgotPasswordRequestDto { Email = "person11@school.vn" });

        otherClient.Code.Should().Be(SystemMessages.MSG56.Code);
    }
}
