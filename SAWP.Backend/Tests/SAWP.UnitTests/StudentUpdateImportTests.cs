using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ClosedXML.Excel;
using Core.Constants;
using Core.DTOs;
using Core.Entities;
using Core.Enums;
using FluentAssertions;
using MockQueryable;
using MockQueryable.Moq;
using Moq;
using Services.Implementations;
using Xunit;

namespace SAWP.UnitTests;

/// <summary>
/// UC-10 A6 "Update Students": the primary guardian is updated from the same row, with its refusals (BR-68, BR-69,
/// siblings), the warnings MSG336 and MSG337, the age check against the class grade and the audit entries.
/// </summary>
public class StudentUpdateImportTests : TestBase
{
    private readonly StudentImporter _importer;
    private readonly List<Student> _students = new();
    private readonly List<Guardian> _guardians = new();
    private readonly List<StudentGuardian> _links = new();
    private readonly List<User> _accounts = new();
    private readonly List<AuditLog> _auditLog = new();
    private readonly List<(string Action, string? EntityId, string? OldValues, string? NewValues)> _written = new();

    public StudentUpdateImportTests()
    {
        _importer = new StudentImporter(UnitOfWorkMock.Object, AuditServiceMock.Object);
        SetupRepository(_students);
        SetupRepository(_guardians);
        SetupRepository(_links);
        SetupRepository(_auditLog);
        SetupRepository(_accounts);
        UserRepoMock.Setup(r => r.Query()).Returns(() => _accounts.BuildMock());
        AuditServiceMock
            .Setup(a => a.LogActionAsync(It.IsAny<int?>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string?>(),
                It.IsAny<object?>(), It.IsAny<object?>(), It.IsAny<string?>(), It.IsAny<CancellationToken>()))
            .Callback((int? _, string action, string _, string? entityId, object? oldValues, object? newValues, string? _, CancellationToken _) =>
                _written.Add((action, entityId, AuditService.SerializeValues(oldValues), AuditService.SerializeValues(newValues))))
            .Returns(Task.CompletedTask);

        AddStudent(1, "HS801", guardianId: 1);
        _guardians.Add(new Guardian
        {
            Id = 1, FullName = "Trần Văn Nam", PhoneNumber = "0912345678", Email = "nam@example.com", Address = "Hà Nội"
        });
    }

    private void AddStudent(int id, string code, int guardianId)
    {
        _students.Add(new Student
        {
            Id = id, StudentCode = code, FullName = "Nguyễn Văn An", DateOfBirth = new DateTime(DateTime.UtcNow.Year - 7, 5, 15),
            Gender = "Nam", ResidentialArea = "Hà Nội", Status = "Active"
        });
        _links.Add(new StudentGuardian
        {
            StudentId = id, GuardianId = guardianId, Relationship = RelationshipTypes.Father, IsPrimaryContact = true,
            ContactOrder = 1
        });
    }

    private static ImportStudentRowDto Row(int rowNumber, string code, string name = "", string phone = "", string email = "",
        string relationship = "", string address = "") => new()
    {
        RowNumber = rowNumber, StudentCode = code, GuardianName = name, GuardianPhone = phone, GuardianEmail = email,
        Relationship = relationship, ResidentialArea = address
    };

    private Task<ApiResponse<ImportStudentsResultDto>> Confirm(params ImportStudentRowDto[] rows) => Confirm(false, rows);

    private Task<ApiResponse<ImportStudentsResultDto>> Confirm(bool acknowledged, params ImportStudentRowDto[] rows) =>
        _importer.ImportStudentsAsync(new ImportStudentsConfirmDto
        {
            Mode = ImportModes.Update, ValidRows = rows.ToList(), RecordWarningsAcknowledged = acknowledged
        }, 10);

