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
using Moq;
using Services.Implementations;
using Xunit;

namespace SAWP.UnitTests;

public class StudentImporterTests : TestBase
{
    private readonly StudentImporter _importer;

    public StudentImporterTests()
    {
        _importer = new StudentImporter(UnitOfWorkMock.Object, AuditServiceMock.Object);
        SetupRepository(new List<Guardian>()); // parse and import read the existing guardian records
    }

    private static MemoryStream CreateExcelStream(Action<IXLWorksheet> populate)
    {
        var workbook = new XLWorkbook();
        var ws = workbook.Worksheets.Add("Students");
        ws.Cell(1, 1).Value = "Mã học sinh";
        ws.Cell(1, 2).Value = "Họ và tên";
        ws.Cell(1, 3).Value = "Ngày sinh";
        ws.Cell(1, 4).Value = "Giới tính";
        ws.Cell(1, 5).Value = "Họ tên phụ huynh";
        ws.Cell(1, 6).Value = "SĐT phụ huynh";
        ws.Cell(1, 7).Value = "Quan hệ";
        ws.Cell(1, 8).Value = "Email phụ huynh";
        ws.Cell(1, 9).Value = "Địa chỉ thường trú";

        populate(ws);

        var ms = new MemoryStream();
        workbook.SaveAs(ms);
        ms.Position = 0;
        return ms;
    }

    #region Method 08: ParseExcelAsync (UTCID01 - UTCID06)

    [Fact]
    public async Task UTCID01_ParseExcel_ValidFile_ReturnsParsedRows()
    {
        // Arrange
        SetupRepository(new List<Student>());
        using var stream = CreateExcelStream(ws =>
        {
            ws.Cell(2, 1).Value = "HS001";
            ws.Cell(2, 2).Value = "Nguyen Van A";
            ws.Cell(2, 3).Value = "15/05/2018";
            ws.Cell(2, 4).Value = "Nam";
            ws.Cell(2, 5).Value = "Nguyen Van Bo";
            ws.Cell(2, 6).Value = "0901234567";
            ws.Cell(2, 7).Value = "Bố";
            ws.Cell(2, 8).Value = "nguyenvanbo@example.com";
            ws.Cell(2, 9).Value = "Số 12 Phố Huế, Hà Nội";
        });

        // Act
        var result = await _importer.ParseExcelAsync(stream);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Data.Should().HaveCount(1);
        result.Data![0].StudentCode.Should().Be("HS001");
        result.Data[0].FullName.Should().Be("Nguyen Van A", "values are kept as typed");
        result.Data[0].GuardianName.Should().Be("Nguyen Van Bo");
        result.Data[0].ResidentialArea.Should().Be("Số 12 Phố Huế, Hà Nội");
        result.Data[0].IsValid.Should().BeTrue();
        result.Data[0].IsDuplicate.Should().BeFalse();
    }

    [Fact]
    public async Task UTCID02_ParseExcel_MissingStudentCode_MarksInvalid()
    {
        // Arrange
        SetupRepository(new List<Student>());
        using var stream = CreateExcelStream(ws =>
        {
            ws.Cell(2, 1).Value = "";
            ws.Cell(2, 2).Value = "Nguyen Van A";
        });

        // Act
        var result = await _importer.ParseExcelAsync(stream);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Data.Should().HaveCount(1);
        result.Data![0].IsValid.Should().BeFalse();
        result.Data[0].ErrorMessage.Should().Contain("mã học sinh");
    }

    [Fact]
    public async Task UTCID03_ParseExcel_MissingFullName_MarksInvalid()
    {
        // Arrange
        SetupRepository(new List<Student>());
        using var stream = CreateExcelStream(ws =>
        {
            ws.Cell(2, 1).Value = "HS002";
            ws.Cell(2, 2).Value = "";
        });

        // Act
        var result = await _importer.ParseExcelAsync(stream);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Data.Should().HaveCount(1);
        result.Data![0].IsValid.Should().BeFalse();
        result.Data[0].ErrorMessage.Should().Contain("họ và tên");
    }

    [Fact]
    public async Task UTCID04_ParseExcel_DuplicateCodeInFile_MarksDuplicate()
    {
        // Arrange
        SetupRepository(new List<Student>());
        using var stream = CreateExcelStream(ws =>
        {
            ws.Cell(2, 1).Value = "HS001";
            ws.Cell(2, 2).Value = "Nguyen Van A";
            ws.Cell(2, 3).Value = "15/05/2020";
            ws.Cell(2, 4).Value = "Nam";
            ws.Cell(2, 5).Value = "Nguyen Van Bo";
            ws.Cell(2, 6).Value = "0901234567";
            ws.Cell(2, 7).Value = "Bố";
            ws.Cell(2, 8).Value = "bo1@example.com";
            ws.Cell(2, 9).Value = "Hà Nội";
            ws.Cell(3, 1).Value = "HS001";
            ws.Cell(3, 2).Value = "Nguyen Van Duplicate";
            ws.Cell(3, 3).Value = "15/05/2020";
            ws.Cell(3, 4).Value = "Nam";
            ws.Cell(3, 5).Value = "Nguyen Van Bo";
            ws.Cell(3, 6).Value = "0901234567";
            ws.Cell(3, 7).Value = "Bố";
            ws.Cell(3, 8).Value = "bo1@example.com";
            ws.Cell(3, 9).Value = "Hà Nội";
        });

        // Act
        var result = await _importer.ParseExcelAsync(stream);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Data.Should().HaveCount(2);
        result.Data![0].IsValid.Should().BeTrue();
        result.Data[1].IsValid.Should().BeFalse();
        result.Data[1].IsDuplicate.Should().BeTrue();
    }

