using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Core.Common;
using Core.Constants;
using Core.DTOs;
using Core.Entities;
using FluentAssertions;
using Moq;
using Services.Implementations;
using Xunit;

namespace SAWP.UnitTests;

/// <summary>
/// OVR-23 (BR-79): a student's age is a warning, never a refusal. The shared rule (StudentAgeRule), and the student
/// form, class assignment (UC-16), the student import (UC-09) and the class import (UC-69) that use it: nothing is
/// saved until Office Staff acknowledge the warning, and the audit entry records the acknowledged warnings.
/// </summary>
public class StudentAgeWarningTests : TestBase
{
    /// <summary>A school year that starts in 2026: a child born in 2020 is 6 in it.</summary>
    private static readonly DateTime SchoolYearStart2026 = new(2026, 9, 1);

    /// <summary>The audit entries written during a test, each with its action and its new values.</summary>
    private readonly List<(string Action, object? NewValues)> _auditEntries = new();

    public StudentAgeWarningTests()
    {
        AuditServiceMock
            .Setup(a => a.LogActionAsync(It.IsAny<int?>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(),
                It.IsAny<object?>(), It.IsAny<object?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .Callback((int? _, string action, string _, string? _, object? _, object? newValues, string? _, CancellationToken _) =>
                _auditEntries.Add((action, newValues)))
            .Returns(Task.CompletedTask);
    }

    /// <summary>The acknowledged age warnings an audit entry recorded (its AcknowledgedAgeWarnings value).</summary>
    private static List<StudentAgeWarning> AcknowledgedAgeWarningsOf(object? newValues)
    {
        var property = newValues?.GetType().GetProperty("AcknowledgedAgeWarnings");
        var value = property?.GetValue(newValues) as List<StudentAgeWarning>;
        return value ?? new List<StudentAgeWarning>();
    }

    private static GuardianInputDto Guardian() => new()
    {
        FullName = "Nguyễn Văn Bố",
        PhoneNumber = "0901234567",
        Address = "Số 1 Phố Huế, Hà Nội",
        Relationship = 1
    };

    #region The shared rule

    [Theory]
    [InlineData(2020, null)]       // 6: the youngest standard age
    [InlineData(2016, null)]       // 10: the oldest standard age
    [InlineData(2021, "5 tuổi")]   // 5: below the standard ages
    [InlineData(2015, "11 tuổi")]  // 11: above the standard ages
    [InlineData(2009, "17 tuổi")]  // 17: no upper limit any more, only a warning
    public void OVR23_01_WithoutGrade_AnAgeOutside6To10_IsTheWarningMSG98(int birthYear, string? expectedAgeText)
    {
        var warning = StudentAgeRule.WarningWithoutGrade(new DateTime(birthYear, 12, 31), SchoolYearStart2026.Year);

        if (expectedAgeText == null)
        {
            warning.Should().BeNull();
            return;
        }
        warning.Should().NotBeNull();
        warning!.MessageCode.Should().Be(SystemMessages.MSG98.Code);
        warning.Text.Should().Be($"Học sinh {expectedAgeText}, ngoài độ tuổi chuẩn của học sinh tiểu học (6–10 tuổi). Kiểm tra hồ sơ của trường trước khi nhập.");
        warning.Grade.Should().BeNull();
    }

    [Fact]
    public void OVR23_02_WithGrade_OlderIsMSG99_YoungerIsMSG324_EachWithTheGap()
    {
        // Grade 2 in 2026: the standard age is 7 (born 2019)
        StudentAgeRule.WarningForGrade(new DateTime(2019, 1, 1), 2, 2026).Should().BeNull();

        var older = StudentAgeRule.WarningForGrade(new DateTime(2017, 1, 1), 2, 2026);
        older!.MessageCode.Should().Be(SystemMessages.MSG99.Code);
        older.GapYears.Should().Be(2);
        older.Age.Should().Be(9);
        older.Text.Should().Be("Học sinh lớn hơn độ tuổi chuẩn của Khối 2 2 tuổi. Kiểm tra hồ sơ của trường (vào lớp 1 muộn, quyết định của Chủ tịch UBND cấp xã hoặc lưu ban).");

        var younger = StudentAgeRule.WarningForGrade(new DateTime(2020, 1, 1), 2, 2026);
        younger!.MessageCode.Should().Be(SystemMessages.MSG324.Code);
        younger.GapYears.Should().Be(1);
        younger.Text.Should().Be("Học sinh nhỏ hơn độ tuổi chuẩn của Khối 2 1 tuổi; chỉ có thể do học vượt lớp theo quyết định của Hiệu trưởng.");

        // A grade outside 1–5 is not a primary grade; the class import refuses it elsewhere
        StudentAgeRule.WarningForGrade(new DateTime(2010, 1, 1), 6, 2026).Should().BeNull();
    }

    [Fact]
    public void OVR23_03_OnlyAnUnrealOrFutureDateOfBirth_IsAnError()
    {
        var today = new DateTime(2026, 12, 12);
        StudentAgeRule.BirthDateError(today, today).Should().BeNull("a child born today is not in the future");
        StudentAgeRule.BirthDateError(today.AddDays(1), today).Should().Be(SystemMessages.MSG104.Content);
        StudentAgeRule.BirthDateError(new DateTime(1899, 12, 31), today).Should().Be(StudentAgeRule.InvalidBirthDateText);
        StudentAgeRule.BirthDateError(new DateTime(2003, 1, 1), today).Should().BeNull("an age of 23 is only a warning");
    }

    [Fact]
    public void OVR23_04_AgesCountFromTheSchoolYearStart_OrTheCurrentYearWithoutOne()
    {
        var today = new DateTime(2027, 2, 1);
        StudentAgeRule.StartYearOf(SchoolYearStart2026, today).Should().Be(2026);
        StudentAgeRule.StartYearOf(null, today).Should().Be(2027);
        StudentAgeRule.StartYearOf(DateTime.MinValue, today).Should().Be(2027, "a school year without a start date");
    }

    #endregion

    #region Student form (UC-07, UC-08)

    [Fact]
    public async Task OVR23_05_CreateStudent_Acknowledged_IsSaved_AndTheAuditEntryRecordsTheWarning()
    {
        var service = new StudentService(UnitOfWorkMock.Object, AuditServiceMock.Object, SchoolClockStub());
        ClassRepoMock.Setup(r => r.GetActiveSchoolYearAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(new SchoolYear { Id = 1, StartDate = SchoolYearStart2026, Status = SchoolYearStatuses.Active });
        StudentRepoMock.Setup(r => r.ExistsByStudentCodeAsync("HS_LON", null, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        StudentRepoMock.Setup(r => r.AddAsync(It.IsAny<Student>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Student s, CancellationToken _) => { s.Id = 77; return s; });
        SetupRepository(new List<Guardian>());
        SetupRepository(new List<StudentGuardian>());
        var request = new CreateStudentDto
        {
            StudentCode = "HS_LON",
            FullName = "Nguyễn Văn Lớn",
            DateOfBirth = new DateTime(2014, 3, 1), // 12 in 2026
            Gender = "Nam",
            InitialGuardian = Guardian()
        };

        var unacknowledged = await service.CreateStudentAsync(request, 10);
        unacknowledged.Success.Should().BeFalse();
        unacknowledged.Code.Should().Be(SystemMessages.MSG98.Code);
        unacknowledged.Errors.Should().ContainSingle().Which.Should().StartWith("Học sinh 12 tuổi");
        StudentRepoMock.Verify(r => r.AddAsync(It.IsAny<Student>(), It.IsAny<CancellationToken>()), Times.Never);

        request.AgeWarningAcknowledged = true;
        var acknowledged = await service.CreateStudentAsync(request, 10);
        acknowledged.Success.Should().BeTrue();
        var entry = _auditEntries.Single(e => e.Action == AuditActions.StudentCreate);
        var recorded = AcknowledgedAgeWarningsOf(entry.NewValues);
        recorded.Should().ContainSingle();
        recorded[0].Should().BeEquivalentTo(new { MessageCode = "MSG98", StudentCode = "HS_LON", Age = 12 }, o => o.ExcludingMissingMembers());
    }

    [Fact]
    public async Task OVR23_06_UpdateStudent_UnchangedDateOfBirth_AsksNothing()
    {
        var service = new StudentService(UnitOfWorkMock.Object, AuditServiceMock.Object, SchoolClockStub());
        var grade1Class = new Class { Id = 1, ClassName = "1A", Grade = 1, SchoolYear = new SchoolYear { StartDate = SchoolYearStart2026 } };
        var student = new Student
        {
            Id = 10, StudentCode = "HS010", FullName = "Nguyễn Văn An", Gender = "Nam", Status = "Active",
            DateOfBirth = new DateTime(2016, 5, 1), // 10 in Grade 1: older than the grade, already acknowledged once
            ClassAssignments = new List<ClassAssignment> { new() { Id = 1, ClassId = 1, Class = grade1Class, IsActive = true } }
        };
        StudentRepoMock.Setup(r => r.GetStudentWithProfileAsync(10, It.IsAny<CancellationToken>())).ReturnsAsync(student);

        var result = await service.UpdateStudentAsync(10, new UpdateStudentDto
        {
            FullName = "Nguyễn Văn An",
            DateOfBirth = new DateTime(2016, 5, 1),
            Gender = "Nam",
            Status = "Active",
            ResidentialArea = "Số 2 Phố Huế, Hà Nội"
        }, 10);

        result.Success.Should().BeTrue("editing the address does not ask about an age that did not change");
    }

    [Fact]
    public async Task OVR23_07_UpdateStudent_ChangedDateOfBirth_IsComparedWithTheDraftYearClassToo()
    {
        var service = new StudentService(UnitOfWorkMock.Object, AuditServiceMock.Object, SchoolClockStub());
        var activeYear = new SchoolYear { Id = 1, StartDate = SchoolYearStart2026, Status = SchoolYearStatuses.Active };
        var draftYear = new SchoolYear { Id = 2, StartDate = new DateTime(2027, 9, 1), Status = SchoolYearStatuses.Draft };
        SetupRepository(new List<SchoolYear> { activeYear, draftYear });
        SetupRepository(new List<Class>
        {
            new() { Id = 1, ClassName = "2A", Grade = 2, SchoolYearId = 1 },
            new() { Id = 2, ClassName = "3A", Grade = 3, SchoolYearId = 2 }
        });
        SetupRepository(new List<ClassAssignment>
        {
            new() { Id = 1, ClassId = 1, StudentId = 10, IsActive = true },
            new() { Id = 2, ClassId = 2, StudentId = 10, IsDraft = true }
        });
        var student = new Student { Id = 10, StudentCode = "HS010", FullName = "Nguyễn Văn An", Gender = "Nam", Status = "Active", DateOfBirth = new DateTime(2019, 5, 1) };
        StudentRepoMock.Setup(r => r.GetStudentWithProfileAsync(10, It.IsAny<CancellationToken>())).ReturnsAsync(student);

        // Born 2018: 8 in Grade 2 of 2026 (standard 7) and 9 in Grade 3 of 2027 (standard 8): one year older in both
        var result = await service.UpdateStudentAsync(10, new UpdateStudentDto
        {
            FullName = "Nguyễn Văn An",
            DateOfBirth = new DateTime(2018, 5, 1),
            Gender = "Nam",
            Status = "Active"
        }, 10);

        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG99.Code);
        result.Errors.Should().HaveCount(2, "one warning per class, each naming its grade");
        result.Errors![0].Should().Contain("Khối 2 1 tuổi");
        result.Errors[1].Should().Contain("Khối 3 1 tuổi");
    }

    #endregion

    #region Class assignment (UC-16)

    [Fact]
    public async Task OVR23_08_AssignStudents_AgeWarning_NothingAssignedUntilAcknowledged_ThenAudited()
    {
        var service = new ClassService(UnitOfWorkMock.Object, AuditServiceMock.Object, SchoolClockStub());
        var targetClass = new Class
        {
            Id = 1, ClassName = "1A", Grade = 1, Capacity = 35, SchoolYearId = 1,
            SchoolYear = new SchoolYear { Id = 1, YearName = "2026-2027", StartDate = SchoolYearStart2026, Status = SchoolYearStatuses.Active },
            ClassAssignments = new List<ClassAssignment>()
        };
        ClassRepoMock.Setup(r => r.GetClassWithDetailsAsync(1, It.IsAny<CancellationToken>())).ReturnsAsync(targetClass);
        SetupRepository(new List<Student>
        {
            new() { Id = 1, StudentCode = "HS001", FullName = "Nguyễn Văn An", DateOfBirth = new DateTime(2020, 1, 1) },  // 6: standard
            new() { Id = 2, StudentCode = "HS002", FullName = "Trần Thị Bình", DateOfBirth = new DateTime(2017, 1, 1) }   // 9: older by 3
        });
        var assignments = new List<ClassAssignment>();
        var assignmentRepository = SetupRepository(assignments);

        var unacknowledged = await service.AssignStudentsToClassAsync(1, new AssignStudentsDto { StudentIds = new List<int> { 1, 2 } }, 10);
        unacknowledged.Success.Should().BeFalse();
        unacknowledged.Code.Should().Be(SystemMessages.MSG99.Code);
        unacknowledged.Errors.Should().ContainSingle().Which.Should().StartWith("Trần Thị Bình (HS002): Học sinh lớn hơn độ tuổi chuẩn của Khối 1 3 tuổi.");
        assignmentRepository.Verify(r => r.AddAsync(It.IsAny<ClassAssignment>(), It.IsAny<CancellationToken>()), Times.Never);

        var acknowledged = await service.AssignStudentsToClassAsync(1,
            new AssignStudentsDto { StudentIds = new List<int> { 1, 2 }, AgeWarningsAcknowledged = true }, 10);
        acknowledged.Success.Should().BeTrue();
        assignmentRepository.Verify(r => r.AddAsync(It.IsAny<ClassAssignment>(), It.IsAny<CancellationToken>()), Times.Exactly(2));
        var entry = _auditEntries.Single(e => e.Action == AuditActions.ClassAssignStudents);
        AcknowledgedAgeWarningsOf(entry.NewValues).Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new { MessageCode = "MSG99", StudentCode = "HS002", Grade = 1, GapYears = 3 }, o => o.ExcludingMissingMembers());
    }

    #endregion

    #region Student import (UC-09) and class import (UC-69)

    [Fact]
    public async Task OVR23_09_StudentImport_AgeWarningRow_RefusedWithoutAcknowledgement_ImportedAndAuditedWithIt()
    {
        var importer = new StudentImporter(UnitOfWorkMock.Object, AuditServiceMock.Object);
        var schoolYear = new SchoolYear { Id = 1, YearName = "2026-2027", StartDate = SchoolYearStart2026, IsActive = true, Status = SchoolYearStatuses.Active };
        SetupRepository(new List<SchoolYear> { schoolYear });
        ClassRepoMock.Setup(r => r.GetActiveSchoolYearAsync(It.IsAny<CancellationToken>())).ReturnsAsync(schoolYear);
        SetupRepository(new List<Student>());
        SetupRepository(new List<Guardian>());
        SetupRepository(new List<StudentGuardian>());
        SetupRepository(new List<ClassAssignment>());
        StudentRepoMock.Setup(r => r.AddAsync(It.IsAny<Student>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Student s, CancellationToken _) => { s.Id = 5; return s; });

        ImportStudentsConfirmDto Request(bool acknowledged) => new()
        {
            SchoolYearId = 1,
            Mode = ImportModes.New,
            AgeWarningsAcknowledged = acknowledged,
            ValidRows = new List<ImportStudentRowDto>
            {
                new()
                {
                    RowNumber = 2, StudentCode = "HS901", FullName = "Nguyễn Văn Nhỏ", DateOfBirth = "2022-03-01", // 4 in 2026
                    Gender = "Nam", GuardianName = "Nguyễn Văn Bố", GuardianPhone = "0901234567", Relationship = "Bố",
                    ResidentialArea = "Số 1 Phố Huế, Hà Nội"
                }
            }
        };

        var refused = await importer.ImportStudentsAsync(Request(acknowledged: false), 10);
        refused.Success.Should().BeFalse("all or nothing: the unacknowledged warning refuses the file");
        refused.Data!.Errors.Should().ContainSingle().Which.Should().Contain("Học sinh 4 tuổi");
        StudentRepoMock.Verify(r => r.AddAsync(It.IsAny<Student>(), It.IsAny<CancellationToken>()), Times.Never);

        var imported = await importer.ImportStudentsAsync(Request(acknowledged: true), 10);
        imported.Success.Should().BeTrue();
        imported.Data!.SuccessCount.Should().Be(1);
        var entry = _auditEntries.Single(e => e.Action == AuditActions.StudentBulkImport);
        AcknowledgedAgeWarningsOf(entry.NewValues).Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new { MessageCode = "MSG98", StudentCode = "HS901", Age = 4 }, o => o.ExcludingMissingMembers());
    }

    [Fact]
    public async Task OVR23_10_ClassImport_AgeWarning_InThePreview_RefusedWithoutAcknowledgement_AuditedWithIt()
    {
        var importer = new ClassImporter(UnitOfWorkMock.Object, AuditServiceMock.Object);
        var draftYear = new SchoolYear
        {
            Id = 5, YearName = "2027-2028", StartDate = new DateTime(2027, 9, 1), EndDate = new DateTime(2028, 5, 31),
            Status = SchoolYearStatuses.Draft
        };
        SetupRepository(new List<SchoolYear> { draftYear });
        SetupRepository(new List<Class>());
        SetupRepository(new List<ClassAssignment>());
        SetupRepository(new List<StaffProfile>());
        SetupRepository(new List<Student>
        {
            new() { Id = 1, StudentCode = "HS001", FullName = "Nguyễn Văn An", Status = "Active", DateOfBirth = new DateTime(2021, 1, 1) }, // 6 in 2027: Grade 1
            new() { Id = 2, StudentCode = "HS002", FullName = "Lê Thị Bé", Status = "Active", DateOfBirth = new DateTime(2022, 1, 1) }     // 5 in 2027: younger by 1
        });
        ClassImportRowsDto Rows(bool acknowledged) => new()
        {
            Mode = ClassImportModes.Merge,
            AgeWarningsAcknowledged = acknowledged,
            Classes = new List<ClassImportClassRowDto> { new() { RowNumber = 2, ClassName = "1A", Grade = "1" } },
            Students = new List<ClassImportStudentRowDto>
            {
                new() { RowNumber = 2, StudentCode = "HS001", ClassName = "1A" },
                new() { RowNumber = 3, StudentCode = "HS002", ClassName = "1A" }
            }
        };

        var preview = await importer.PreviewAsync(5, Rows(acknowledged: false));
        preview.Success.Should().BeTrue();
        preview.Data!.Students.Single(s => s.StudentCode == "HS002").HasAgeWarning.Should().BeTrue();
        preview.Data.Students.Single(s => s.StudentCode == "HS001").HasAgeWarning.Should().BeFalse();
        preview.Data.Warnings.Should().ContainSingle().Which.Should()
            .Be("Học sinh HS002 (Lê Thị Bé), lớp 1A: Học sinh nhỏ hơn độ tuổi chuẩn của Khối 1 1 tuổi; chỉ có thể do học vượt lớp theo quyết định của Hiệu trưởng.");

        var refused = await importer.ImportAsync(5, Rows(acknowledged: false), 10);
        refused.Success.Should().BeFalse("all or nothing: the unacknowledged warning refuses the file");

        var imported = await importer.ImportAsync(5, Rows(acknowledged: true), 10);
        imported.Success.Should().BeTrue();
        var entry = _auditEntries.Single(e => e.Action == AuditActions.ClassImportAssignments);
        AcknowledgedAgeWarningsOf(entry.NewValues).Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new { MessageCode = "MSG324", StudentCode = "HS002", Grade = 1, GapYears = 1 }, o => o.ExcludingMissingMembers());
    }

    #endregion
}