    private async Task<ImportStudentRowDto> PreviewOne(Action<IXLWorksheet> cells)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Students");
        var headers = new[]
        {
            "Mã học sinh", "Họ và tên", "Ngày sinh", "Giới tính", "Họ tên phụ huynh", "SĐT phụ huynh", "Quan hệ",
            "Email phụ huynh", "Địa chỉ thường trú"
        };
        for (var i = 0; i < headers.Length; i++) sheet.Cell(1, i + 1).Value = headers[i];
        cells(sheet);
        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        stream.Position = 0;
        return (await _importer.ParseExcelAsync(stream, ImportModes.Update)).Data!.Single();
    }

    [Fact]
    public async Task UC09A6_Confirm_ChangesThePrimaryGuardianAndAuditsOldAndNewValues()
    {
        var result = await Confirm(Row(2, "HS801", phone: "0987654321", email: "moi@example.com", relationship: "Mẹ", address: "Đà Nẵng"));

        result.Success.Should().BeTrue();
        result.Data!.SuccessCount.Should().Be(1);
        result.Data.GuardiansUpdated.Should().Be(1);
        var guardian = _guardians.Single();
        guardian.PhoneNumber.Should().Be("0987654321");
        guardian.Email.Should().Be("moi@example.com");
        guardian.Address.Should().Be("Đà Nẵng");
        guardian.FullName.Should().Be("Trần Văn Nam", "an empty cell means no change");
        _students.Single().ResidentialArea.Should().Be("Đà Nẵng");
        _links.Single().Relationship.Should().Be(RelationshipTypes.Mother);

        var entry = _written.Single(e => e.Action == AuditActions.GuardianContactUpdate);
        entry.EntityId.Should().Be("1");
        entry.OldValues.Should().Contain("0912345678");
        entry.NewValues.Should().Contain("0987654321").And.Contain("Excel import (update only)");
        _written.Should().ContainSingle(e => e.Action == AuditActions.StudentGuardianUpdate);
        _written.Should().ContainSingle(e => e.Action == AuditActions.StudentUpdate);
    }

    [Fact]
    public async Task UC09A6_Preview_ShowsEachChangeAndTheSharedRecord()
    {
        AddStudent(2, "HS802", guardianId: 1);

        var row = await PreviewOne(sheet =>
        {
            sheet.Cell(2, 1).Value = "HS801";
            sheet.Cell(2, 6).Value = "0987654321";
        });

        row.Outcome.Should().Be(ImportRowOutcomes.Update);
        row.Messages.Should().Contain(m => m.Column == "SĐT phụ huynh" && m.Text == "'0912345678' → '0987654321'");
        row.Messages.Should().Contain(m => m.Text.Contains("dùng chung cho 2 học sinh"));
        _guardians.Single().PhoneNumber.Should().Be("0912345678", "the preview saves nothing");
    }

    [Fact]
    public async Task UC09A6_SameValuesAsStored_AreUnchanged()
    {
        var result = await Confirm(Row(2, "HS801", name: "Trần Văn Nam", phone: "0912345678", email: "NAM@example.com",
            relationship: "Bố", address: "Hà Nội"));

        result.Success.Should().BeTrue();
        result.Data!.UnchangedCount.Should().Be(1);
        _written.Should().NotContain(e => e.Action == AuditActions.GuardianContactUpdate);
    }

    [Fact]
    public async Task UC09A6_GuardianWithAccount_EmailChangeRefused()
    {
        _guardians.Single().UserId = 50;

        var result = await Confirm(Row(2, "HS801", email: "moi@example.com"));

        result.Success.Should().BeFalse();
        result.Data!.Errors.Single().Should().Contain("đã có tài khoản");
        _guardians.Single().Email.Should().Be("nam@example.com");
    }

    [Fact]
    public async Task UC09A6_EmailOfAnotherGuardianRecord_Refused()
    {
        _guardians.Add(new Guardian { Id = 2, FullName = "Lê Thị Hoa", Email = "hoa@example.com" });

        var result = await Confirm(Row(2, "HS801", email: "Hoa@example.com"));

        result.Success.Should().BeFalse();
        result.Data!.Errors.Single().Should().Contain("hồ sơ người giám hộ khác");
    }

    [Theory]
    [InlineData(AccountStatus.Active, false)]
    [InlineData(AccountStatus.Deactivated, true)]
    public async Task UC09A6_EmailOfAStaffAccount_RefusedOnlyWhileTheAccountIsEnabled(AccountStatus status, bool accepted)
    {
        _accounts.Add(new User
        {
            Id = 60, Email = "gv@school.vn", Status = status,
            UserRoles = new List<UserRole> { new() { Role = new Role { Name = UserRoles.Teacher.ToString() } } }
        });

        var result = await Confirm(Row(2, "HS801", email: "gv@school.vn"));

        result.Success.Should().Be(accepted);
    }

    [Fact]
    public async Task UC09A6_SiblingRowsWithDifferentValues_BothRefused()
    {
        AddStudent(2, "HS802", guardianId: 1);

        var result = await Confirm(Row(2, "HS801", phone: "0987654321"), Row(3, "HS802", phone: "0987654322"));

        result.Success.Should().BeFalse();
        result.Data!.Errors.Should().HaveCount(2);
        result.Data.Errors[0].Should().Contain("row 3");
        result.Data.Errors[1].Should().Contain("row 2");
        _guardians.Single().PhoneNumber.Should().Be("0912345678");
    }

    [Theory]
    [InlineData("0987654321", "0912345678")]
    [InlineData("0912345678", "0987654321")]
    public async Task UC09A6_SiblingRowRepeatingTheStoredValue_ContradictsANewOne(string firstPhone, string secondPhone)
    {
        AddStudent(2, "HS802", guardianId: 1);

        var result = await Confirm(Row(2, "HS801", phone: firstPhone), Row(3, "HS802", phone: secondPhone));

        result.Success.Should().BeFalse();
        result.Data!.Errors.Should().HaveCount(2);
        _guardians.Single().PhoneNumber.Should().Be("0912345678");
    }

    [Fact]
    public async Task UC09A6_SiblingRowWithAnEmptyCell_DoesNotContradict()
    {
        AddStudent(2, "HS802", guardianId: 1);

        var result = await Confirm(Row(2, "HS801", phone: "0987654321"), Row(3, "HS802"));

        result.Success.Should().BeTrue();
        _guardians.Single().PhoneNumber.Should().Be("0987654321");
    }

    [Fact]
    public async Task UC09A6_GuardianWithAccount_NameAndPhoneAreCopiedToTheAccount_EmailIsNot()
    {
        var account = new User { Id = 50, FullName = "Trần Văn Nam", PhoneNumber = "0912345678", Email = "dangnhap@example.com" };
        _accounts.Add(account);
        UserRepoMock.Setup(r => r.GetByIdAsync(50, It.IsAny<CancellationToken>())).ReturnsAsync(account);
        _guardians.Single().UserId = 50;

        var result = await Confirm(true, Row(2, "HS801", name: "Trần Văn Năm", phone: "0987654321"));

        result.Success.Should().BeTrue();
        account.FullName.Should().Be("Trần Văn Năm");
        account.PhoneNumber.Should().Be("0987654321", "the roster shows the account's phone and the Parent's next profile save writes it back");
        account.Email.Should().Be("dangnhap@example.com");
    }

    [Fact]
    public async Task UC09A6_SiblingRowsWithTheSameValue_ChangeTheRecordOnce()
    {
        AddStudent(2, "HS802", guardianId: 1);

        var result = await Confirm(Row(2, "HS801", phone: "0987654321"), Row(3, "HS802", phone: "0987654321"));

        result.Success.Should().BeTrue();
        result.Data!.GuardiansUpdated.Should().Be(1);
        _written.Should().ContainSingle(e => e.Action == AuditActions.GuardianContactUpdate);
    }

    [Fact]
    public async Task UC09A6_NameChange_NeedsTheAcknowledgement()
    {
        var row = Row(2, "HS801", name: "Trần Văn Năm");

        var refused = await Confirm(row);
        refused.Success.Should().BeFalse();
        refused.Data!.Errors.Single().Should().Contain(SystemMessages.MSG337.Content);

        var accepted = await Confirm(true, row);
        accepted.Success.Should().BeTrue();
        _guardians.Single().FullName.Should().Be("Trần Văn Năm");
    }

    /// <summary>The new-students import of record 1 at 1 December, then a change in the guardian form on 3 December.</summary>
    private void ImportedThenEdited()
    {
        _auditLog.Add(new AuditLog
        {
            Action = AuditActions.StudentBulkImport, EntityName = nameof(Student), Timestamp = new DateTime(2026, 12, 1),
            NewValues = AuditService.SerializeValues(new { ImportedStudentIds = new[] { 1 }, CreatedGuardianIds = new[] { 1 } })
        });
        _auditLog.Add(new AuditLog
        {
            Action = AuditActions.GuardianContactUpdate, EntityName = nameof(Guardian), EntityId = "1", UserId = 70,
            Timestamp = new DateTime(2026, 12, 3), NewValues = AuditService.SerializeValues(new { PhoneNumber = "0912345678" })
        });
        _accounts.Add(new User { Id = 70, FullName = "Phạm Thị Vụ", Email = "giaovu@school.vn" });
    }

    [Fact]
    public async Task UC09A6_RecordChangedAfterItsImport_WarnsWithEditorAndDate()
    {
        ImportedThenEdited();

        var row = await PreviewOne(sheet =>
        {
            sheet.Cell(2, 1).Value = "HS801";
            sheet.Cell(2, 6).Value = "0987654321";
        });

        row.Outcome.Should().Be(ImportRowOutcomes.Warning);
        row.HasRecordWarning.Should().BeTrue();
        row.Messages.Should().ContainSingle(m => m.Code == SystemMessages.MSG336.Code).Which.Text.Should()
            .Be("Hồ sơ đã được Phạm Thị Vụ sửa ngày 03/12/2026, sau lần nhập trước; tệp có thể là dữ liệu cũ.");
    }

    [Fact]
    public async Task UC09A6_RecordImportedAgainAfterTheEdit_NoWarning()
    {
        ImportedThenEdited();
        _auditLog.Add(new AuditLog
        {
            Action = AuditActions.GuardianContactUpdate, EntityName = nameof(Guardian), EntityId = "1",
            Timestamp = new DateTime(2026, 12, 5),
            NewValues = AuditService.SerializeValues(new { Source = "Excel import (update only)" })
        });

        var result = await Confirm(Row(2, "HS801", phone: "0987654321"));

        result.Success.Should().BeTrue("no warning to acknowledge");
    }

    [Fact]
    public async Task UC09A6_RecordNeverImported_NoWarning()
    {
        ImportedThenEdited();
        _auditLog.RemoveAll(entry => entry.Action == AuditActions.StudentBulkImport);

        var result = await Confirm(Row(2, "HS801", phone: "0987654321"));

        result.Success.Should().BeTrue();
    }

    [Fact]
    public async Task OVR75_Update_FatherOfASiblingChangedToMother_Refused()
    {
        AddStudent(2, "HS802", guardianId: 1);

        var result = await Confirm(Row(2, "HS801", relationship: "Mẹ"));

        result.Success.Should().BeFalse();
        result.Data!.Errors.Single().Should().Contain("HS802").And.Contain("Bố");
        _links.Should().OnlyContain(link => link.Relationship == RelationshipTypes.Father);
    }

    [Fact]
    public async Task OVR75_Update_BothSiblingsChangedToMother_Accepted()
    {
        AddStudent(2, "HS802", guardianId: 1);

        var result = await Confirm(Row(2, "HS801", relationship: "Mẹ"), Row(3, "HS802", relationship: "Mẹ"));

        result.Success.Should().BeTrue("the file corrects both links at once, so no Bố is left");
        _links.Should().OnlyContain(link => link.Relationship == RelationshipTypes.Mother);
    }

    [Fact]
    public async Task OVR75_Update_OnlyChildChangedToMother_Accepted()
    {
        var result = await Confirm(Row(2, "HS801", relationship: "Mẹ"));

        result.Success.Should().BeTrue("the guardian has no other student");
    }
}