    [Fact]
    public async Task UTCID05_ParseExcel_EmptyWorksheet_Fails()
    {
        // Arrange
        var workbook = new XLWorkbook();
        workbook.Worksheets.Add("EmptySheet");
        using var ms = new MemoryStream();
        workbook.SaveAs(ms);
        ms.Position = 0;

        // Act
        var result = await _importer.ParseExcelAsync(ms);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG115.Code);
    }

    [Fact]
    public async Task UTCID06_ParseExcel_InvalidStream_Fails()
    {
        // Arrange
        using var invalidStream = new MemoryStream(new byte[] { 0x01, 0x02, 0x03, 0x04 });

        // Act
        var result = await _importer.ParseExcelAsync(invalidStream);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG41.Code);
    }

    #endregion

    #region Method 09: ImportStudentsAsync (UTCID01 - UTCID02)

    [Fact]
    public async Task UTCID01_ImportStudents_ValidRows_CreatesStudentsAndAssignments()
    {
        // Arrange
        var schoolYear = new SchoolYear { Id = 1, YearName = "2026-2027", IsActive = true };
        SetupRepository(new List<SchoolYear> { schoolYear });
        ClassRepoMock.Setup(r => r.GetActiveSchoolYearAsync(It.IsAny<CancellationToken>()))
            .ReturnsAsync(schoolYear);

        var targetClass = new Class { Id = 10, ClassName = "1A", SchoolYearId = 1, Capacity = 35 };
        ClassRepoMock.Setup(r => r.GetClassesBySchoolYearAsync(1, null, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Class> { targetClass });

        SetupRepository(new List<Role> { new() { Id = 3, Name = UserRoles.Parent.ToString() } });
        SetupRepository(new List<User>());
        SetupRepository(new List<UserRole>());
        SetupRepository(new List<Guardian>());
        SetupRepository(new List<StudentGuardian>());
        var classAssignRepoMock = SetupRepository(new List<ClassAssignment>());

        StudentRepoMock.Setup(r => r.ExistsByStudentCodeAsync("HS001", null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(false);
        StudentRepoMock.Setup(r => r.AddAsync(It.IsAny<Student>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Student s, CancellationToken _) => { s.Id = 1; return s; });

        var request = new ImportStudentsConfirmDto
        {
            SchoolYearId = 1,
            ValidRows = new List<ImportStudentRowDto>
            {
                new()
                {
                    RowNumber = 2,
                    StudentCode = "HS001",
                    FullName = "Nguyen Van A",
                    DateOfBirth = "2018-05-15",
                    Gender = "Nam",
                    ClassName = "1A",
                    GuardianName = "Nguyen Van Bo",
                    GuardianPhone = "0901234567",
                    GuardianEmail = "nguyenvanbo@example.com",
                    ResidentialArea = "Số 12 Phố Huế, Hà Nội",
                    Relationship = "Bố",
                    IsValid = true,
                    IsDuplicate = false
                }
            }
        };

        // Act
        var result = await _importer.ImportStudentsAsync(request, 10);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Data!.SuccessCount.Should().Be(1);
        result.Data.SkippedCount.Should().Be(0);
        StudentRepoMock.Verify(r => r.AddAsync(It.Is<Student>(s => s.StudentCode == "HS001"), It.IsAny<CancellationToken>()), Times.Once);
        classAssignRepoMock.Verify(r => r.AddAsync(It.IsAny<ClassAssignment>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UTCID02_ImportStudents_EmptyValidRows_Fails()
    {
        // Arrange
        var request = new ImportStudentsConfirmDto
        {
            ValidRows = new List<ImportStudentRowDto>()
        };

        // Act
        var result = await _importer.ImportStudentsAsync(request, 10);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG49.Code);
    }

    #endregion

    #region SSAWP-152: guardian records only, matched by guardian-record email (UC-10 A3, BR-66)

    private (List<User> Users, List<Guardian> Guardians, List<StudentGuardian> Links) SetupImport(params Guardian[] existing)
    {
        var schoolYear = new SchoolYear { Id = 1, YearName = "2026-2027", IsActive = true };
        SetupRepository(new List<SchoolYear> { schoolYear });
        ClassRepoMock.Setup(r => r.GetClassesBySchoolYearAsync(1, null, null, It.IsAny<CancellationToken>())).ReturnsAsync(new List<Class>());
        var users = new List<User>();
        var guardians = existing.ToList();
        var links = new List<StudentGuardian>();
        SetupRepository(users);
        SetupRepository(new List<UserRole>());
        SetupRepository(guardians);
        SetupRepository(links);
        var classAssignRepoMock = SetupRepository(new List<ClassAssignment>());
        var nextId = 100;
        StudentRepoMock.Setup(r => r.AddAsync(It.IsAny<Student>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Student st, CancellationToken _) => { st.Id = nextId++; return st; });
        return (users, guardians, links);
    }

    /// <summary>A valid confirm-step row (dates as the preview sends them); <paramref name="email"/> defaults to one per code.</summary>
    private static ImportStudentRowDto Row(string code, string guardian, string? email = null, string phone = "0901234567") => new()
    {
        RowNumber = 2, StudentCode = code, FullName = "Hoc Sinh Moi", DateOfBirth = "2019-01-01", Gender = "Nam",
        GuardianName = guardian, GuardianEmail = email ?? $"{code.ToLowerInvariant()}@example.com", GuardianPhone = phone,
        Relationship = "Mẹ", ResidentialArea = "Hà Nội"
    };

    [Fact]
    public async Task UTCID10_Import_CreatesGuardianRecordsAndNoUserAccounts()
    {
        var (users, guardians, links) = SetupImport();

        var result = await _importer.ImportStudentsAsync(new ImportStudentsConfirmDto
        {
            SchoolYearId = 1,
            ValidRows = new List<ImportStudentRowDto> { Row("HS901", "Tran Thi Me", "me@example.com", "0901111111"), Row("HS902", "Le Van Bo") }
        }, 10);

        result.Success.Should().BeTrue();
        users.Should().BeEmpty("UC-10: no user accounts are created");
        guardians.Should().HaveCount(2);
        guardians.Should().OnlyContain(g => g.UserId == null);
        links.Should().HaveCount(2).And.OnlyContain(l => l.IsPrimaryContact);
        result.Data!.GuardiansCreated.Should().Be(2);
        result.Data.GuardiansWithoutEmail.Should().Be(0, "both rows have an email");
        result.Data.GuardiansEligibleForAccountIds.Should().HaveCount(2);
    }

    [Fact]
    public async Task OVR15_Import_PhoneOnlyGuardian_GetsRowAddress_NoAccountOffer()
    {
        var (_, guardians, _) = SetupImport();
        var row = Row("HS905", "Tran Thi Me", phone: "0905555555");
        row.GuardianEmail = null;

        var result = await _importer.ImportStudentsAsync(new ImportStudentsConfirmDto
        {
            SchoolYearId = 1, ValidRows = new List<ImportStudentRowDto> { row }
        }, 10);

        result.Success.Should().BeTrue();
        guardians.Should().ContainSingle().Which.Address.Should().Be("Hà Nội", "the row's address is also the guardian's");
        result.Data!.GuardiansWithoutEmail.Should().Be(1);
        result.Data.GuardiansEligibleForAccountIds.Should().BeEmpty();
    }

    [Fact]
    public async Task OVR16_ParseExcel_DecomposedNameCells_ArriveComposed_OtherCellsAsTyped()
    {
        SetupRepository(new List<Student>());
        SetupRepository(new List<Guardian>());
        const string child = "Nguyễn Thị Ánh";
        const string parent = "Trần Văn Đức";
        using var stream = CreateExcelStream(ws =>
        {
            ws.Cell(2, 1).Value = "HS960"; ws.Cell(2, 2).Value = child.Normalize(System.Text.NormalizationForm.FormD);
            ws.Cell(2, 3).Value = "15/05/2020"; ws.Cell(2, 4).Value = "Nữ".Normalize(System.Text.NormalizationForm.FormD);
            ws.Cell(2, 5).Value = parent.Normalize(System.Text.NormalizationForm.FormD); ws.Cell(2, 6).Value = "0901234567";
            ws.Cell(2, 7).Value = "Bố"; ws.Cell(2, 8).Value = "ph960@example.com"; ws.Cell(2, 9).Value = "Hà Nội";
        });

        var row = (await _importer.ParseExcelAsync(stream)).Data!.Single();

        row.IsValid.Should().BeTrue(string.Join("; ", row.Errors));
        row.FullName.Should().Be(child);
        row.GuardianName.Should().Be(parent);
        row.Gender.Should().Be("Nữ".Normalize(System.Text.NormalizationForm.FormD),
            "only names and addresses are converted; gender is matched in either form and saved as the fixed value");
    }

    [Fact]
    public async Task OVR16_ParseExcel_KelvinSignInTheCode_IsRefused_NotTurnedIntoK()
    {
        SetupRepository(new List<Student>());
        SetupRepository(new List<Guardian>());
        var code = "HS2026\u212A01";   // the Kelvin sign looks like "K"
        using var stream = CreateExcelStream(ws =>
        {
            ws.Cell(2, 1).Value = code; ws.Cell(2, 2).Value = "Hoc Sinh"; ws.Cell(2, 3).Value = "15/05/2020"; ws.Cell(2, 4).Value = "Nam";
            ws.Cell(2, 5).Value = "Phu Huynh"; ws.Cell(2, 6).Value = "0901234567"; ws.Cell(2, 7).Value = "Bố";
            ws.Cell(2, 8).Value = "ph961@example.com"; ws.Cell(2, 9).Value = "Hà Nội";
        });

        var row = (await _importer.ParseExcelAsync(stream)).Data!.Single();

        row.StudentCode.Should().Be(code, "a code is read as typed");
        row.IsValid.Should().BeFalse();
        row.ErrorMessage.Should().Contain("Mã học sinh");
    }

    [Fact]
    public async Task IMPF04_ParseExcel_FileFromAnEarlierTemplate_RefusedByTheHeaderCheck()
    {
        SetupRepository(new List<Student>());
        SetupRepository(new List<Guardian>());
        using var stream = CreateExcelStream(ws =>
        {
            ws.Cell(1, 6).Value = "SĐT phụ huynh (10 số) (*)";
            ws.Cell(1, 8).Value = "Email phụ huynh (*)";
            ws.Cell(1, 9).Value = "Địa chỉ thường trú (*)";
            ws.Cell(2, 1).Value = "HS950"; ws.Cell(2, 2).Value = "Hoc Sinh"; ws.Cell(2, 3).Value = "15/05/2020"; ws.Cell(2, 4).Value = "Nam";
            ws.Cell(2, 5).Value = "Phu Huynh"; ws.Cell(2, 6).Value = "0901234567"; ws.Cell(2, 7).Value = "Bố";
            ws.Cell(2, 8).Value = "ph950@example.com"; ws.Cell(2, 9).Value = "Hà Nội";
        });

        var result = await _importer.ParseExcelAsync(stream);

        // Earlier templates are not recognised any more: the header check names each column that differs
        result.Success.Should().BeFalse();
        result.Errors.Should().Contain(e => e.StartsWith("Column F")).And.Contain(e => e.StartsWith("Column H")).And.Contain(e => e.StartsWith("Column I"));
    }

    [Fact]
    public async Task UTCID11_Import_ReusesRecordByEmail_NeverByPhoneOrName()
    {
        var byEmail = new Guardian { Id = 2, FullName = "Bo B", Email = "bob@example.com" };
        var byPhone = new Guardian { Id = 3, FullName = "Ong C", PhoneNumber = "0903333333" };
        var byName = new Guardian { Id = 4, FullName = "Me A" };
        var (_, guardians, links) = SetupImport(byEmail, byPhone, byName);

        var result = await _importer.ImportStudentsAsync(new ImportStudentsConfirmDto
        {
            SchoolYearId = 1,
            ValidRows = new List<ImportStudentRowDto>
            {
                Row("HS911", "Me A"),
                Row("HS912", "Bo B", email: "BOB@example.com"),
                Row("HS913", "Ong C", phone: "0903333333")
            }
        });

        result.Data!.GuardiansReused.Should().Be(1);
        result.Data.GuardiansCreated.Should().Be(2, "the same phone number or name does not make it the same guardian");
        guardians.Should().HaveCount(5);
        byEmail.PhoneNumber.Should().Be("0901234567", "an empty field of a reused record is filled");
        links.Select(l => l.GuardianId).Should().Contain(2);
    }

    [Theory]
    [InlineData("Bo Khac", "0901234567", "Hà Nội", "MSG347")]
    [InlineData("Bo B", "0909999999", "Hà Nội", "MSG348")]
    [InlineData("Bo B", "0901234567", "Đà Nẵng", "MSG348")]
    public async Task OVR67_Import_GuardianDataDiffersFromTheStoredRecord_WholeFileRefused(string name, string phone, string address, string code)
    {
        var stored = new Guardian { Id = 2, FullName = "Bo B", Email = "bob@example.com", PhoneNumber = "0901234567", Address = "Hà Nội" };
        var (students, guardians, _) = SetupImport(stored);
        var row = Row("HS931", name, email: "bob@example.com", phone: phone);
        row.ResidentialArea = address;

        var result = await _importer.ImportStudentsAsync(new ImportStudentsConfirmDto
        {
            SchoolYearId = 1,
            ValidRows = new List<ImportStudentRowDto> { row, Row("HS932", "Me Moi", phone: "0901111111") }
        });

        result.Success.Should().BeFalse();
        students.Should().BeEmpty();
        guardians.Should().ContainSingle();
        var message = result.Data!.RowResults.First().Messages.Single(m => m.Severity == ImportSeverities.Error);
        message.Code.Should().Be(code);
        message.Text.Should().Contain("\"Bo B\"").And.NotContain("{");
    }

    [Theory]
    [InlineData("bo b", "", "HÀ NỘI")]
    [InlineData("Bo B", "0901234567", "Hà Nội ")]
    public void OVR67_SameGuardianData_IgnoringCaseSpacesAndEmptyCells_IsNoDifference(string name, string phone, string address)
    {
        var stored = new Guardian { Id = 2, FullName = "Bo B", PhoneNumber = "0901234567", Address = "Hà Nội" };

        GuardianDifferences.NameError(stored, name).Should().BeNull();
        GuardianDifferences.ValueError(stored, "SĐT phụ huynh", stored.PhoneNumber, phone).Should().BeNull();
        GuardianDifferences.ValueError(stored, "Địa chỉ thường trú", stored.Address, address).Should().BeNull();
    }

    [Fact]
    public async Task UTCID12_Import_SiblingsInOneFile_ShareOneRecord()
    {
        var (_, guardians, links) = SetupImport();

        await _importer.ImportStudentsAsync(new ImportStudentsConfirmDto
        {
            SchoolYearId = 1,
            ValidRows = new List<ImportStudentRowDto> { Row("HS921", "Tran Thi Me", "me@example.com"), Row("HS922", "Tran Thi Me", "ME@example.com") }
        });

        guardians.Should().ContainSingle();
        links.Should().HaveCount(2);
    }

    [Theory]
    [InlineData("name")]
    [InlineData("phone")]
    [InlineData("address")]
    public async Task UC09_Import_SiblingsWithDifferentGuardianData_RefuseTheWholeFile(string differs)
    {
        var (_, guardians, links) = SetupImport();
        var first = Row("HS921", "Tran Thi Me", "me@example.com");
        var second = Row("HS922", "Tran Thi Me", "me@example.com");
        first.RowNumber = 2;
        second.RowNumber = 3;
        var other = Row("HS923", "Le Van Bo");
        other.RowNumber = 4;
        if (differs == "name") second.GuardianName = "Tran Thi Khac";
        if (differs == "phone") second.GuardianPhone = "0909999999";
        if (differs == "address") second.ResidentialArea = "Da Nang";

        var result = await _importer.ImportStudentsAsync(new ImportStudentsConfirmDto
        {
            SchoolYearId = 1,
            ValidRows = new List<ImportStudentRowDto> { first, second, other }
        });

        result.Success.Should().BeFalse();
        result.Data!.SuccessCount.Should().Be(0);
        result.Data.Errors.Should().HaveCount(2);
        guardians.Should().BeEmpty();
        links.Should().BeEmpty();
    }

    [Fact]
    public async Task UTCID13_Import_EmailSharedByTwoRecords_RowSkippedWithMSG112()
    {
        var (_, guardians, _) = SetupImport(
            new Guardian { Id = 1, FullName = "A", Email = "b@example.com" },
            new Guardian { Id = 2, FullName = "B", Email = "B@example.com" });

        var result = await _importer.ImportStudentsAsync(new ImportStudentsConfirmDto
        {
            SchoolYearId = 1,
            ValidRows = new List<ImportStudentRowDto> { Row("HS931", "Nguyen Van A", "b@example.com") }
        });

        result.Data!.SuccessCount.Should().Be(0);
        result.Data.SkippedCount.Should().Be(1);
        result.Data.Errors.Should().ContainSingle().Which.Should().Contain(SystemMessages.MSG112.Content);
        guardians.Should().HaveCount(2);
        StudentRepoMock.Verify(r => r.AddAsync(It.IsAny<Student>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UC09A2_Import_FillingTheEmptyPhoneOfAReusedGuardian_AlsoFillsTheAccount()
    {
        var guardian = new Guardian { Id = 2, UserId = 50, FullName = "Bo B", Email = "bob@example.com" };
        var account = new User { Id = 50, FullName = "Bo B", Email = "bob@example.com" };
        SetupImport(guardian);
        UserRepoMock.Setup(r => r.GetByIdAsync(50, It.IsAny<CancellationToken>())).ReturnsAsync(account);

        var result = await _importer.ImportStudentsAsync(new ImportStudentsConfirmDto
        {
            SchoolYearId = 1,
            ValidRows = new List<ImportStudentRowDto> { Row("HS921", "Bo B", phone: "0901234567", email: "bob@example.com") }
        });

        result.Data!.GuardiansReused.Should().Be(1);
        guardian.PhoneNumber.Should().Be("0901234567");
        account.PhoneNumber.Should().Be("0901234567");
    }

    [Fact]
    public async Task UTCID14_ParseExcel_PreviewShowsNewReusedConflictAndEligibility()
    {
        SetupRepository(new List<Student>());
        SetupRepository(new List<Guardian>
        {
            new() { Id = 1, FullName = "Co San", Email = "cosan@example.com", UserId = 50 },
            new() { Id = 2, FullName = "Trung Mot", Email = "trung@example.com" },
            new() { Id = 3, FullName = "Trung Hai", Email = "TRUNG@example.com" }
        });
        using var stream = CreateExcelStream(ws =>
        {
            void Put(int r, string code, string guardian, string email, string phone = "0901234567")
            {
                ws.Cell(r, 1).Value = code; ws.Cell(r, 2).Value = "Hoc Sinh"; ws.Cell(r, 3).Value = "15/05/2020"; ws.Cell(r, 4).Value = "Nam";
                ws.Cell(r, 5).Value = guardian; ws.Cell(r, 6).Value = phone;
                ws.Cell(r, 7).Value = "Bố"; ws.Cell(r, 8).Value = email; ws.Cell(r, 9).Value = "Hà Nội";
            }
            Put(2, "HS941", "Moi Mot", "moi@example.com");          // new, eligible
            Put(3, "HS942", "Moi Mot", "moi@example.com");          // sibling: reuses the record of row 2
            Put(4, "HS943", "Co San", "cosan@example.com");         // reused, already has an account
            Put(5, "HS944", "Xung Dot", "trung@example.com");       // conflict: two records share the email
            Put(6, "HS945", "Khong Email", "");                     // phone only: valid (OVR-15), new record, no account
            Put(7, "HS946", "Sai Email", "khong-phai-email");       // invalid email
            Put(8, "HS947", "Khong Lien He", "", phone: "");        // neither phone nor email -> invalid
        });

        var rows = (await _importer.ParseExcelAsync(stream)).Data!;

        rows[0].GuardianMatch.Should().Be("New"); rows[0].GuardianEligibleForAccount.Should().BeTrue();
        rows[1].GuardianMatch.Should().Be("Reused");
        rows[2].GuardianMatch.Should().Be("Reused"); rows[2].GuardianEligibleForAccount.Should().BeFalse();
        rows[3].GuardianMatch.Should().Be("Conflict"); rows[3].IsValid.Should().BeFalse();
        rows[4].IsValid.Should().BeTrue(); rows[4].GuardianMatch.Should().Be("New"); rows[4].GuardianEligibleForAccount.Should().BeFalse();
        rows[5].IsValid.Should().BeFalse(); rows[5].ErrorMessage.Should().Contain("Email");
        rows[6].IsValid.Should().BeFalse(); rows[6].ErrorMessage.Should().Contain("cần ít nhất một");
    }

    [Fact]
    public async Task SC01_SC02_ParseExcel_RejectsInvalidDobFutureAgeGenderPhoneAndCode()
    {
        var schoolYear = new SchoolYear { Id = 1, YearName = "2026-2027", StartDate = new DateTime(2026, 9, 1), EndDate = new DateTime(2027, 5, 31), IsActive = true };
        ClassRepoMock.Setup(r => r.GetActiveSchoolYearAsync(It.IsAny<CancellationToken>())).ReturnsAsync(schoolYear);
        ClassRepoMock.Setup(r => r.GetClassesBySchoolYearAsync(1, null, null, It.IsAny<CancellationToken>()))
            .ReturnsAsync(new List<Class> { new() { Id = 10, ClassName = "1B", Grade = 1, Capacity = 35, SchoolYear = schoolYear } });
        SetupRepository(new List<Student>());
        SetupRepository(new List<Guardian>());

        using var stream = CreateExcelStream(ws =>
        {
            void PutFull(int r, string code, string name, string dob, string gender, string gName, string phone, string rel, string email, string addr)
            {
                ws.Cell(r, 1).Value = code; ws.Cell(r, 2).Value = name; ws.Cell(r, 3).Value = dob; ws.Cell(r, 4).Value = gender;
                ws.Cell(r, 5).Value = gName; ws.Cell(r, 6).Value = phone; ws.Cell(r, 7).Value = rel;
                ws.Cell(r, 8).Value = email; ws.Cell(r, 9).Value = addr;
            }
            // Valid dd/MM/yyyy -> must NOT swap day/month; the name is kept as typed
            PutFull(2, "HS2401", "Nguyen Van An", "01/06/2020", "Nam", "Nguyen Van Bo", "0901234567", "Bố", "bo@example.com", "Hà Nội");
            // Invalid DOB "abc"
            PutFull(3, "HS2402", "Tran Thi B", "abc", "Nữ", "Tran Van Bo", "0901234568", "Bố", "bo2@example.com", "Hà Nội");
            // Future DOB 2030
            PutFull(4, "HS2403", "Le Van C", "01/06/2030", "Nam", "Le Van Bo", "0901234569", "Bố", "bo3@example.com", "Hà Nội");
            // Underage 3yo (2023): OVR-23 (BR-79) a warning to acknowledge, not an error
            PutFull(5, "HS2404", "Pham Thi D", "01/06/2023", "Nữ", "Pham Van Bo", "0901234570", "Bố", "bo4@example.com", "Hà Nội");
            // Gender "Khác"
            PutFull(6, "HS2405", "Hoang Van E", "15/03/2020", "Khác", "Hoang Van Bo", "0901234571", "Bố", "bo5@example.com", "Hà Nội");
            // Bad phone "12345"
            PutFull(7, "HS2406", "Do Thi F", "20/04/2020", "Nữ", "Do Van Bo", "12345", "Bố", "bo6@example.com", "Hà Nội");
            // Code not starting with HS
            PutFull(8, "ABC007", "Bui Van G", "15/03/2020", "Nam", "Bui Van Bo", "0901234572", "Bố", "bo7@example.com", "Hà Nội");
            // dd-MM-yyyy dash format must fail
            PutFull(9, "HS2408", "Ngo Van K", "15-03-2020", "Nam", "Ngo Van Bo", "0901234573", "Bố", "bo8@example.com", "Hà Nội");
            // Invalid email must fail
            PutFull(10, "HS2409", "Vu Van L", "15/03/2020", "Nam", "Vu Van Bo", "0901234574", "Bố", "bo9-at-example.com", "Hà Nội");
            // Invalid relationship "Ông" must fail
            PutFull(11, "HS2410", "Dang Thi M", "15/03/2020", "Nữ", "Dang Van Ong", "0901234575", "Ông", "ong@example.com", "Hà Nội");
            // Missing ResidentialArea must fail
            PutFull(12, "HS2411", "Ly Thi N", "15/03/2020", "Nữ", "Ly Thi Me", "0901234576", "Mẹ", "me@example.com", "");
        });

        var result = await _importer.ParseExcelAsync(stream);
        result.Success.Should().BeTrue();
        var rows = result.Data!;

        rows[0].IsValid.Should().BeTrue();
        rows[0].FullName.Should().Be("Nguyen Van An", "values are kept as typed, never re-capitalized");
        rows[0].DateOfBirth.Should().Be("2020-06-01"); // 01/06/2020 must be June 1, NOT Jan 6!
        rows[1].IsValid.Should().BeFalse(); // abc
        rows[2].IsValid.Should().BeFalse(); // 2030 future
        rows[3].IsValid.Should().BeTrue(); // 3 years old: valid, with the age warning MSG98 (OVR-23, BR-79)
        rows[3].HasAgeWarning.Should().BeTrue();
        rows[3].Outcome.Should().Be(ImportRowOutcomes.Warning);
        rows[3].Messages.Should().ContainSingle(m => m.Code == SystemMessages.MSG98.Code && m.Text.Contains("3 tuổi"));
        rows[4].IsValid.Should().BeFalse(); // Khác
        rows[5].IsValid.Should().BeFalse(); // 12345 phone
        rows[6].IsValid.Should().BeFalse(); // ABC007 not starting with HS
        rows[7].IsValid.Should().BeFalse(); // dd-MM-yyyy rejected
        rows[8].IsValid.Should().BeFalse(); // invalid email rejected
        rows[9].IsValid.Should().BeFalse(); // relationship Ông rejected
        rows[10].IsValid.Should().BeFalse(); // missing ResidentialArea rejected
    }

    [Fact]
    public async Task ImportStudents_MoreThan5000Rows_FailsWithMSG01()
    {
        var dto = new ImportStudentsConfirmDto
        {
            ValidRows = Enumerable.Range(1, 5001)
                .Select(i => new ImportStudentRowDto { RowNumber = i + 1, StudentCode = $"HS{i:D5}", FullName = "Hoc Sinh", IsValid = true })
                .ToList()
        };

        var result = await _importer.ImportStudentsAsync(dto, 1);

        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG01.Code);
    }

    #endregion

    #region Import values checked as typed, every error reported

    [Fact]
    public async Task Rule_Import_StoresValuesAsTyped_TrimmedOnly()
    {
        var (_, guardians, _) = SetupImport();
        var row = Row("HS952", " Lê Văn Bố ", email: " leb@example.com ");
        row.FullName = "Nguyễn Văn An";

        await _importer.ImportStudentsAsync(new ImportStudentsConfirmDto { SchoolYearId = 1, ValidRows = new List<ImportStudentRowDto> { row } });

        var g = guardians.Should().ContainSingle().Subject;
        g.Email.Should().Be("leb@example.com", "trimmed only");
        g.FullName.Should().Be("Lê Văn Bố", "trimmed only");
        StudentRepoMock.Verify(r => r.AddAsync(It.Is<Student>(st => st.FullName == "Nguyễn Văn An" && st.StudentCode == "HS952"), It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task Rule_Import_ConfirmReportsEveryErrorOfARow()
    {
        SetupImport();
        var row = Row("hs955", "Le  Van Bo", email: "not-an-email", phone: "12345");
        row.Gender = "nam";
        row.Relationship = "Cha";

        var result = await _importer.ImportStudentsAsync(new ImportStudentsConfirmDto { SchoolYearId = 1, ValidRows = new List<ImportStudentRowDto> { row } });

        var error = result.Data!.Errors.Should().ContainSingle().Subject;
        error.Should().Contain("Mã học sinh 'hs955'")
            .And.Contain("Giới tính 'nam'")
            .And.Contain("khoảng trắng")
            .And.Contain("Quan hệ 'Cha'")
            .And.Contain(SystemMessages.MSG122.Content)
            .And.Contain(SystemMessages.MSG123.Content);
    }

    [Fact]
    public async Task Rule_ParseExcel_EveryErrorListed_NothingChangedToPass()
    {
        SetupRepository(new List<Student>());
        using var stream = CreateExcelStream(ws =>
        {
            void Student(int r, string code)
            {
                ws.Cell(r, 1).Value = code;
                ws.Cell(r, 2).Value = "Nguyễn Văn An";
                ws.Cell(r, 3).Value = "15/05/2020";
                ws.Cell(r, 4).Value = "Nam";
                ws.Cell(r, 5).Value = "Nguyễn Văn Nam";
                ws.Cell(r, 6).Value = "0912345678";
                ws.Cell(r, 7).Value = "Bố";
                ws.Cell(r, 8).Value = $"{code.ToLowerInvariant()}@example.com";
                ws.Cell(r, 9).Value = "Hà Nội";
            }
            Student(2, "HS961");                           // valid
            Student(5, "HS964");
            ws.Cell(5, 6).Value = 912345678;               // phone as a number cell: the leading zero is gone
            Student(7, "hs966");                           // several errors in one row: all of them are listed
            ws.Cell(7, 4).Value = "nam";
            ws.Cell(7, 7).Value = "";
            ws.Cell(7, 9).Value = "";
        });

        var rows = (await _importer.ParseExcelAsync(stream)).Data!;

        var valid = rows.Single(r => r.StudentCode == "HS961");
        valid.IsValid.Should().BeTrue();
        valid.Errors.Should().BeEmpty();

        rows.Single(r => r.StudentCode == "HS964").Errors.Should().ContainSingle().Which.Should().Contain("SĐT phụ huynh").And.Contain("dạng số");

        var many = rows.Single(r => r.StudentCode == "hs966");
        many.IsValid.Should().BeFalse();
        many.Errors.Should().HaveCount(4);
        many.Errors.Should().Contain(e => e.Contains("Mã học sinh 'hs966'"));
        many.Errors.Should().Contain(e => e.Contains("Giới tính 'nam'"));
        many.Errors.Should().Contain(e => e.Contains("Thiếu Quan hệ"));
        many.Errors.Should().Contain(e => e.Contains("Thiếu địa chỉ thường trú"));
        many.ErrorMessage.Should().Be(string.Join(" ", many.Errors));
    }

    [Fact]
    public async Task Rule_Template_CodeAndPhoneColumnsAreText()
    {
        var bytes = await _importer.GenerateExcelTemplateAsync();

        using var workbook = new XLWorkbook(new MemoryStream(bytes));
        var ws = workbook.Worksheet(1);
        foreach (var column in new[] { 1, 6 })
        {
            ws.Column(column).Style.NumberFormat.Format.Should().Be("@", $"column {column} keeps leading zeros");
        }
        ws.Cell(2, 6).GetString().Should().StartWith("0");
    }

    [Fact]
    public async Task Rule_Template_HasNoGuardianIdNumberColumn()
    {
        var bytes = await _importer.GenerateExcelTemplateAsync();

        using var workbook = new XLWorkbook(new MemoryStream(bytes));
        var headers = workbook.Worksheet(1).Row(1).CellsUsed().Select(c => c.GetString()).ToList();
        headers.Should().HaveCount(9);
        headers.Should().NotContain(h => h.Contains("CCCD") || h.Contains("CMND"));
        headers[6].Should().StartWith("Quan hệ");
    }

    [Fact]
    public async Task IMPF04_ParseExcel_OldTemplateWithIdNumberColumn_RefusedByTheHeaderCheck()
    {
        SetupRepository(new List<Student>());
        using var stream = CreateExcelStream(ws =>
        {
            ws.Cell(1, 7).Value = "CCCD phụ huynh (12 số) (*)";
            ws.Cell(2, 1).Value = "HS971";
        });

        var result = await _importer.ParseExcelAsync(stream);

        result.Success.Should().BeFalse();
        result.Errors.Should().Contain(e => e.StartsWith("Column G") && e.Contains("CCCD"));
        result.Errors.Should().NotContain(e => e.Contains("mẫu cũ"), "earlier templates have no reason of their own");
    }

    #endregion

    #region Review fixes: header check, address length, client data at confirm (IMP-F04, IMP-S12, IMP-G08)

    private static void WriteValidRow(IXLWorksheet ws, int r, string code)
    {
        ws.Cell(r, 1).Value = code;
        ws.Cell(r, 2).Value = "Nguyễn Văn An";
        ws.Cell(r, 3).Value = "15/05/2019";
        ws.Cell(r, 4).Value = "Nam";
        ws.Cell(r, 5).Value = "Nguyễn Văn Nam";
        ws.Cell(r, 6).Value = "0912345678";
        ws.Cell(r, 7).Value = "Bố";
        ws.Cell(r, 8).Value = $"{code.ToLowerInvariant()}@example.com";
        ws.Cell(r, 9).Value = "Số 12 Phố Huế, Hà Nội";
    }

    [Fact]
    public async Task IMPF04_ParseExcel_SwappedNameColumns_FileRefusedBeforeAnyRowIsRead()
    {
        SetupRepository(new List<Student>());
        using var stream = CreateExcelStream(ws =>
        {
            ws.Cell(1, 2).Value = "Họ tên phụ huynh (*)";
            ws.Cell(1, 5).Value = "Họ và tên (*)";
            WriteValidRow(ws, 2, "HS981");
        });

        var result = await _importer.ParseExcelAsync(stream);

        result.Success.Should().BeFalse("the student would be imported under the parent's name");
        result.Code.Should().Be(SystemMessages.MSG41.Code);
        result.Errors.Should().Contain(e => e.StartsWith("Column B") && e.Contains("đổi thứ tự"));
        result.Errors.Should().Contain(e => e.StartsWith("Column E") && e.Contains("đổi thứ tự"));
        result.Errors.Should().Contain(e => e.Contains("Mẫu Excel mới nhất"));
    }

    [Fact]
    public async Task IMPF04_ParseExcel_TemplateHeadersAndShortLabels_Accepted()
    {
        SetupRepository(new List<Student>());
        var template = await _importer.GenerateExcelTemplateAsync();
        using var templateBook = new XLWorkbook(new MemoryStream(template));
        var headers = templateBook.Worksheet(1).Row(1).CellsUsed().Select(c => c.GetString()).ToList();

        using var stream = CreateExcelStream(ws =>
        {
            for (var c = 0; c < headers.Count; c++) ws.Cell(1, c + 1).Value = headers[c];
            ws.Cell(1, 2).Value = "  họ và tên  "; // short label, other case, spaces around
            WriteValidRow(ws, 2, "HS982");
        });

        var result = await _importer.ParseExcelAsync(stream);

        result.Success.Should().BeTrue(string.Join(" | ", result.Errors ?? new List<string>()));
        result.Data.Should().ContainSingle();
    }

    [Fact]
    public async Task IMPF04_ParseExcel_MissingAndExtraColumns_EachNamed()
    {
        SetupRepository(new List<Student>());
        using var stream = CreateExcelStream(ws =>
        {
            ws.Cell(1, 9).Value = "";
            ws.Cell(1, 10).Value = "Ghi chú";
            WriteValidRow(ws, 2, "HS983");
        });

        var result = await _importer.ParseExcelAsync(stream);

        result.Success.Should().BeFalse();
        result.Errors.Should().Contain(e => e.StartsWith("Column I thiếu tiêu đề") && e.Contains("Địa chỉ thường trú"));
        result.Errors.Should().Contain(e => e.StartsWith("Column J") && e.Contains("'Ghi chú'"));
    }

    [Fact]
    public async Task IMPF04_ParseExcel_RenamedColumn_Refused()
    {
        SetupRepository(new List<Student>());
        using var stream = CreateExcelStream(ws =>
        {
            ws.Cell(1, 6).Value = "Số điện thoại";
            WriteValidRow(ws, 2, "HS984");
        });

        var result = await _importer.ParseExcelAsync(stream);

        result.Success.Should().BeFalse();
        result.Errors.Should().Contain(e => e.StartsWith("Column F") && e.Contains("'Số điện thoại'") && e.Contains("SĐT phụ huynh"));
    }

    [Fact]
    public async Task IMPF_ParseExcel_UnreadableFile_NoExceptionTextShown()
    {
        using var stream = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("not a workbook"));

        var result = await _importer.ParseExcelAsync(stream);

        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG41.Code);
        result.Errors.Should().ContainSingle().Which.Should().StartWith("Không đọc được Excel file");
    }

    [Fact]
    public async Task IMPF_ParseExcel_HeaderOnly_MSG115()
    {
        SetupRepository(new List<Student>());
        using var stream = CreateExcelStream(_ => { });

        var result = await _importer.ParseExcelAsync(stream);

        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG115.Code);
    }

    [Theory]
    [InlineData(200, true)]
    [InlineData(201, false)]
    [InlineData(250, false)]
    public async Task IMPS12_Import_AddressLength_IsTheColumnLength200(int length, bool imported)
    {
        SetupImport();
        var row = Row("HS985", "Le Van Bo");
        row.ResidentialArea = new string('a', length);

        var result = await _importer.ImportStudentsAsync(new ImportStudentsConfirmDto { SchoolYearId = 1, ValidRows = new List<ImportStudentRowDto> { row } });

        // A too-long address is a row error with its reason (OVR-13: the file is then refused as a whole, no database error)
        result.Success.Should().Be(imported);
        result.Data!.SuccessCount.Should().Be(imported ? 1 : 0);
        if (!imported)
        {
            result.Data.Errors.Should().ContainSingle().Which.Should().Contain("không được vượt quá 200 ký tự");
        }
    }

    [Fact]
    public async Task IMPG08_Import_SpecialNeedsFromTheClient_Ignored()
    {
        SetupImport();
        var row = Row("HS986", "Le Van Bo");
        row.IsSpecialNeeds = true;
        row.SpecialNeedsNotes = new string('x', 5000);

        var result = await _importer.ImportStudentsAsync(new ImportStudentsConfirmDto { SchoolYearId = 1, ValidRows = new List<ImportStudentRowDto> { row } });

        result.Data!.SuccessCount.Should().Be(1);
        StudentRepoMock.Verify(r => r.AddAsync(It.Is<Student>(st => st.StudentCode == "HS986" && !st.IsSpecialNeeds && st.SpecialNeedsNotes == null),
            It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task IMPG08_Import_ClientFlagsNotTrusted_EveryRowChecked_OneBadRowRefusesTheFile()
    {
        SetupImport();
        var flaggedInvalidButValid = Row("HS987", "Le Van Bo");
        flaggedInvalidButValid.IsValid = false;
        var flaggedValidButInvalid = Row("HS988", "Le Van Ba");
        flaggedValidButInvalid.GuardianPhone = "123";
        flaggedValidButInvalid.RowNumber = 3;

        var result = await _importer.ImportStudentsAsync(new ImportStudentsConfirmDto
        {
            SchoolYearId = 1,
            ValidRows = new List<ImportStudentRowDto> { flaggedInvalidButValid, flaggedValidButInvalid }
        });

        // The server's own check finds the bad row whatever the flags say; OVR-13: nothing is imported
        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG49.Code);
        result.Data!.TotalRows.Should().Be(2);
        result.Data.SuccessCount.Should().Be(0);
        result.Data.Errors.Should().ContainSingle().Which.Should().StartWith("Row 3:");
        StudentRepoMock.Verify(r => r.AddAsync(It.IsAny<Student>(), It.IsAny<CancellationToken>()), Times.Never);
        UnitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task IMPR_Import_SaveFails_RolledBackWithoutExceptionText()
    {
        SetupImport();
        UnitOfWorkMock.Setup(u => u.SaveChangesAsync(It.IsAny<CancellationToken>()))
            .ThrowsAsync(new InvalidOperationException("String or binary data would be truncated in table 'Students'"));

        var result = await _importer.ImportStudentsAsync(new ImportStudentsConfirmDto { SchoolYearId = 1, ValidRows = new List<ImportStudentRowDto> { Row("HS989", "Le Van Bo") } });

        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG50.Code);
        result.Errors.Should().NotContain(e => e.Contains("truncated"));
        UnitOfWorkMock.Verify(u => u.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task IMPR_Import_Refused_EveryRowSaysWhyNothingWasImported()
    {
        SetupImport();
        var ok = Row("HS990", "Le Van Bo");
        var bad = Row("HS991", "Le Van Ba", phone: "123");
        bad.RowNumber = 3;

        var result = await _importer.ImportStudentsAsync(new ImportStudentsConfirmDto { SchoolYearId = 1, ValidRows = new List<ImportStudentRowDto> { ok, bad } });

        result.Message.Should().Be(ImportTexts.NothingImported(1));
        result.Data!.RowResults.Should().HaveCount(2).And.OnlyContain(r => !r.Imported);
        result.Data.RowResults.Single(r => r.RowNumber == 2).Messages.Should().ContainSingle()
            .Which.Text.Should().Be(ImportTexts.ValidButNotImported);
        var refused = result.Data.RowResults.Single(r => r.RowNumber == 3);
        refused.Messages.Should().Contain(m => m.Severity == ImportSeverities.Error && m.Column == "SĐT phụ huynh");
        refused.Messages.Last().Text.Should().Be(ImportTexts.RowNotImported);
    }

    [Fact]
    public async Task IMPR_Import_AllValid_EveryRowGetsItsResult()
    {
        SetupImport();

        var result = await _importer.ImportStudentsAsync(new ImportStudentsConfirmDto
        {
            SchoolYearId = 1,
            ValidRows = new List<ImportStudentRowDto> { Row("HS992", "Le Van Bo"), Row("HS993", "Le Van Ba") }
        });

        result.Success.Should().BeTrue();
        result.Data!.RowResults.Should().HaveCount(2).And.OnlyContain(r => r.Imported);
        result.Data.RowResults.First().Messages.Should().ContainSingle().Which.Text.Should().Be("Đã nhập học sinh; tạo hồ sơ phụ huynh mới.");
    }

    #endregion

    #region OVR-13: update only

    private static Student Stored(int id, string code) => new()
    {
        Id = id, StudentCode = code, FullName = "Nguyễn Văn An", DateOfBirth = new DateTime(2019, 5, 15), Gender = "Nam",
        ResidentialArea = "Hà Nội", Status = "Active"
    };

    [Fact]
    public async Task OVR13_ParseUpdate_ChangesListed_EmptyMeansNoChange_UnknownCodeRefused()
    {
        SetupRepository(new List<Student> { Stored(1, "HS801"), Stored(2, "HS802") });
        using var stream = CreateExcelStream(ws =>
        {
            ws.Cell(2, 1).Value = "HS801"; ws.Cell(2, 2).Value = "Nguyễn Văn Bình"; ws.Cell(2, 9).Value = "Đà Nẵng";
            ws.Cell(3, 1).Value = "HS802";                                     // nothing filled: no change
            ws.Cell(4, 1).Value = "HS899"; ws.Cell(4, 2).Value = "Trần Thị Lan"; // not in SAWP
            ws.Cell(5, 1).Value = "HS802"; ws.Cell(5, 5).Value = "Nguyễn Văn Nam"; // the student has no guardian to change
        });

        var rows = (await _importer.ParseExcelAsync(stream, ImportModes.Update)).Data!;

        rows[0].Outcome.Should().Be(ImportRowOutcomes.Update);
        rows[0].Messages.Should().Contain(m => m.Column == "Họ và tên" && m.Text == "'Nguyễn Văn An' → 'Nguyễn Văn Bình'");
        rows[0].Messages.Should().Contain(m => m.Column == "Địa chỉ thường trú" && m.Text == "'Hà Nội' → 'Đà Nẵng'");
        rows[1].Outcome.Should().Be(ImportRowOutcomes.NoChange);
        rows[2].Outcome.Should().Be(ImportRowOutcomes.Error);
        rows[2].Errors.Should().ContainSingle().Which.Should().Contain("chưa có trong SAWP");
        rows[3].Outcome.Should().Be(ImportRowOutcomes.Error, "the same code twice in the file");
        rows[3].Messages.Should().Contain(m => m.Severity == ImportSeverities.Error && m.Text.Contains("chưa có người giám hộ chính"));
    }

    [Fact]
    public async Task OVR13_ConfirmUpdate_AppliesOnlyTheFilledFields_AuditPerStudent()
    {
        var student = Stored(1, "HS801");
        var studentRepo = SetupRepository(new List<Student> { student });
        SetupRepository(new List<Guardian>());
        var row = new ImportStudentRowDto { RowNumber = 2, StudentCode = "HS801", FullName = "Nguyễn Văn Bình", DateOfBirth = "", Gender = "" };

        var result = await _importer.ImportStudentsAsync(new ImportStudentsConfirmDto
        {
            Mode = ImportModes.Update, ValidRows = new List<ImportStudentRowDto> { row, new() { RowNumber = 3, StudentCode = "HS801" } }
        }, 10);

        result.Success.Should().BeFalse("HS801 appears twice: the file is refused and nothing changes");
        student.FullName.Should().Be("Nguyễn Văn An");

        result = await _importer.ImportStudentsAsync(new ImportStudentsConfirmDto
        {
            Mode = ImportModes.Update, ValidRows = new List<ImportStudentRowDto> { row }
        }, 10);

        result.Success.Should().BeTrue();
        result.Data!.SuccessCount.Should().Be(1);
        student.FullName.Should().Be("Nguyễn Văn Bình");
        student.DateOfBirth.Should().Be(new DateTime(2019, 5, 15), "an empty cell means no change");
        student.ResidentialArea.Should().Be("Hà Nội");
        studentRepo.Verify(r => r.UpdateAsync(student, It.IsAny<CancellationToken>()), Times.Once);
        AuditServiceMock.Verify(a => a.LogActionAsync(10, AuditActions.StudentUpdate, nameof(Student), "1",
            It.IsAny<object>(), It.IsAny<object>(), null, It.IsAny<CancellationToken>()), Times.Once);
        result.Data.RowResults.Single().Messages.Last().Text.Should().Be("Đã cập nhật học sinh.");
    }

    [Fact]
    public async Task OVR13_ConfirmUpdate_UnknownCode_NothingSaved()
    {
        var student = Stored(1, "HS801");
        SetupRepository(new List<Student> { student });
        SetupRepository(new List<Guardian>());

        var result = await _importer.ImportStudentsAsync(new ImportStudentsConfirmDto
        {
            Mode = ImportModes.Update,
            ValidRows = new List<ImportStudentRowDto>
            {
                new() { RowNumber = 2, StudentCode = "HS801", FullName = "Nguyễn Văn Bình" },
                new() { RowNumber = 3, StudentCode = "HS899", FullName = "Trần Thị Lan" }
            }
        }, 10);

        result.Success.Should().BeFalse();
        result.Message.Should().Be(ImportTexts.NothingImported(1));
        student.FullName.Should().Be("Nguyễn Văn An");
        UnitOfWorkMock.Verify(u => u.BeginTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task OVR13_ConfirmNew_ExistingCode_NothingSaved()
    {
        SetupImport();
        SetupRepository(new List<Student> { Stored(1, "HS801") });

        var result = await _importer.ImportStudentsAsync(new ImportStudentsConfirmDto
        {
            SchoolYearId = 1, Mode = ImportModes.New,
            ValidRows = new List<ImportStudentRowDto> { Row("HS801", "Le Van Bo"), Row("HS802", "Le Van Ba") }
        });

        result.Success.Should().BeFalse("new only: an existing code refuses the row, and the file is refused as a whole");
        result.Data!.Errors.Should().ContainSingle().Which.Should().Contain("đã tồn tại");
        StudentRepoMock.Verify(r => r.AddAsync(It.IsAny<Student>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    #endregion

    #region Manual test data: docs/CAPSTONE_TEST_DOCS/import_test_cases.yaml (generated into Excel, never committed)

    private static Dictionary<object, object> LoadImportTestCases()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir != null && !File.Exists(Path.Combine(dir.FullName, "docs", "CAPSTONE_TEST_DOCS", "import_test_cases.yaml")))
        {
            dir = dir.Parent;
        }
        dir.Should().NotBeNull("the test runs inside the repository, which holds docs/CAPSTONE_TEST_DOCS/import_test_cases.yaml");
        var yaml = File.ReadAllText(Path.Combine(dir!.FullName, "docs", "CAPSTONE_TEST_DOCS", "import_test_cases.yaml"));
        return new YamlDotNet.Serialization.DeserializerBuilder().Build().Deserialize<Dictionary<object, object>>(yaml);
    }

    private static List<Dictionary<object, object>> Maps(object list) =>
        ((List<object>)list).Cast<Dictionary<object, object>>().ToList();

    [Fact]
    public async Task ImportTestCasesYaml_ColumnsAreTheAppTemplate()
    {
        var headers = Maps(LoadImportTestCases()["columns"]).Select(c => (string)c["header"]).ToList();

        using var workbook = new XLWorkbook(new MemoryStream(await _importer.GenerateExcelTemplateAsync()));
        var template = workbook.Worksheet(1).Row(1).CellsUsed().Select(c => c.GetString()).ToList();

        headers.Should().Equal(template, "make_import_test_files.py must write the same columns as the app's template");
    }

    [Fact]
    public async Task ImportTestCasesYaml_EveryRowGetsItsExpectedPreviewResult()
    {
        var cases = LoadImportTestCases();
        var keys = Maps(cases["columns"]).Select(c => (string)c["key"]).ToList();
        var headers = Maps(cases["columns"]).Select(c => (string)c["header"]).ToList();
        var schoolYear = new SchoolYear { Id = 1, YearName = "2026-2027", StartDate = new DateTime(2026, 9, 1), EndDate = new DateTime(2027, 5, 31), IsActive = true };
        ClassRepoMock.Setup(r => r.GetActiveSchoolYearAsync(It.IsAny<CancellationToken>())).ReturnsAsync(schoolYear);
        ClassRepoMock.Setup(r => r.GetClassesBySchoolYearAsync(1, null, null, It.IsAny<CancellationToken>())).ReturnsAsync(new List<Class>());

        foreach (var file in Maps(cases["files"]))
        {
            var name = (string)file["name"];
            var baseRow = file.TryGetValue("base", out var b) && b != null ? (Dictionary<object, object>)b : new Dictionary<object, object>();
            var rows = Maps(file["rows"]).Select(r => baseRow.Concat(r).GroupBy(kv => kv.Key).ToDictionary(g => g.Key, g => g.Last().Value)).ToList();

            SetupRepository(new List<Student>());
            SetupRepository(new List<Guardian>());
            var workbook = new XLWorkbook();
            var ws = workbook.Worksheets.Add("DanhSachHocSinh");
            for (var c = 0; c < headers.Count; c++) ws.Cell(1, c + 1).Value = headers[c];
            for (var r = 0; r < rows.Count; r++)
            {
                for (var c = 0; c < keys.Count; c++)
                {
                    ws.Cell(r + 2, c + 1).Value = rows[r].TryGetValue(keys[c], out var v) ? v?.ToString() ?? "" : "";
                }
            }
            using var stream = new MemoryStream();
            workbook.SaveAs(stream);
            stream.Position = 0;

            var parsed = (await _importer.ParseExcelAsync(stream)).Data!;

            parsed.Should().HaveCount(rows.Count, name);
            for (var r = 0; r < rows.Count; r++)
            {
                var actual = parsed.Single(p => p.RowNumber == r + 2);
                var because = $"{name}, row {r + 2} ({actual.StudentCode})";
                var expect = rows[r]["expect"];
                if (expect is string s && s == "valid")
                {
                    actual.IsValid.Should().BeTrue(because);
                    actual.IsDuplicate.Should().BeFalse(because);
                    actual.HasAgeWarning.Should().BeFalse(because);
                    actual.Errors.Should().BeEmpty(because);
                    continue;
                }
                var e = (Dictionary<object, object>)expect;
                if (e.ContainsKey("age_warning"))
                {
                    actual.IsValid.Should().BeTrue(because);
                    actual.HasAgeWarning.Should().BeTrue(because);
                }
                else if (e.ContainsKey("duplicate"))
                {
                    actual.IsDuplicate.Should().BeTrue(because);
                }
                else
                {
                    var expected = ((List<object>)e["errors"]).Cast<string>().ToList();
                    actual.IsValid.Should().BeFalse(because);
                    actual.Errors.Should().HaveCount(expected.Count, because);
                    foreach (var text in expected)
                    {
                        actual.Errors.Should().Contain(err => err.Contains(text), because);
                    }
                }
            }
        }
    }

    #endregion

    #region Per-row result model and invalid-rows workbook (import redesign, designs A and B)

    [Fact]
    public async Task Rule_Preview_OutcomeAndMessagesNameColumnValueAndCode()
    {
        SetupRepository(new List<Student>());
        SetupRepository(new List<Guardian> { new() { Id = 1, FullName = "Ten Khac", Email = "reused@example.com" } });
        var schoolYear = new SchoolYear { Id = 1, YearName = "2026-2027", StartDate = new DateTime(2026, 9, 1), IsActive = true };
        ClassRepoMock.Setup(r => r.GetActiveSchoolYearAsync(It.IsAny<CancellationToken>())).ReturnsAsync(schoolYear);
        ClassRepoMock.Setup(r => r.GetClassesBySchoolYearAsync(1, null, null, It.IsAny<CancellationToken>())).ReturnsAsync(new List<Class>());
        using var stream = CreateExcelStream(ws =>
        {
            void Put(int r, string code, string dob, string guardian, string phone, string email)
            {
                ws.Cell(r, 1).Value = code; ws.Cell(r, 2).Value = "Hoc Sinh"; ws.Cell(r, 3).Value = dob; ws.Cell(r, 4).Value = "Nam";
                ws.Cell(r, 5).Value = guardian; ws.Cell(r, 6).Value = phone; ws.Cell(r, 7).Value = "Mẹ";
                ws.Cell(r, 8).Value = email; ws.Cell(r, 9).Value = "Hà Nội";
            }
            Put(2, "HS981", "15/05/2020", "Me Moi", "0901234567", "moi@example.com");          // Create
            Put(3, "HS982", "15/05/2020", "Me Dung Lai", "0901234567", "reused@example.com");  // another name than the record: Error
            Put(4, "HS983", "15/05/2009", "Me Lon", "0901234567", "lon@example.com");          // age 17: Warning (MSG98)
            Put(5, "HS984", "15/05/2020", "Me Loi", "12345", "loi@example.com");               // Error
            Put(6, "HS981", "15/05/2020", "Me Trung", "0901234567", "trung@example.com");      // Duplicate in the file
        });

        var rows = (await _importer.ParseExcelAsync(stream)).Data!;

        rows[0].Outcome.Should().Be(ImportRowOutcomes.Create);
        rows[0].Messages.Should().BeEmpty();
        rows[1].Outcome.Should().Be(ImportRowOutcomes.Error, "the email belongs to a guardian with another name (OVR-67)");
        rows[1].Messages.Single().Should().BeEquivalentTo(new { Severity = ImportSeverities.Error, Column = "Họ tên phụ huynh", Code = "MSG347" },
            o => o.ExcludingMissingMembers());
        rows[2].Outcome.Should().Be(ImportRowOutcomes.Warning);
        rows[2].Messages.Single().Column.Should().Be("Ngày sinh");
        rows[3].Outcome.Should().Be(ImportRowOutcomes.Error);
        var phone = rows[3].Messages.Single();
        phone.Column.Should().Be("SĐT phụ huynh");
        phone.Value.Should().Be("12345");
        phone.Code.Should().Be(SystemMessages.MSG122.Code);
        rows[3].Errors.Should().ContainSingle().Which.Should().Be(phone.Text, "Errors keeps the error texts for older screens");
        rows[4].Outcome.Should().Be(ImportRowOutcomes.Duplicate);
        rows[4].Messages.Single().Column.Should().Be("Mã học sinh");
    }

    [Fact]
    public void Rule_InvalidRowsWorkbook_TemplateColumns_ValuesAsTyped_ResultColumn()
    {
        var row = Row("hs985", "Me  Loi", "khong-phai-email", "012");
        row.Messages = new List<ImportMessageDto>
        {
            ImportMessageDto.Error("Mã học sinh", "hs985", "Mã học sinh 'hs985' không hợp lệ."),
            ImportMessageDto.Error("Email phụ huynh", "khong-phai-email", "Email phụ huynh 'khong-phai-email': không hợp lệ."),
        };

        using var wb = new XLWorkbook(new MemoryStream(_importer.BuildInvalidRowsWorkbook(new[] { row })));
        var ws = wb.Worksheet(1);

        ws.Row(1).CellsUsed().Select(c => c.GetString()).Should().HaveCount(10);
        ws.Cell(1, 10).GetString().Should().Be("Kết quả");
        ws.Cell(2, 1).GetString().Should().Be("hs985", "values are written back as typed");
        ws.Cell(2, 3).GetString().Should().Be("01/01/2019", "the preview's yyyy-MM-dd date goes back as dd/MM/yyyy");
        ws.Cell(2, 6).GetString().Should().Be("012", "text cells keep leading zeros");
        ws.Cell(2, 10).GetString().Should().Contain("Lỗi – Mã học sinh").And.Contain("Lỗi – Email phụ huynh");
        ws.Cell(2, 1).Style.Fill.BackgroundColor.Should().Be(ws.Cell(2, 8).Style.Fill.BackgroundColor);
        ws.Cell(2, 1).Style.Fill.BackgroundColor.Should().NotBe(ws.Cell(2, 2).Style.Fill.BackgroundColor);
    }

    [Fact]
    public async Task Rule_InvalidRowsWorkbook_CanBeImportedAgain_ResultColumnIgnored()
    {
        SetupRepository(new List<Student>());
        var fixedRow = Row("HS986", "Me Sua", "sua@example.com");
        fixedRow.DateOfBirth = "15/05/2020";
        fixedRow.Messages = new List<ImportMessageDto> { ImportMessageDto.Error("Mã học sinh", "x", "đã sửa") };

        using var stream = new MemoryStream(_importer.BuildInvalidRowsWorkbook(new[] { fixedRow }));
        var rows = (await _importer.ParseExcelAsync(stream)).Data!;

        rows.Should().ContainSingle();
        rows[0].IsValid.Should().BeTrue("the fixed row passes and the \"Kết quả\" column is not read");
        rows[0].StudentCode.Should().Be("HS986");
    }

    #endregion

    #region OVR-17 option: name capitalisation normalised for review

    private static readonly XLColor NormalisedFillForTest = XLColor.FromHtml("#DBEAFE");

    [Fact]
    public async Task OVR17_NameCaseReview_RecasesStudentAndGuardianNames_MarksCellsAndNotes()
    {
        SetupRepository(new List<Student>());
        using var stream = CreateExcelStream(ws =>
        {
            ws.Cell(2, 1).Value = "HS701";
            ws.Cell(2, 2).Value = "nguyễn văn an";
            ws.Cell(2, 3).Value = "15/05/2018";
            ws.Cell(2, 4).Value = "Nam";
            ws.Cell(2, 5).Value = "TRẦN THỊ BÌNH";
            ws.Cell(2, 6).Value = "0901234567";
            ws.Cell(2, 7).Value = "Mẹ";
            ws.Cell(2, 8).Value = "binh701@example.com";
            ws.Cell(2, 9).Value = "Số 12 Phố Huế, Hà Nội";
        });

        var result = await _importer.BuildNameCaseReviewWorkbookAsync(stream, ImportModes.New);

        result.Success.Should().BeTrue();
        using var wb = new XLWorkbook(new MemoryStream(result.Data!));
        var ws = wb.Worksheet(1);
        ws.Cell(2, 2).GetString().Should().Be("Nguyễn Văn An");
        ws.Cell(2, 5).GetString().Should().Be("Trần Thị Bình");
        ws.Cell(2, 2).Style.Fill.BackgroundColor.Should().Be(NormalisedFillForTest);
        ws.Cell(2, 5).Style.Fill.BackgroundColor.Should().Be(NormalisedFillForTest);
        ws.Cell(2, 1).Style.Fill.BackgroundColor.Should().NotBe(NormalisedFillForTest, "only changed cells are coloured");
        ws.Cell(2, 10).GetString().Should().Contain("'nguyễn văn an'").And.Contain("'Nguyễn Văn An'")
            .And.Contain("'TRẦN THỊ BÌNH'");
    }

    [Fact]
    public async Task OVR17_NameCaseReview_ReviewedFile_ImportsCleanly()
    {
        SetupRepository(new List<Student>());
        using var stream = CreateExcelStream(ws =>
        {
            ws.Cell(2, 1).Value = "HS702";
            ws.Cell(2, 2).Value = "lê minh châu";
            ws.Cell(2, 3).Value = "15/05/2018";
            ws.Cell(2, 4).Value = "Nữ";
            ws.Cell(2, 5).Value = "Lê Văn Dũng";
            ws.Cell(2, 6).Value = "0901234568";
            ws.Cell(2, 7).Value = "Bố";
            ws.Cell(2, 8).Value = "dung702@example.com";
            ws.Cell(2, 9).Value = "Số 3 Hàng Bài, Hà Nội";
        });

        var review = await _importer.BuildNameCaseReviewWorkbookAsync(stream, ImportModes.New);
        var rows = (await _importer.ParseExcelAsync(new MemoryStream(review.Data!))).Data!;

        rows.Should().ContainSingle();
        rows[0].FullName.Should().Be("Lê Minh Châu");
        rows[0].IsValid.Should().BeTrue("the re-cased file passes and its \"Kết quả\" column is not read");
    }

    [Fact]
    public async Task OVR17_NameCaseReview_OtherNameErrors_AreNotChanged_AndStillReported()
    {
        SetupRepository(new List<Student>());
        using var stream = CreateExcelStream(ws =>
        {
            ws.Cell(2, 1).Value = "HS703";
            ws.Cell(2, 2).Value = "an";               // one word: breaks another rule, not only the case
            ws.Cell(2, 3).Value = "15/05/2018";
            ws.Cell(2, 4).Value = "Nam";
            ws.Cell(2, 5).Value = "Phạm Văn Em";       // already right
            ws.Cell(2, 6).Value = "0901234569";
            ws.Cell(2, 7).Value = "Bố";
            ws.Cell(2, 8).Value = "em703@example.com";
            ws.Cell(2, 9).Value = "Số 5 Lý Thường Kiệt, Hà Nội";
        });

        var result = await _importer.BuildNameCaseReviewWorkbookAsync(stream, ImportModes.New);

        using var wb = new XLWorkbook(new MemoryStream(result.Data!));
        var ws = wb.Worksheet(1);
        ws.Cell(2, 2).GetString().Should().Be("an", "a name with another error is left as typed");
        ws.Cell(2, 5).GetString().Should().Be("Phạm Văn Em");
        ws.Cell(2, 2).Style.Fill.BackgroundColor.Should().NotBe(NormalisedFillForTest);
        ws.Cell(2, 5).Style.Fill.BackgroundColor.Should().NotBe(NormalisedFillForTest);
        ws.Cell(2, 10).GetString().Should().Contain("Lỗi – Họ và tên");
    }

    [Fact]
    public async Task OVR17_NameCaseReview_WrongTemplate_Fails()
    {
        var workbook = new XLWorkbook();
        workbook.Worksheets.Add("Sheet1").Cell(1, 1).Value = "Không phải mẫu";
        var stream = new MemoryStream();
        workbook.SaveAs(stream);
        stream.Position = 0;

        var result = await _importer.BuildNameCaseReviewWorkbookAsync(stream, ImportModes.New);

        result.Success.Should().BeFalse();
        result.Data.Should().BeNull();
    }

    /// <summary>OVR-75: a stored guardian who is the Father of student HS700.</summary>
    private static Guardian StoredFather() =>
        new()
        {
            Id = 2, FullName = "Bo B", Email = "bob@example.com", PhoneNumber = "0901234567", Address = "Hà Nội",
            StudentGuardians = new List<StudentGuardian>
            {
                new()
                {
                    StudentId = 7, GuardianId = 2, Relationship = RelationshipTypes.Father,
                    Student = new Student { Id = 7, StudentCode = "HS700", FullName = "Nguyen Van An" }
                }
            }
        };

    [Fact]
    public async Task OVR75_Import_StoredFatherAsMotherOfANewStudent_WholeFileRefused()
    {
        var (students, _, links) = SetupImport(StoredFather());
        var row = Row("HS931", "Bo B", "bob@example.com");
        row.Relationship = "Mẹ";

        var result = await _importer.ImportStudentsAsync(new ImportStudentsConfirmDto
        {
            SchoolYearId = 1, ValidRows = new List<ImportStudentRowDto> { row }
        });

        result.Success.Should().BeFalse();
        students.Should().BeEmpty();
        links.Should().BeEmpty();
        var message = result.Data!.RowResults.Single().Messages.Single(m => m.Severity == ImportSeverities.Error);
        message.Code.Should().Be("MSG349");
        message.Column.Should().Be("Quan hệ");
        message.Text.Should().Contain("Bố").And.Contain("HS700").And.NotContain("{");
    }

    [Fact]
    public async Task OVR75_Import_StoredFatherAsGuardianOfANewStudent_Imported()
    {
        var (_, _, links) = SetupImport(StoredFather());
        var row = Row("HS931", "Bo B", "bob@example.com");
        row.Relationship = "Người giám hộ";

        var result = await _importer.ImportStudentsAsync(new ImportStudentsConfirmDto
        {
            SchoolYearId = 1, ValidRows = new List<ImportStudentRowDto> { row }
        });

        result.Success.Should().BeTrue();
        links.Should().ContainSingle().Which.GuardianId.Should().Be(2);
    }

    [Fact]
    public async Task OVR75_Import_TwoRowsOfOneNewGuardian_BoAndMe_BothRefused()
    {
        var (students, guardians, _) = SetupImport();
        var father = Row("HS941", "Tran Van Hai", "hai@example.com");
        father.RowNumber = 2;
        father.Relationship = "Bố";
        var mother = Row("HS942", "Tran Van Hai", "hai@example.com");
        mother.RowNumber = 3;
        mother.Relationship = "Mẹ";

        var result = await _importer.ImportStudentsAsync(new ImportStudentsConfirmDto
        {
            SchoolYearId = 1, ValidRows = new List<ImportStudentRowDto> { father, mother }
        });

        result.Success.Should().BeFalse();
        students.Should().BeEmpty();
        guardians.Should().BeEmpty();
        var fatherMessage = result.Data!.RowResults.Single(r => r.RowNumber == 2).Messages.Single(m => m.Code == "MSG349");
        fatherMessage.Text.Should().Contain("HS942").And.Contain("row 3");
        var motherMessage = result.Data.RowResults.Single(r => r.RowNumber == 3).Messages.Single(m => m.Code == "MSG349");
        motherMessage.Text.Should().Contain("HS941").And.Contain("row 2");
    }

    #endregion
}
