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
using Xunit;

namespace SAWP.UnitTests;

public class StudentServiceTests : TestBase
{
    private readonly StudentService _service;

    public StudentServiceTests()
    {
        _service = new StudentService(UnitOfWorkMock.Object, AuditServiceMock.Object, SchoolClockStub());
        // Every new student gets a guardian (OVR-15); tests that need guardian data set these up again
        SetupRepository(new List<Guardian>());
        SetupRepository(new List<StudentGuardian>());
    }

    #region Method 01: GetStudentProfileAsync (UTCID01 - UTCID06)

    [Fact]
    public async Task UTCID01_GetStudentProfileSuccess_WhenAdminRequests()
    {
        // Arrange
        var student = new Student
        {
            Id = 1,
            StudentCode = "HS001",
            FullName = "Nguyen Van A",
            DateOfBirth = new DateTime(2018, 5, 10),
            Gender = "Nam",
            Status = "Active"
        };
        StudentRepoMock.Setup(r => r.GetStudentWithProfileAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(student);

        // Act
        var result = await _service.GetStudentProfileAsync(1, 10, "OfficeStaff");

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Data.Should().NotBeNull();
        result.Data!.StudentCode.Should().Be("HS001");
        result.Data.FullName.Should().Be("Nguyen Van A");
    }

    [Fact]
    public async Task UTCID02_GetStudentProfileSuccess_WhenParentLinked()
    {
        // Arrange
        var student = new Student
        {
            Id = 1,
            StudentCode = "HS001",
            FullName = "Nguyen Van A",
            DateOfBirth = new DateTime(2018, 5, 10),
            Gender = "Nam",
            Status = "Active",
            StudentGuardians = new List<StudentGuardian>
            {
                new()
                {
                    ManagesInApp = true,
                    Guardian = new Guardian { UserId = 20 }
                }
            }
        };
        StudentRepoMock.Setup(r => r.GetStudentWithProfileAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(student);

        // Act
        var result = await _service.GetStudentProfileAsync(1, 20, "Parent");

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Data!.StudentCode.Should().Be("HS001");
    }

    [Fact]
    public async Task UTCID03_GetStudentProfileSuccess_WhenTeacherHomeroom()
    {
        // Arrange
        var student = new Student
        {
            Id = 1,
            StudentCode = "HS001",
            FullName = "Nguyen Van A",
            Status = "Active",
            ClassAssignments = new List<ClassAssignment>
            {
                new()
                {
                    IsActive = true,
                    Class = new Class
                    {
                        HomeroomTeacher = new StaffProfile { UserId = 30 }
                    }
                }
            }
        };
        StudentRepoMock.Setup(r => r.GetStudentWithProfileAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(student);

        // Act
        var result = await _service.GetStudentProfileAsync(1, 30, "Teacher");

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Data!.FullName.Should().Be("Nguyen Van A");
    }

    [Fact]
    public async Task UTCID04_GetStudentProfileNotFound()
    {
        // Arrange
        StudentRepoMock.Setup(r => r.GetStudentWithProfileAsync(999, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Student?)null);

        // Act
        var result = await _service.GetStudentProfileAsync(999, 10, "OfficeStaff");

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG11.Code);
    }

    [Fact]
    public async Task UTCID05_GetStudentProfileForbidden_WhenParentNotLinked()
    {
        // Arrange
        var student = new Student
        {
            Id = 1,
            StudentCode = "HS001",
            FullName = "Nguyen Van A",
            StudentGuardians = new List<StudentGuardian>
            {
                new() { ManagesInApp = true, Guardian = new Guardian { UserId = 20 } }
            }
        };
        StudentRepoMock.Setup(r => r.GetStudentWithProfileAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(student);

        // Act
        var result = await _service.GetStudentProfileAsync(1, 25, "Parent");

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG10.Code);
    }

    [Fact]
    public async Task OVR12_GetStudentProfile_ContactWhoDoesNotManage_MSG10()
    {
        // The father is a contact of the child (with a Parent account for another child); the mother manages it
        var student = new Student
        {
            Id = 1,
            StudentCode = "HS001",
            FullName = "Nguyen Van A",
            StudentGuardians = new List<StudentGuardian>
            {
                new() { ManagesInApp = true, ContactOrder = 1, Guardian = new Guardian { UserId = 20 } },
                new() { ManagesInApp = false, ContactOrder = 2, Guardian = new Guardian { UserId = 21 } }
            }
        };
        StudentRepoMock.Setup(r => r.GetStudentWithProfileAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(student);

        var contact = await _service.GetStudentProfileAsync(1, 21, "Parent");
        var manager = await _service.GetStudentProfileAsync(1, 20, "Parent");

        contact.Code.Should().Be(SystemMessages.MSG10.Code, "only the managing guardian's account sees the child");
        manager.Success.Should().BeTrue();
    }

    [Fact]
    public async Task UTCID06_GetStudentProfileForbidden_WhenTeacherNotHomeroom()
    {
        // Arrange
        var student = new Student
        {
            Id = 1,
            StudentCode = "HS001",
            FullName = "Nguyen Van A",
            ClassAssignments = new List<ClassAssignment>
            {
                new()
                {
                    IsActive = true,
                    Class = new Class { HomeroomTeacher = new StaffProfile { UserId = 30 } }
                }
            }
        };
        StudentRepoMock.Setup(r => r.GetStudentWithProfileAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(student);

        // Act
        var result = await _service.GetStudentProfileAsync(1, 35, "Teacher");

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG10.Code);
    }

    #endregion

    #region Method 02: GetStudentsPagedAsync (UTCID01 - UTCID04)

    [Fact]
    public async Task UTCID01_GetStudentsPaged_DefaultFilter_ReturnsAll()
    {
        // Arrange
        var students = new List<Student>
        {
            new() { Id = 1, StudentCode = "HS001", FullName = "Nguyen Van A", Status = "Active", CreatedAt = DateTime.UtcNow },
            new() { Id = 2, StudentCode = "HS002", FullName = "Tran Thi B", Status = "Active", CreatedAt = DateTime.UtcNow }
        };
        SetupRepository(students);

        var filter = new StudentFilterDto { PageIndex = 1, PageSize = 10 };

        // Act
        var result = await _service.GetStudentsPagedAsync(filter);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Data!.TotalCount.Should().Be(2);
        result.Data.Items.Should().HaveCount(2);
    }

    [Fact]
    public async Task UTCID02_GetStudentsPaged_WithSearchTerm_FiltersCorrectly()
    {
        // Arrange
        var students = new List<Student>
        {
            new() { Id = 1, StudentCode = "HS001", FullName = "Nguyen Van A", Status = "Active", CreatedAt = DateTime.UtcNow },
            new() { Id = 2, StudentCode = "HS002", FullName = "Tran Thi B", Status = "Active", CreatedAt = DateTime.UtcNow }
        };
        SetupRepository(students);

        var filter = new StudentFilterDto { SearchTerm = "Tran", PageIndex = 1, PageSize = 10 };

        // Act
        var result = await _service.GetStudentsPagedAsync(filter);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Data!.TotalCount.Should().Be(1);
        result.Data.Items.First().FullName.Should().Be("Tran Thi B");
    }

    [Fact]
    public async Task UTCID05_GetStudentsPaged_WithMultipleSpacesInSearchTerm_FiltersCorrectly()
    {
        // Arrange
        var students = new List<Student>
        {
            new() { Id = 1, StudentCode = "HS001", FullName = "Nguyen Van A", Status = "Active", CreatedAt = DateTime.UtcNow },
            new() { Id = 2, StudentCode = "HS002", FullName = "Phan Thu Hương", Status = "Active", CreatedAt = DateTime.UtcNow }
        };
        SetupRepository(students);

        var filter = new StudentFilterDto { SearchTerm = "  Phan   Thu   Hương  ", PageIndex = 1, PageSize = 10 };

        // Act
        var result = await _service.GetStudentsPagedAsync(filter);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Data!.TotalCount.Should().Be(1);
        result.Data.Items.First().FullName.Should().Be("Phan Thu Hương");
    }

    [Fact]
    public async Task UTCID03_GetStudentsPaged_WithClassFilter_FiltersCorrectly()
    {
        // Arrange
        var students = new List<Student>
        {
            new()
            {
                Id = 1,
                StudentCode = "HS001",
                FullName = "Nguyen Van A",
                Status = "Active",
                CreatedAt = DateTime.UtcNow,
                ClassAssignments = new List<ClassAssignment>
                {
                    new() { ClassId = 1, IsActive = true, Class = new Class { Id = 1, Grade = 1, SchoolYearId = 1 } }
                }
            },
            new()
            {
                Id = 2,
                StudentCode = "HS002",
                FullName = "Tran Thi B",
                Status = "Active",
                CreatedAt = DateTime.UtcNow,
                ClassAssignments = new List<ClassAssignment>
                {
                    new() { ClassId = 2, IsActive = true, Class = new Class { Id = 2, Grade = 2, SchoolYearId = 1 } }
                }
            }
        };
        SetupRepository(students);

        var filter = new StudentFilterDto { ClassId = 1, PageIndex = 1, PageSize = 10 };

        // Act
        var result = await _service.GetStudentsPagedAsync(filter);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Data!.TotalCount.Should().Be(1);
        result.Data.Items.First().StudentCode.Should().Be("HS001");
    }

    [Fact]
    public async Task UTCID04_GetStudentsPaged_OutOfRangePage_ReturnsEmptyItems()
    {
        // Arrange
        var students = new List<Student>
        {
            new() { Id = 1, StudentCode = "HS001", FullName = "Nguyen Van A", Status = "Active", CreatedAt = DateTime.UtcNow }
        };
        SetupRepository(students);

        var filter = new StudentFilterDto { PageIndex = 999, PageSize = 10 };

        // Act
        var result = await _service.GetStudentsPagedAsync(filter);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Data!.TotalCount.Should().Be(1);
        result.Data.Items.Should().BeEmpty();
    }

    #endregion

    #region Address and notes lengths: the column lengths, same rule as the import (IMP-S12)

    [Fact]
    public async Task IMPS12_CreateStudent_AddressAndNotesOverColumnLength_RefusedWithEveryError()
    {
        var request = new CreateStudentDto
        {
            InitialGuardian = ValidGuardian(),
            StudentCode = "HS991",
            FullName = "Nguyen Van A",
            DateOfBirth = new DateTime(2018, 1, 1),
            Gender = "Nam",
            ResidentialArea = new string('a', 201),
            SpecialNeedsNotes = new string('b', 251)
        };

        var result = await _service.CreateStudentAsync(request, 10);

        result.Success.Should().BeFalse("the database columns hold 200 and 250 characters");
        result.Code.Should().Be(SystemMessages.MSG01.Code);
        result.Errors.Should().Contain(e => e.Contains("Địa chỉ thường trú") && e.Contains("200"));
        result.Errors.Should().Contain(e => e.Contains("Ghi chú hỗ trợ đặc biệt") && e.Contains("250"));
        StudentRepoMock.Verify(r => r.AddAsync(It.IsAny<Student>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    #endregion

    #region Method 03: CreateStudentAsync (UTCID01 - UTCID05)

    [Fact]
    public async Task UTCID01_CreateStudent_Success_BasicProfile()
    {
        // Arrange
        var request = new CreateStudentDto
        {
            InitialGuardian = ValidGuardian(),
            StudentCode = "HS001",
            FullName = "Nguyen Van A",
            DateOfBirth = new DateTime(2018, 1, 1),
            Gender = "Nam"
        };
        StudentRepoMock.Setup(r => r.ExistsByStudentCodeAsync("HS001", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        StudentRepoMock.Setup(r => r.AddAsync(It.IsAny<Student>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Student s, CancellationToken _) => { s.Id = 1; return s; });
        StudentRepoMock.Setup(r => r.GetStudentWithProfileAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Student { Id = 1, StudentCode = "HS001", FullName = "Nguyen Van A", Status = "Active" });

        // Act
        var result = await _service.CreateStudentAsync(request, 10);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Code.Should().Be(SystemMessages.MSG08.Code);
        result.Data!.StudentCode.Should().Be("HS001");
    }

    [Fact]
    public async Task UTCID02_CreateStudent_Success_WithGuardian_NoClassAssignment()
    {
        // Arrange
        var request = new CreateStudentDto
        {
            StudentCode = "HS002",
            FullName = "Tran Thi B",
            DateOfBirth = new DateTime(2018, 3, 15),
            Gender = "Nữ",
            InitialGuardian = new GuardianInputDto
            {
                Address = "Số 1 Phố Huế, Hà Nội",
                FullName = "Tran Van Bo",
                PhoneNumber = "0901234567",
                Relationship = 1
            }
        };
        StudentRepoMock.Setup(r => r.ExistsByStudentCodeAsync("HS002", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        StudentRepoMock.Setup(r => r.AddAsync(It.IsAny<Student>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Student s, CancellationToken _) => { s.Id = 2; return s; });

        SetupRepository(new List<User>());
        SetupRepository(new List<Role> { new() { Id = 3, Name = UserRoles.Parent.ToString() } });
        SetupRepository(new List<UserRole>());
        SetupRepository(new List<Guardian>());
        SetupRepository(new List<StudentGuardian>());
        var classAssignmentRepo = SetupRepository(new List<ClassAssignment>());

        StudentRepoMock.Setup(r => r.GetStudentWithProfileAsync(2, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Student { Id = 2, StudentCode = "HS002", FullName = "Tran Thi B", Status = "Active" });

        // Act
        var result = await _service.CreateStudentAsync(request, 10);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Code.Should().Be(SystemMessages.MSG08.Code);
        // OVR-18: a new student is never placed in a class by the create form
        classAssignmentRepo.Verify(r => r.AddAsync(It.IsAny<ClassAssignment>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public void OVR18_CreateStudentDto_HasNoClassField()
    {
        // OVR-18: the create request carries no class; placement is done by the class tools.
        var classProperty = typeof(CreateStudentDto).GetProperty("InitialClassId");
        classProperty.Should().BeNull();
    }

    [Fact]
    public async Task UTCID03_CreateStudent_Fail_DuplicateCode()
    {
        // Arrange
        var request = new CreateStudentDto
        {
            InitialGuardian = ValidGuardian(),
            StudentCode = "HS001",
            FullName = "Nguyen Van Duplicate",
            Gender = "Nam",
            DateOfBirth = new DateTime(2019, 1, 1) // the duplicate check runs once the fields are valid
        };
        StudentRepoMock.Setup(r => r.ExistsByStudentCodeAsync("HS001", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        // Act
        var result = await _service.CreateStudentAsync(request, 10);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG12.Code);
    }

    [Fact]
    public async Task UTCID04_CreateStudent_Fail_MissingRequiredFields()
    {
        // Arrange
        var request = new CreateStudentDto
        {
            InitialGuardian = ValidGuardian(),
            StudentCode = "",
            FullName = ""
        };

        // Act
        var result = await _service.CreateStudentAsync(request, 10);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG01.Code);
    }

    [Fact]
    public async Task UTCID14_CreateStudent_Fail_FutureDateOfBirth()
    {
        var request = new CreateStudentDto
        {
            InitialGuardian = ValidGuardian(),
            StudentCode = "HS_FUT",
            FullName = "Nguyen Future",
            DateOfBirth = DateTime.UtcNow.Date.AddDays(10),
            Gender = "Nam"
        };
        StudentRepoMock.Setup(r => r.ExistsByStudentCodeAsync("HS_FUT", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await _service.CreateStudentAsync(request, 10);
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG01.Code);
        result.Errors.Should().Contain(e => e.Contains("tương lai"));
    }

    [Fact]
    public async Task UTCID15_CreateStudent_AgeBelow6_IsAWarningNotSavedUntilAcknowledged()
    {
        var request = new CreateStudentDto
        {
            InitialGuardian = ValidGuardian(),
            StudentCode = "HS_BABY",
            FullName = "Nguyen Baby",
            DateOfBirth = DateTime.UtcNow.Date.AddYears(-3),
            Gender = "Nam"
        };
        StudentRepoMock.Setup(r => r.ExistsByStudentCodeAsync("HS_BABY", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        // OVR-23 (BR-79): the age is a warning (MSG98) that names the age, not an error
        var result = await _service.CreateStudentAsync(request, 10);
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG98.Code);
        result.Errors.Should().ContainSingle().Which.Should().Contain("3 tuổi").And.Contain("6–10 tuổi");
    }

    [Fact]
    public async Task UTCID16_CreateStudent_AgeAbove10_IsAWarningNotSavedUntilAcknowledged()
    {
        var request = new CreateStudentDto
        {
            InitialGuardian = ValidGuardian(),
            StudentCode = "HS_OLD",
            FullName = "Nguyen Old",
            DateOfBirth = DateTime.UtcNow.Date.AddYears(-20),
            Gender = "Nam"
        };
        StudentRepoMock.Setup(r => r.ExistsByStudentCodeAsync("HS_OLD", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        // OVR-23 (BR-79): the age is a warning (MSG98) that names the age, not an error
        var result = await _service.CreateStudentAsync(request, 10);
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG98.Code);
        result.Errors.Should().ContainSingle().Which.Should().Contain("20 tuổi");
    }

    [Fact]
    public async Task UTCID17_CreateStudent_Fail_GuardianPhoneNot10Digits()
    {
        var request = new CreateStudentDto
        {
            StudentCode = "HS_PHONE_9",
            FullName = "Nguyen Test Phone",
            DateOfBirth = DateTime.UtcNow.Date.AddYears(-7),
            Gender = "Nam",
            InitialGuardian = new GuardianInputDto
            {
                Address = "Số 1 Phố Huế, Hà Nội",
                FullName = "Phu Huynh A",
                PhoneNumber = "091234567" // 9 digits
            }
        };
        StudentRepoMock.Setup(r => r.ExistsByStudentCodeAsync("HS_PHONE_9", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await _service.CreateStudentAsync(request, 10);
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG01.Code);
        result.Errors.Should().Contain(e => e.Contains("10 chữ số"));
    }

    [Fact]
    public async Task UTCID18_CreateStudent_Fail_GuardianPhoneNotStartingWithZero()
    {
        var request = new CreateStudentDto
        {
            StudentCode = "HS_PHONE_NZ",
            FullName = "Nguyen Test Phone",
            DateOfBirth = DateTime.UtcNow.Date.AddYears(-7),
            Gender = "Nam",
            InitialGuardian = new GuardianInputDto
            {
                Address = "Số 1 Phố Huế, Hà Nội",
                FullName = "Phu Huynh A",
                PhoneNumber = "1912345678" // 10 digits but starts with 1
            }
        };
        StudentRepoMock.Setup(r => r.ExistsByStudentCodeAsync("HS_PHONE_NZ", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await _service.CreateStudentAsync(request, 10);
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG01.Code);
        result.Errors.Should().Contain(e => e.Contains("10 chữ số"));
    }

    [Fact]
    public async Task UTCID01_UpdateStudent_Success_BasicInfo()
    {
        // Arrange
        var student = new Student
        {
            Id = 1,
            StudentCode = "HS001",
            FullName = "Nguyen Van A Old",
            Gender = "Nam",
            Status = "Active"
        };
        StudentRepoMock.Setup(r => r.GetStudentWithProfileAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(student);

        var request = new UpdateStudentDto
        {
            FullName = "Nguyen Van A New",
            DateOfBirth = new DateTime(2018, 5, 20),
            Gender = "Nam",
            Status = "Active"
        };

        // Act
        var result = await _service.UpdateStudentAsync(1, request, 10);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Code.Should().Be(SystemMessages.MSG08.Code);
        StudentRepoMock.Verify(r => r.UpdateAsync(It.Is<Student>(s => s.FullName == "Nguyen Van A New"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UTCID02_UpdateStudent_Success_ChangeClass()
    {
        // Arrange
        var oldAssignment = new ClassAssignment { Id = 10, ClassId = 1, IsActive = true };
        var student = new Student
        {
            Id = 1,
            StudentCode = "HS001",
            FullName = "Nguyen Van A",
            Gender = "Nam",
            Status = "Active",
            ClassAssignments = new List<ClassAssignment> { oldAssignment }
        };
        StudentRepoMock.Setup(r => r.GetStudentWithProfileAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(student);

        var targetClass = new Class { Id = 2, ClassName = "1B", Capacity = 35 };
        ClassRepoMock.Setup(r => r.GetClassWithDetailsAsync(2, It.IsAny<CancellationToken>()))
            .ReturnsAsync(targetClass);

        var assignmentRepoMock = SetupRepository(new List<ClassAssignment> { oldAssignment });

        var request = new UpdateStudentDto
        {
            FullName = "Nguyen Van A",
            DateOfBirth = new DateTime(2018, 5, 20),
            Gender = "Nam",
            Status = "Active",
            CurrentClassId = 2
        };

        // Act
        var result = await _service.UpdateStudentAsync(1, request, 10);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        oldAssignment.IsActive.Should().BeFalse();
        assignmentRepoMock.Verify(r => r.AddAsync(It.Is<ClassAssignment>(ca => ca.ClassId == 2 && ca.IsActive), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task UTCID03_UpdateStudent_Fail_NotFound()
    {
        // Arrange
        StudentRepoMock.Setup(r => r.GetStudentWithProfileAsync(999, It.IsAny<CancellationToken>()))
            .ReturnsAsync((Student?)null);

        var request = new UpdateStudentDto { FullName = "Ghost", Gender = "Nam", Status = "Active" };

        // Act
        var result = await _service.UpdateStudentAsync(999, request, 10);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG11.Code);
    }

    #endregion

    #region Method 05: CheckDuplicateAsync (UTCID01 - UTCID03)

    [Fact]
    public async Task UTCID01_CheckDuplicate_WhenCodeDoesNotExist_ReturnsNotDuplicate()
    {
        // Arrange
        StudentRepoMock.Setup(r => r.GetByStudentCodeAsync("HS_NEW", It.IsAny<CancellationToken>()))
            .ReturnsAsync((Student?)null);

        // Act
        var result = await _service.CheckDuplicateAsync("HS_NEW");

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Data!.IsDuplicate.Should().BeFalse();
    }

    [Fact]
    public async Task UTCID02_CheckDuplicate_WhenCodeExists_ReturnsDuplicate()
    {
        // Arrange
        var existing = new Student { Id = 1, StudentCode = "HS_EXIST", FullName = "Tran Van Existing" };
        StudentRepoMock.Setup(r => r.GetByStudentCodeAsync("HS_EXIST", It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing);

        // Act
        var result = await _service.CheckDuplicateAsync("HS_EXIST");

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Data!.IsDuplicate.Should().BeTrue();
        result.Data.ExistingStudent.Should().NotBeNull();
        result.Code.Should().Be(SystemMessages.MSG12.Code);
    }

    [Fact]
    public async Task UTCID03_CheckDuplicate_WhenCodeIsEmpty_ReturnsFail()
    {
        // Arrange & Act
        var result = await _service.CheckDuplicateAsync("");

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG01.Code);
    }

    #endregion

    #region Method 06: ResolveDuplicateAsync (UTCID01 - UTCID06)

    [Fact]
    public async Task UTCID01_ResolveDuplicate_ActionRename_Success()
    {
        // Arrange
        var request = new ResolveDuplicateStudentDto
        {
            StudentCode = "HS001",
            Action = "Rename",
            NewStudentCode = "HS001_NEW",
            ProfileData = new CreateStudentDto
            {
                InitialGuardian = ValidGuardian(),
                FullName = "Nguyen Van Renamed",
                DateOfBirth = new DateTime(2018, 1, 1),
                Gender = "Nam"
            }
        };
        StudentRepoMock.Setup(r => r.GetByStudentCodeAsync("HS001", It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Student { Id = 1, StudentCode = "HS001" });
        StudentRepoMock.Setup(r => r.ExistsByStudentCodeAsync("HS001_NEW", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        StudentRepoMock.Setup(r => r.AddAsync(It.IsAny<Student>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Student s, CancellationToken _) => { s.Id = 2; return s; });
        StudentRepoMock.Setup(r => r.GetStudentWithProfileAsync(2, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Student { Id = 2, StudentCode = "HS001_NEW", FullName = "Nguyen Van Renamed", Status = "Active" });

        // Act
        var result = await _service.ResolveDuplicateAsync(request, 10);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Data!.StudentCode.Should().Be("HS001_NEW");
    }

    [Fact]
    public async Task UTCID02_ResolveDuplicate_ActionMerge_Success()
    {
        // Arrange
        var existing = new Student
        {
            Id = 1,
            StudentCode = "HS001",
            FullName = "Tran A",
            Gender = "Nam",
            Status = "Inactive"
        };
        StudentRepoMock.Setup(r => r.GetByStudentCodeAsync("HS001", It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing);
        StudentRepoMock.Setup(r => r.GetStudentWithProfileAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing);

        var request = new ResolveDuplicateStudentDto
        {
            StudentCode = "HS001",
            Action = "Merge",
            ProfileData = new CreateStudentDto
            {
                InitialGuardian = ValidGuardian(),
                FullName = "Tran A Updated",
                Gender = "Nam"
            }
        };

        // Act
        var result = await _service.ResolveDuplicateAsync(request, 10);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        existing.FullName.Should().Be("Tran A Updated");
        existing.Status.Should().Be("Active");
    }

    [Fact]
    public async Task UTCID03_ResolveDuplicate_ActionOverwrite_Success()
    {
        // Arrange
        var existing = new Student
        {
            Id = 1,
            StudentCode = "HS001",
            FullName = "Old Data",
            Gender = "Nam"
        };
        StudentRepoMock.Setup(r => r.GetByStudentCodeAsync("HS001", It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing);
        StudentRepoMock.Setup(r => r.GetStudentWithProfileAsync(1, It.IsAny<CancellationToken>()))
            .ReturnsAsync(existing);

        var request = new ResolveDuplicateStudentDto
        {
            StudentCode = "HS001",
            Action = "Overwrite",
            ProfileData = new CreateStudentDto
            {
                InitialGuardian = ValidGuardian(),
                FullName = "Overwritten Name",
                Gender = "Nữ"
            }
        };

        // Act
        var result = await _service.ResolveDuplicateAsync(request, 10);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        existing.FullName.Should().Be("Overwritten Name");
        existing.Gender.Should().Be("Nữ");
    }

    [Fact]
    public async Task UTCID04_ResolveDuplicate_ActionRename_MissingNewCode_Fails()
    {
        // Arrange
        var request = new ResolveDuplicateStudentDto
        {
            StudentCode = "HS001",
            Action = "Rename",
            NewStudentCode = ""
        };

        // Act
        var result = await _service.ResolveDuplicateAsync(request, 10);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG01.Code);
    }

    [Fact]
    public async Task UTCID05_ResolveDuplicate_ActionRename_NewCodeExists_Fails()
    {
        // Arrange
        var request = new ResolveDuplicateStudentDto
        {
            StudentCode = "HS001",
            Action = "Rename",
            NewStudentCode = "HS002"
        };
        StudentRepoMock.Setup(r => r.ExistsByStudentCodeAsync("HS002", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(true);

        // Act
        var result = await _service.ResolveDuplicateAsync(request, 10);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG12.Code);
    }

    [Fact]
    public async Task UTCID06_ResolveDuplicate_MissingOriginalStudentCode_Fails()
    {
        // Arrange
        var request = new ResolveDuplicateStudentDto
        {
            StudentCode = "",
            Action = "Merge"
        };

        // Act
        var result = await _service.ResolveDuplicateAsync(request, 10);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG01.Code);
    }

    #endregion

    #region Method 07: ActivateStudentAsync (UTCID01 - UTCID02)

    [Fact]
    public async Task UTCID01_ActivateStudent_Success()
    {
        // Arrange
        var student = new Student
        {
            Id = 1,
            StudentCode = "HS001",
            Status = "Draft"
        };
        SetupRepository(new List<Student> { student });

        // Act
        var result = await _service.ActivateStudentAsync(1, 10);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Data.Should().BeTrue();
        student.Status.Should().Be("Active");
    }

    [Fact]
    public async Task UTCID02_ActivateStudent_NotFound_Fails()
    {
        // Arrange
        SetupRepository(new List<Student>());

        // Act
        var result = await _service.ActivateStudentAsync(999, 10);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG11.Code);
    }

    #endregion

    #region Method 08: guardian records without accounts (SSAWP-151, BR-64) (UTCID01 - UTCID02)

    [Fact]
    public async Task UTCID01_GetStudentProfile_GuardianDetailsComeFromGuardianRecord()
    {
        // Arrange: one guardian record without an account, one linked to an account whose own details differ
        var student = new Student
        {
            Id = 1,
            StudentCode = "HS001",
            FullName = "Nguyen Van A",
            Status = "Active",
            StudentGuardians = new List<StudentGuardian>
            {
                new()
                {
                    ManagesInApp = true,
                    GuardianId = 5,
                    IsPrimaryContact = true,
                    Relationship = RelationshipTypes.Mother,
                    Guardian = new Guardian { Id = 5, UserId = null, FullName = "Tran Thi Me", PhoneNumber = "0901111111", Email = "me@example.com" }
                },
                new()
                {
                    ManagesInApp = true,
                    GuardianId = 6,
                    Relationship = RelationshipTypes.Father,
                    Guardian = new Guardian
                    {
                        Id = 6, UserId = 20, FullName = "Nguyen Van Bo", PhoneNumber = "0902222222", Email = "bo@example.com",
                        User = new User { Id = 20, FullName = "Account Name", PhoneNumber = "0999999999", Email = "login@example.com" }
                    }
                }
            }
        };
        StudentRepoMock.Setup(r => r.GetStudentWithProfileAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(student);

        // Act
        var result = await _service.GetStudentProfileAsync(1, 10, "OfficeStaff");

        // Assert
        result.Success.Should().BeTrue();
        result.Data!.PrimaryGuardianName.Should().Be("Tran Thi Me");
        result.Data.PrimaryGuardianPhone.Should().Be("0901111111");
        var mother = result.Data.Guardians.Single(g => g.GuardianId == 5);
        mother.UserId.Should().BeNull();
        mother.FullName.Should().Be("Tran Thi Me");
        mother.Email.Should().Be("me@example.com");
        var father = result.Data.Guardians.Single(g => g.GuardianId == 6);
        father.UserId.Should().Be(20);
        father.FullName.Should().Be("Nguyen Van Bo");
        father.PhoneNumber.Should().Be("0902222222");
        father.Email.Should().Be("bo@example.com");
    }

    [Fact]
    public async Task UTCID02_CreateStudent_NewGuardian_CreatesRecordWithoutAccount()
    {
        // Arrange
        var request = new CreateStudentDto
        {
            StudentCode = "HS002",
            FullName = "Tran Thi B",
            DateOfBirth = new DateTime(2018, 3, 15),
            Gender = "Nữ",
            InitialGuardian = new GuardianInputDto { Address = "Số 1 Phố Huế, Hà Nội", FullName = "Tran Van Bo", PhoneNumber = "0901234567", Relationship = 1 }
        };
        StudentRepoMock.Setup(r => r.ExistsByStudentCodeAsync("HS002", null, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        StudentRepoMock.Setup(r => r.AddAsync(It.IsAny<Student>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Student s, CancellationToken _) => { s.Id = 2; return s; });
        var users = new List<User>();
        var guardians = new List<Guardian>();
        SetupRepository(users);
        SetupRepository(new List<Role> { new() { Id = 3, Name = UserRoles.Parent.ToString() } });
        SetupRepository(new List<UserRole>());
        SetupRepository(guardians);
        SetupRepository(new List<StudentGuardian>());
        StudentRepoMock.Setup(r => r.GetStudentWithProfileAsync(2, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Student { Id = 2, StudentCode = "HS002", FullName = "Tran Thi B", Status = "Active" });

        // Act
        var result = await _service.CreateStudentAsync(request, 10);

        // Assert
        result.Success.Should().BeTrue();
        var guardian = guardians.Should().ContainSingle().Subject;
        guardian.FullName.Should().Be("Tran Van Bo");
        guardian.PhoneNumber.Should().Be("0901234567");
        guardian.Email.Should().BeNull();
        guardian.UserId.Should().BeNull();
        users.Should().BeEmpty("a guardian record never creates a user account (SSAWP-152, BR-66)");
    }

    #endregion

    #region Method 09: guardian records and UC-11 (SSAWP-152, UC-10 A3, BR-13, BR-66) (UTCID01 - UTCID09)

    /// <summary>A guardian with every field OVR-15 requires (name, relationship, address, phone).</summary>
    private static GuardianInputDto ValidGuardian() => new()
    {
        FullName = "Nguyen Van Bo",
        PhoneNumber = "0901234567",
        Address = "Số 1 Phố Huế, Hà Nội",
        Relationship = 1
    };

    private (List<Guardian> Guardians, List<StudentGuardian> Links, Student Student) SetupStudentWithGuardians(string status = "Active")
    {
        var student = new Student { Id = 1, StudentCode = "HS001", FullName = "Nguyen Van A", Status = status };
        var mother = new Guardian { Id = 5, FullName = "Tran Thi Me", Email = "me@example.com" };
        var father = new Guardian { Id = 6, FullName = "Nguyen Van Bo", PhoneNumber = "0902222222" };
        var other = new Guardian { Id = 7, FullName = "Le Van Chu", Email = "chu@example.com" };
        var guardians = new List<Guardian> { mother, father, other };
        var links = new List<StudentGuardian>
        {
            new() { ManagesInApp = true, StudentId = 1, GuardianId = 5, Guardian = mother, Relationship = RelationshipTypes.Mother, IsPrimaryContact = true },
            new() { ManagesInApp = true, StudentId = 1, GuardianId = 6, Guardian = father, Relationship = RelationshipTypes.Father, IsPrimaryContact = false }
        };
        student.StudentGuardians = links;
        SetupRepository(new List<Student> { student });
        SetupRepository(guardians);
        SetupRepository(links);
        // Like the database reload: each link comes back with its guardian record
        StudentRepoMock.Setup(r => r.GetStudentWithProfileAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(() =>
        {
            foreach (var link in links.Where(l => l.Guardian == null))
            {
                link.Guardian = guardians.First(g => g.Id == link.GuardianId);
            }
            return student;
        });
        return (guardians, links, student);
    }

    [Fact]
    public async Task UTCID01_LinkGuardian_WhenStudentAlreadyHasGuardian_ReturnsMSG01()
    {
        var (_, links, _) = SetupStudentWithGuardians();

        var result = await _service.LinkGuardianAsync(1, new LinkGuardianRequestDto { GuardianId = 7, Relationship = 3 }, 10);

        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG01.Code);
        links.Should().HaveCount(2);
    }

    [Fact]
    public async Task UTCID02_LinkGuardian_NewGuardianWithKnownEmail_ReusesRecord_NoAccount()
    {
        var (guardians, links, student) = SetupStudentWithGuardians();
        links.Clear();
        student.StudentGuardians.Clear();
        var users = new List<User>();
        SetupRepository(users);

        var result = await _service.LinkGuardianAsync(1, new LinkGuardianRequestDto
        {
            NewGuardian = new GuardianInputDto { Address = "Số 1 Phố Huế, Hà Nội", FullName = "Le Van Chu", Email = "CHU@example.com", PhoneNumber = "0999999999" },
            Relationship = 3
        }, 10);

        result.Success.Should().BeTrue();
        guardians.Should().HaveCount(3, "the record with the same email is reused");
        links.Should().ContainSingle(l => l.GuardianId == 7 && l.IsPrimaryContact);
        guardians.Single(g => g.Id == 7).PhoneNumber.Should().Be("0999999999", "only an empty field is filled");
        users.Should().BeEmpty();
        AuditServiceMock.Verify(a => a.LogActionAsync(10, AuditActions.StudentGuardianLink, It.IsAny<string>(), "1:7",
            It.IsAny<object?>(), It.IsAny<object?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()), Times.Once);
    }

    /// <summary>A new guardian in a form whose email is on the record "Le Van Chu" (id 7).</summary>
    private static GuardianInputDto GuardianWithKnownEmail(string fullName) => new()
    {
        FullName = fullName, Email = "chu@example.com", PhoneNumber = "0999999999", Address = "Số 1 Phố Huế, Hà Nội", Relationship = 3
    };

    private static void ShouldBeRefusedWithTheStoredName(ApiResponse<StudentProfileDto> result)
    {
        result.Success.Should().BeFalse();
        result.Errors.Should().ContainSingle().Which.Should().Contain("\"Le Van Chu\"").And.NotContain("{");
    }

    [Fact]
    public async Task OVR67_CreateStudent_GuardianEmailOfARecordWithAnotherName_RefusedAndNothingSaved()
    {
        var (guardians, links, _) = SetupStudentWithGuardians();
        var linkCount = links.Count;

        var result = await _service.CreateStudentAsync(new CreateStudentDto
        {
            StudentCode = "HS067", FullName = "Nguyen Van Moi", Gender = "Nam", DateOfBirth = new DateTime(DateTime.UtcNow.Year - 7, 5, 15),
            InitialGuardian = GuardianWithKnownEmail("Tran Thi Hoa")
        }, 10);

        ShouldBeRefusedWithTheStoredName(result);
        guardians.Single(g => g.Id == 7).PhoneNumber.Should().BeNull("the other family's record is not touched");
        links.Should().HaveCount(linkCount);
        StudentRepoMock.Verify(r => r.AddAsync(It.IsAny<Student>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task OVR67_LinkGuardian_SameNameWithAnotherPhoneAndAddress_RefusedWithOneErrorPerField()
    {
        // Two parents with the same name, and the email of the other one copied by mistake
        var (guardians, links, _) = SetupStudentWithGuardians();
        links.Clear();
        var stored = guardians.Single(g => g.Id == 7);
        stored.PhoneNumber = "0911111111";
        stored.Address = "12 Phố Huế, Hà Nội";

        var result = await _service.LinkGuardianAsync(1, new LinkGuardianRequestDto
        {
            NewGuardian = GuardianWithKnownEmail("Le Van Chu"), Relationship = 3
        }, 10);

        result.Success.Should().BeFalse();
        result.Errors.Should().HaveCount(2);
        result.Errors![0].Should().StartWith("Số điện thoại khác với hồ sơ đã có").And.Contain("0911111111").And.NotContain("{");
        result.Errors[1].Should().StartWith("Địa chỉ phụ huynh khác với hồ sơ đã có").And.Contain("12 Phố Huế, Hà Nội");
        links.Should().BeEmpty();
        stored.PhoneNumber.Should().Be("0911111111");
    }

    [Fact]
    public async Task OVR67_LinkGuardian_EmailOfARecordWithAnotherName_Refused()
    {
        var (guardians, links, _) = SetupStudentWithGuardians();
        links.Clear();

        var result = await _service.LinkGuardianAsync(1, new LinkGuardianRequestDto
        {
            NewGuardian = GuardianWithKnownEmail("Tran Thi Hoa"), Relationship = 3
        }, 10);

        ShouldBeRefusedWithTheStoredName(result);
        guardians.Should().HaveCount(3);
        links.Should().BeEmpty();
    }

    [Fact]
    public async Task OVR67_ResolveDuplicate_GuardianEmailOfARecordWithAnotherName_Refused()
    {
        SetupStudentWithGuardians();
        var existing = new Student { Id = 1, StudentCode = "HS001", FullName = "Nguyen Van A", Status = "Active" };
        StudentRepoMock.Setup(r => r.GetByStudentCodeAsync("HS001", It.IsAny<CancellationToken>())).ReturnsAsync(existing);

        var result = await _service.ResolveDuplicateAsync(new ResolveDuplicateStudentDto
        {
            StudentCode = "HS001", Action = "Merge",
            ProfileData = new CreateStudentDto { FullName = "Nguyen Van Khac", Gender = "Nam", InitialGuardian = GuardianWithKnownEmail("Tran Thi Hoa") }
        }, 10);

        ShouldBeRefusedWithTheStoredName(result);
        existing.FullName.Should().Be("Nguyen Van A");
    }

    [Theory]
    [InlineData("Le Van Chu", "LE VAN CHU ", true)]
    [InlineData("Lê Văn Chữ", "Lê Văn Chữ", true)]
    [InlineData("Nguyễn Thị Lan", "Nguyễn Thị Loan", false)]
    [InlineData("Nguyễn Thị Lan", "Nguyễn Thi Lan", false)]
    public void OVR67_IsSameText_IgnoresOnlyCaseOuterSpacesAndUnicodeForm(string stored, string typed, bool expected)
    {
        GuardianDifferences.IsSameText(stored, typed).Should().Be(expected);
        // The same name with its accent marks stored as separate characters
        GuardianDifferences.IsSameText(stored, typed.Normalize(System.Text.NormalizationForm.FormD)).Should().Be(expected);
    }

    [Fact]
    public async Task UTCID03_LinkGuardian_SamePhoneOnly_CreatesNewRecord()
    {
        var (guardians, links, student) = SetupStudentWithGuardians();
        links.Clear();
        student.StudentGuardians.Clear();

        var result = await _service.LinkGuardianAsync(1, new LinkGuardianRequestDto
        {
            NewGuardian = new GuardianInputDto { Address = "Số 1 Phố Huế, Hà Nội", FullName = "Nguoi Khac", PhoneNumber = "0902222222" },
            Relationship = 3
        });

        result.Success.Should().BeTrue();
        guardians.Should().HaveCount(4, "a phone number never matches a record (BR-66)");
    }

    [Fact]
    public async Task UTCID04_LinkGuardian_AlreadyLinked_ReturnsMSG01()
    {
        SetupStudentWithGuardians();

        var result = await _service.LinkGuardianAsync(1, new LinkGuardianRequestDto { GuardianId = 6, Relationship = 1 });

        result.Code.Should().Be(SystemMessages.MSG01.Code);
    }

    [Fact]
    public async Task UTCID05_LinkGuardian_EmailSharedByTwoRecords_ReturnsMSG112()
    {
        var (guardians, _, _) = SetupStudentWithGuardians();
        guardians.Add(new Guardian { Id = 8, FullName = "Le Van Chu Hai", Email = "CHU@example.com" });

        var result = await _service.LinkGuardianAsync(1, new LinkGuardianRequestDto
        {
            NewGuardian = new GuardianInputDto { Address = "Số 1 Phố Huế, Hà Nội", FullName = "Phu Huynh X", Email = "chu@example.com" },
            Relationship = 3
        });

        result.Code.Should().Be(SystemMessages.MSG01.Code);
        result.Errors.Should().Contain(SystemMessages.MSG112.Content);
        guardians.Should().HaveCount(4, "no record is created when the match is ambiguous");
    }

    [Fact]
    public async Task UTCID06_UnlinkGuardian_PrimaryOfActiveStudent_ReturnsMSG01()
    {
        var (_, links, _) = SetupStudentWithGuardians();

        var result = await _service.UnlinkGuardianAsync(1, 5);

        result.Code.Should().Be(SystemMessages.MSG01.Code);
        links.Should().HaveCount(2);
    }

    [Fact]
    public async Task UTCID07_UnlinkGuardian_NonPrimary_RemovesLinkButKeepsRecord()
    {
        var (guardians, links, _) = SetupStudentWithGuardians();

        var result = await _service.UnlinkGuardianAsync(1, 6, 10);

        result.Code.Should().Be(SystemMessages.MSG08.Code);
        links.Should().NotContain(l => l.GuardianId == 6);
        guardians.Should().Contain(g => g.Id == 6);
    }

    [Fact]
    public async Task UTCID08_UpdateGuardianLink_MakePrimary_MovesPrimaryFromOtherGuardian()
    {
        var (_, links, _) = SetupStudentWithGuardians();

        var result = await _service.UpdateGuardianLinkAsync(1, 6, new UpdateGuardianLinkRequestDto { Relationship = 1, IsPrimaryContact = true });

        result.Success.Should().BeTrue();
        links.Single(l => l.GuardianId == 6).IsPrimaryContact.Should().BeTrue();
        links.Single(l => l.GuardianId == 5).IsPrimaryContact.Should().BeFalse();
    }

    [Fact]
    public async Task UTCID09_UpdateGuardianLink_RemovePrimaryFlagOfOnlyPrimary_ReturnsMSG01()
    {
        var (_, links, _) = SetupStudentWithGuardians();

        var result = await _service.UpdateGuardianLinkAsync(1, 5, new UpdateGuardianLinkRequestDto { Relationship = 2, IsPrimaryContact = false });

        result.Code.Should().Be(SystemMessages.MSG01.Code);
        links.Single(l => l.GuardianId == 5).IsPrimaryContact.Should().BeTrue();
    }

    [Fact]
    public async Task SC07_CreateStudent_NameWithDigits_FailsWithMSG01()
    {
        var result = await _service.CreateStudentAsync(new CreateStudentDto
        {
            InitialGuardian = ValidGuardian(),
            StudentCode = "TEST-N25-G1",
            FullName = "Nguyen 123",
            DateOfBirth = new DateTime(2019, 5, 1),
            Gender = "Nam"
        });

        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG01.Code);
    }

    [Fact]
    public async Task SC07_CreateStudent_GuardianNameWithDigits_FailsWithMSG01()
    {
        StudentRepoMock.Setup(r => r.ExistsByStudentCodeAsync("TEST-N25-G2", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);

        var result = await _service.CreateStudentAsync(new CreateStudentDto
        {
            StudentCode = "TEST-N25-G2",
            FullName = "Nguyen Van An",
            DateOfBirth = new DateTime(2019, 5, 1),
            Gender = "Nam",
            InitialGuardian = new GuardianInputDto { Address = "Số 1 Phố Huế, Hà Nội", FullName = "Nguyen 123", PhoneNumber = "0912345678", Relationship = 1 }
        });

        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG01.Code);
    }

    [Fact]
    public async Task SC09_UpdateStudent_AgeMismatchWithCurrentClass_IsAWarningToAcknowledge()
    {
        var grade1Class = new Class { Id = 1, ClassName = "1A", Grade = 1, SchoolYear = new SchoolYear { StartDate = new DateTime(2026, 9, 1) } };
        var student = new Student
        {
            Id = 10,
            StudentCode = "HS010",
            FullName = "Em A",
            DateOfBirth = new DateTime(2020, 5, 1),
            Gender = "Nam",
            Status = "Active",
            ClassAssignments = new List<ClassAssignment> { new() { Id = 1, ClassId = 1, Class = grade1Class, IsActive = true } }
        };
        StudentRepoMock.Setup(r => r.GetStudentWithProfileAsync(10, It.IsAny<CancellationToken>()))
            .ReturnsAsync(student);

        // Attempt to change DOB so student is 14 years old while in Grade 1 (without passing CurrentClassId)
        var result = await _service.UpdateStudentAsync(10, new UpdateStudentDto
        {
            FullName = "Em A",
            DateOfBirth = new DateTime(2012, 5, 1),
            Gender = "Nam",
            Status = "Active"
        });

        // OVR-23 (BR-79): 14 in Grade 1 (standard age 6) is older by 8 years: a warning (MSG99), saved only when acknowledged
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG99.Code);
        result.Errors.Should().ContainSingle().Which.Should().Contain("Khối 1 8 tuổi");
    }

    [Fact]
    public async Task BUG_STU_01_CreateStudent_EmptyDob_And_1CharName_Fail()
    {
        var emptyDobResult = await _service.CreateStudentAsync(new CreateStudentDto
        {
            InitialGuardian = ValidGuardian(),
            StudentCode = "HS_NO_DOB",
            FullName = "Nguyen Van An",
            Gender = "Nam"
        });
        emptyDobResult.Success.Should().BeFalse();
        emptyDobResult.Code.Should().Be(SystemMessages.MSG01.Code);

        var shortNameResult = await _service.CreateStudentAsync(new CreateStudentDto
        {
            InitialGuardian = ValidGuardian(),
            StudentCode = "HS_SHORT",
            FullName = "A",
            DateOfBirth = new DateTime(2019, 1, 1),
            Gender = "Nam"
        });
        shortNameResult.Success.Should().BeFalse();
        shortNameResult.Code.Should().Be(SystemMessages.MSG01.Code);
    }

    [Fact]
    public async Task BUG_STU_01_CreateStudent_OverAge_IsSavedOnlyAfterTheAgeWarningIsAcknowledged()
    {
        StudentRepoMock.Setup(r => r.ExistsByStudentCodeAsync("HS_OVER60", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        StudentRepoMock.Setup(r => r.AddAsync(It.IsAny<Student>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Student s, CancellationToken _) => { s.Id = 99; return s; });
        StudentRepoMock.Setup(r => r.GetStudentWithProfileAsync(99, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Student { Id = 99, StudentCode = "HS_OVER60", FullName = "Nguyen Van Lon", Status = "Active" });

        var blocked = await _service.CreateStudentAsync(new CreateStudentDto
        {
            InitialGuardian = ValidGuardian(),
            StudentCode = "HS_OVER60",
            FullName = "Nguyen Van Lon",
            DateOfBirth = DateTime.UtcNow.Date.AddYears(-60),
            Gender = "Nam",
            AgeWarningAcknowledged = false
        });
        // OVR-23 (BR-79): the age is a warning (MSG98), not an error; nothing is saved until it is acknowledged
        blocked.Success.Should().BeFalse();
        blocked.Code.Should().Be(SystemMessages.MSG98.Code);

        var allowed = await _service.CreateStudentAsync(new CreateStudentDto
        {
            InitialGuardian = ValidGuardian(),
            StudentCode = "HS_OVER60",
            FullName = "Nguyen Van Lon",
            DateOfBirth = DateTime.UtcNow.Date.AddYears(-60),
            Gender = "Nam",
            AgeWarningAcknowledged = true
        }, 10);
        allowed.Success.Should().BeTrue();
    }

    [Fact]
    public async Task BUG_STU_03_ResolveDuplicate_ValidatesName()
    {
        var existing = new Student { Id = 1, StudentCode = "HS001", FullName = "Old Name", DateOfBirth = new DateTime(2019, 1, 1), Gender = "Nam", Status = "Active" };
        StudentRepoMock.Setup(r => r.GetByStudentCodeAsync("HS001", It.IsAny<CancellationToken>())).ReturnsAsync(existing);

        var badName = await _service.ResolveDuplicateAsync(new ResolveDuplicateStudentDto
        {
            StudentCode = "HS001",
            Action = "Overwrite",
            ProfileData = new CreateStudentDto { InitialGuardian = ValidGuardian(), FullName = "123Invalid", Gender = "Nam" }
        });
        badName.Success.Should().BeFalse();
    }

    [Fact]
    public async Task BUG_STU_04_GuardianInvalidPhoneFails_And_UpdateGuardianContactWorks()
    {
        var (guardians, _, _) = SetupStudentWithGuardians();

        var badPhone = await _service.LinkGuardianAsync(1, new LinkGuardianRequestDto
        {
            NewGuardian = new GuardianInputDto { Address = "Số 1 Phố Huế, Hà Nội", FullName = "Le Van B", PhoneNumber = "12345" },
            Relationship = 3
        });
        badPhone.Success.Should().BeFalse();
        badPhone.Code.Should().Be(SystemMessages.MSG01.Code);

        var updated = await _service.UpdateGuardianContactAsync(6, new UpdateGuardianContactDto
        { Address = "Số 1 Phố Huế, Hà Nội",
            FullName = "Nguyen Van Chu Updated",
            PhoneNumber = "0912345678",
            Email = "chu.new@example.com"
        }, 10);

        updated.Success.Should().BeTrue();
        guardians.Single(g => g.Id == 6).PhoneNumber.Should().Be("0912345678");
    }

    [Theory]
    [InlineData("0987654321", "0987654321")]
    [InlineData("", null)]
    public async Task UC11_UpdateGuardianContact_GuardianWithAccount_CopiesNameAndPhoneToTheAccount(string newPhone, string? expectedPhone)
    {
        var (guardians, _, _) = SetupStudentWithGuardians();
        var guardian = guardians.Single(g => g.Id == 6);
        guardian.UserId = 50;
        guardian.Email = "chu@example.com";
        var account = new User { Id = 50, FullName = "Nguyen Van Chu", PhoneNumber = "0911111111", Email = "chu@example.com" };
        UserRepoMock.Setup(r => r.GetByIdAsync(50, It.IsAny<CancellationToken>())).ReturnsAsync(account);

        var result = await _service.UpdateGuardianContactAsync(6, new UpdateGuardianContactDto
        {
            FullName = "Nguyen Van Chuong", Address = "Số 1 Phố Huế, Hà Nội", PhoneNumber = newPhone
        }, 10);

        result.Success.Should().BeTrue();
        account.FullName.Should().Be("Nguyen Van Chuong");
        account.PhoneNumber.Should().Be(expectedPhone);
        account.Email.Should().Be("chu@example.com");
    }

    [Fact]
    public async Task GAP_02_GetStudentHistory_RespectsScopeAndAggregatesData()
    {
        var student = new Student
        {
            Id = 70,
            StudentCode = "HS070",
            FullName = "Pham Gia Huy",
            Status = "Active",
            ClassAssignments = new List<ClassAssignment>
            {
                new() { Id = 1, ClassId = 1, AcademicYear = "2026-2027", IsActive = true, Class = new Class { Id = 1, ClassName = "1A", Grade = 1, HomeroomTeacher = new StaffProfile { UserId = 200 } } }
            },
            StudentGuardians = new List<StudentGuardian>
            {
                new() { ManagesInApp = true, Guardian = new Guardian { Id = 9, UserId = 300, FullName = "Pham Van Cha" } }
            }
        };
        StudentRepoMock.Setup(r => r.GetStudentWithProfileAsync(70, It.IsAny<CancellationToken>())).ReturnsAsync(student);
        SetupRepository(new List<AttendanceRecord> { new() { StudentId = 70, ClassId = 1, Date = DateTime.UtcNow.Date, Status = AttendanceStatus.Present } });
        SetupRepository(new List<AdministrativeRequest>());
        SetupRepository(new List<LunchRegistration> { new() { StudentId = 70, Date = DateTime.UtcNow.Date, IsActive = true } });
        SetupRepository(new List<AuditLog> { new() { EntityName = nameof(Student), EntityId = "70", Action = AuditActions.StudentCreate, Timestamp = DateTime.UtcNow } });

        var deniedAdmin = await _service.GetStudentHistoryAsync(70, 1, UserRoles.Admin.ToString());
        deniedAdmin.Success.Should().BeFalse();
        deniedAdmin.Code.Should().Be(SystemMessages.MSG10.Code);

        var deniedOtherTeacher = await _service.GetStudentHistoryAsync(70, 999, UserRoles.Teacher.ToString());
        deniedOtherTeacher.Success.Should().BeFalse();

        var okParent = await _service.GetStudentHistoryAsync(70, 300, UserRoles.Parent.ToString());
        okParent.Success.Should().BeTrue();
        okParent.Data!.AttendanceSummary.PresentCount.Should().Be(1);
        okParent.Data.AuditLogs.Should().BeEmpty();

        var okOffice = await _service.GetStudentHistoryAsync(70, 10, UserRoles.OfficeStaff.ToString());
        okOffice.Success.Should().BeTrue();
        okOffice.Data!.AuditLogs.Should().HaveCount(1);
    }

    #endregion

    #region Guardian contact checks in the forms

    [Fact]
    public async Task OVR15_CreateStudent_WithoutGuardian_ReportsEveryMissingPart_NothingSaved()
    {
        StudentRepoMock.Setup(r => r.ExistsByStudentCodeAsync("HS_NOG", null, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var result = await _service.CreateStudentAsync(new CreateStudentDto
        {
            StudentCode = "HS_NOG", FullName = "Nguyen Van An", DateOfBirth = new DateTime(2019, 5, 1), Gender = "Nam"
        }, 10);

        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG01.Code);
        result.Errors.Should().BeEquivalentTo(
            StudentValidationHelper.GuardianNameMissing,
            StudentValidationHelper.GuardianAddressMissing,
            StudentValidationHelper.GuardianContactMissing);
        StudentRepoMock.Verify(r => r.AddAsync(It.IsAny<Student>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData("0901234567", null)]
    [InlineData(null, "bo@example.com")]
    public async Task OVR15_CreateStudent_PhoneOrEmailIsEnough(string? phone, string? email)
    {
        StudentRepoMock.Setup(r => r.ExistsByStudentCodeAsync("HS_ONE", null, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        StudentRepoMock.Setup(r => r.AddAsync(It.IsAny<Student>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Student st, CancellationToken _) => { st.Id = 5; return st; });
        StudentRepoMock.Setup(r => r.GetStudentWithProfileAsync(5, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new Student { Id = 5, StudentCode = "HS_ONE", FullName = "Nguyen Van An", Status = "Active" });
        var guardians = new List<Guardian>();
        SetupRepository(guardians);

        var result = await _service.CreateStudentAsync(new CreateStudentDto
        {
            StudentCode = "HS_ONE", FullName = "Nguyen Van An", DateOfBirth = new DateTime(2019, 5, 1), Gender = "Nam",
            InitialGuardian = new GuardianInputDto
            {
                FullName = "Nguyen Van Bo", PhoneNumber = phone, Email = email, Address = "Số 1 Phố Huế, Hà Nội", Relationship = 1
            }
        }, 10);

        result.Success.Should().BeTrue(string.Join("; ", result.Errors ?? new List<string>()));
    }

    [Fact]
    public async Task OVR15_CreateStudent_UnknownRelationship_Refused()
    {
        var guardian = ValidGuardian();
        guardian.Relationship = 9;

        var result = await _service.CreateStudentAsync(new CreateStudentDto
        {
            StudentCode = "HS_REL", FullName = "Nguyen Van An", DateOfBirth = new DateTime(2019, 5, 1), Gender = "Nam",
            InitialGuardian = guardian
        }, 10);

        result.Success.Should().BeFalse();
        result.Errors.Should().Contain("Quan hệ với học sinh không hợp lệ.");
    }

    [Fact]
    public async Task OVR15_UpdateGuardianContact_CannotRemoveAddressOrLastContact()
    {
        var (guardians, _, _) = SetupStudentWithGuardians();

        var result = await _service.UpdateGuardianContactAsync(6, new UpdateGuardianContactDto { FullName = "Nguyen Van Bo" }, 10);

        result.Success.Should().BeFalse();
        result.Errors.Should().BeEquivalentTo(
            StudentValidationHelper.GuardianAddressMissing,
            StudentValidationHelper.GuardianContactMissing);
    }

    [Fact]
    public async Task Rule_UpdateGuardianContact_NameTrimmedOnly_DuplicateRefused()
    {
        var (guardians, _, _) = SetupStudentWithGuardians();

        var dup = await _service.UpdateGuardianContactAsync(6, new UpdateGuardianContactDto { Address = "Số 1 Phố Huế, Hà Nội", FullName = "Nguyen Van Bo", Email = "me@example.com" }, 10);
        dup.Success.Should().BeFalse();
        dup.Errors.Should().ContainSingle().Which.Should().Contain("hồ sơ người giám hộ khác");

        var ok = await _service.UpdateGuardianContactAsync(6, new UpdateGuardianContactDto { Address = "Số 1 Phố Huế, Hà Nội", PhoneNumber = "0901234567", FullName = "  Nguyen Van Bo " }, 10);
        ok.Success.Should().BeTrue();
        guardians.Single(g => g.Id == 6).FullName.Should().Be("Nguyen Van Bo", "trimmed only");
    }

    [Fact]
    public async Task Rule_UpdateGuardianContact_ReportsEveryFieldError()
    {
        SetupStudentWithGuardians();

        var result = await _service.UpdateGuardianContactAsync(6, new UpdateGuardianContactDto
        {
            FullName = "Nguyen  Van Bo", PhoneNumber = "12345", Email = "x", Address = new string('a', 251)
        }, 10);

        result.Code.Should().Be(SystemMessages.MSG01.Code);
        result.Errors.Should().HaveCount(4);
        result.Errors.Should().Contain(SystemMessages.MSG122.Content).And.Contain(SystemMessages.MSG123.Content);
    }

    [Fact]
    public async Task Rule_UpdateGuardianContact_InvalidFields_UseMSG122_MSG123()
    {
        SetupStudentWithGuardians();

        (await _service.UpdateGuardianContactAsync(6, new UpdateGuardianContactDto { Address = "Số 1 Phố Huế, Hà Nội", FullName = "Nguyen Van Bo", PhoneNumber = "12345" }, 10))
            .Code.Should().Be(SystemMessages.MSG122.Code);
        (await _service.UpdateGuardianContactAsync(6, new UpdateGuardianContactDto { Address = "Số 1 Phố Huế, Hà Nội", FullName = "Nguyen Van Bo", Email = "not-an-email" }, 10))
            .Code.Should().Be(SystemMessages.MSG123.Code);
    }

    [Fact]
    public async Task Rule_UpdateGuardianContact_OccupationOrAddressTooLong_MessageNotException()
    {
        var (guardians, _, _) = SetupStudentWithGuardians();

        var longOccupation = await _service.UpdateGuardianContactAsync(6, new UpdateGuardianContactDto
        { Address = "Số 1 Phố Huế, Hà Nội", PhoneNumber = "0901234567",
            FullName = "Nguyen Van Bo", Occupation = new string('a', 101)
        }, 10);
        longOccupation.Success.Should().BeFalse();
        longOccupation.Errors.Should().ContainSingle().Which.Should().Contain("100");

        var longAddress = await _service.UpdateGuardianContactAsync(6, new UpdateGuardianContactDto
        { PhoneNumber = "0901234567",
            FullName = "Nguyen Van Bo", Address = new string('a', 251)
        }, 10);
        longAddress.Success.Should().BeFalse();
        longAddress.Errors.Should().ContainSingle().Which.Should().Contain("250");

        guardians.Single(g => g.Id == 6).Occupation.Should().BeNull("nothing is saved");
    }

    [Fact]
    public async Task Rule_LinkNewGuardian_AllErrorsReturned()
    {
        var (guardians, links, _) = SetupStudentWithGuardians();

        var refused = await _service.LinkGuardianAsync(1, new LinkGuardianRequestDto
        {
            NewGuardian = new GuardianInputDto { FullName = "Le Van Chu", PhoneNumber = "0912", Address = new string('a', 251) },
            Relationship = 3
        });
        refused.Success.Should().BeFalse();
        refused.Errors.Should().HaveCount(2);
        refused.Errors.Should().Contain(SystemMessages.MSG122.Content);
        guardians.Should().HaveCount(3);

        links.Clear(); // one guardian per student: the student must have none left to link another
        var reused = await _service.LinkGuardianAsync(1, new LinkGuardianRequestDto
        {
            NewGuardian = new GuardianInputDto { Address = "Số 1 Phố Huế, Hà Nội", FullName = "Le Van Chu", Email = "chu@example.com" },
            Relationship = 3
        });
        reused.Success.Should().BeTrue();
        guardians.Should().HaveCount(3, "the record with the same email is reused");
        links.Should().Contain(l => l.GuardianId == 7);
    }

    #endregion

    // OVR-16: guardian names (create student, edit a guardian's contact) follow the same person-name rule
    [Theory]
    [InlineData("Bố")]                      // one word
    [InlineData("Phụ huynh (Trần Văn Nam)")] // brackets
    [InlineData("Trần Văn Nam 2")]           // a digit
    public async Task OVR16_CreateStudent_GuardianNameBreaksTheRule_IsRefused_NothingSaved(string guardianName)
    {
        StudentRepoMock.Setup(r => r.ExistsByStudentCodeAsync("HS_GN", null, It.IsAny<CancellationToken>())).ReturnsAsync(false);

        var result = await _service.CreateStudentAsync(new CreateStudentDto
        {
            StudentCode = "HS_GN", FullName = "Nguyễn Văn An", DateOfBirth = new DateTime(2019, 5, 1), Gender = "Nam",
            InitialGuardian = new GuardianInputDto
            {
                FullName = guardianName, PhoneNumber = "0901234567", Address = "Số 1 Phố Huế, Hà Nội", Relationship = 1
            }
        }, 10);

        result.Success.Should().BeFalse();
        result.Errors.Should().Contain(e => e.StartsWith("Trường họ tên phụ huynh"));
        StudentRepoMock.Verify(r => r.AddAsync(It.IsAny<Student>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Theory]
    [InlineData("Bố")]
    [InlineData("Phụ huynh (Trần Văn Nam)")]
    [InlineData("Trần  Văn Nam")]
    public async Task OVR16_UpdateGuardianContact_NameBreaksTheRule_IsRefused(string guardianName)
    {
        SetupStudentWithGuardians();

        var result = await _service.UpdateGuardianContactAsync(6, new UpdateGuardianContactDto
        {
            FullName = guardianName, Address = "Số 1 Phố Huế, Hà Nội", PhoneNumber = "0901234567"
        }, 10);

        result.Success.Should().BeFalse();
        result.Errors.Should().Contain(e => e.StartsWith("Trường họ tên người giám hộ"));
    }

    // ---- OVR-30 (BR-81): deleting a student created by mistake, only while it has no history ----

    /// <summary>A student with one guardian link; the guardian may be linked to other students too.</summary>
    private (Student Student, Guardian Guardian) StudentWithGuardian(int id, string code, Guardian? sharedGuardian = null)
    {
        var guardian = sharedGuardian ?? new Guardian { Id = 100 + id, FullName = "Phụ Huynh Một" };
        var student = new Student { Id = id, StudentCode = code, FullName = "Học Sinh Một", DateOfBirth = new DateTime(2019, 1, 1) };
        var link = new StudentGuardian { Student = student, StudentId = id, Guardian = guardian, GuardianId = guardian.Id };
        student.StudentGuardians.Add(link);
        guardian.StudentGuardians.Add(link);
        return (student, guardian);
    }

    /// <summary>The repositories the delete reads, with the given student and guardians and no history.</summary>
    private (List<Student> Students, List<Guardian> Guardians) SetupDelete(IEnumerable<Student> students, IEnumerable<Guardian> guardians)
    {
        var studentList = students.ToList();
        var guardianList = guardians.ToList();
        SetupRepository(studentList);
        SetupRepository(guardianList);
        SetupRepository(new List<ClassAssignment>());
        SetupRepository(new List<AttendanceRecord>());
        SetupRepository(new List<LunchRegistration>());
        SetupRepository(new List<AdministrativeRequest>());
        SetupRepository(new List<StudentEvaluation>());
        SetupRepository(new List<AccountRequestItem>());
        return (studentList, guardianList);
    }

    [Fact]
    public async Task OVR30_Delete_NoHistory_DeletesTheStudentAndItsOwnGuardian_MSG327()
    {
        var (student, guardian) = StudentWithGuardian(1, "HS900");
        var (students, guardians) = SetupDelete(new[] { student }, new[] { guardian });

        var result = await _service.DeleteStudentAsync(1, actorUserId: 5);

        result.Success.Should().BeTrue();
        result.Message.Should().Be("Đã xóa hồ sơ học sinh HS900.");
        students.Should().BeEmpty();
        guardians.Should().BeEmpty("a guardian record linked to no other student goes with it");
        AuditServiceMock.Verify(a => a.LogActionAsync(5, AuditActions.StudentDelete, nameof(Student), "1",
            It.IsAny<object?>(), null, null, It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task OVR30_Delete_GuardianOfAnotherStudent_IsKept()
    {
        var (student, guardian) = StudentWithGuardian(1, "HS900");
        var (sibling, _) = StudentWithGuardian(2, "HS901", guardian);
        var (_, guardians) = SetupDelete(new[] { student, sibling }, new[] { guardian });

        var result = await _service.DeleteStudentAsync(1);

        result.Success.Should().BeTrue();
        guardians.Should().ContainSingle("the guardian is still linked to the sibling");
    }

    [Fact]
    public async Task OVR30_Delete_WithAttendanceAndAClass_RefusedMSG328NamingThem_NothingDeleted()
    {
        var (student, guardian) = StudentWithGuardian(1, "HS900");
        var (students, guardians) = SetupDelete(new[] { student }, new[] { guardian });
        SetupRepository(new List<ClassAssignment> { new() { Id = 1, StudentId = 1, ClassId = 3 } });
        SetupRepository(new List<AttendanceRecord> { new() { Id = 1, StudentId = 1 } });

        var result = await _service.DeleteStudentAsync(1);

        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG328.Code);
        result.Message.Should().Be("Không thể xóa học sinh HS900 vì đã có dữ liệu liên quan (xếp lớp, điểm danh). Hãy chuyển học sinh sang trạng thái ngừng theo học.");
        students.Should().ContainSingle();
        guardians.Should().ContainSingle();
    }

    [Fact]
    public async Task OVR30_Delete_ParentAccountOfThisStudentOnly_Refused()
    {
        var (student, guardian) = StudentWithGuardian(1, "HS900");
        guardian.UserId = 40;
        SetupDelete(new[] { student }, new[] { guardian });

        var result = await _service.DeleteStudentAsync(1);

        result.Code.Should().Be(SystemMessages.MSG328.Code);
        result.Message.Should().Contain("tài khoản phụ huynh");
    }
}
