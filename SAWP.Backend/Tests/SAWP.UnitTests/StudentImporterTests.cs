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
        ws.Cell(1, 5).Value = "Tên phụ huynh";
        ws.Cell(1, 6).Value = "SĐT phụ huynh";
        ws.Cell(1, 7).Value = "CCCD phụ huynh";
        ws.Cell(1, 8).Value = "Quan hệ";
        ws.Cell(1, 9).Value = "Email phụ huynh";
        ws.Cell(1, 10).Value = "Địa chỉ thường trú";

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
            ws.Cell(2, 2).Value = "nguyen van a";
            ws.Cell(2, 3).Value = "15/05/2018";
            ws.Cell(2, 4).Value = "Nam";
            ws.Cell(2, 5).Value = "nguyen van bo";
            ws.Cell(2, 6).Value = "0901234567";
            ws.Cell(2, 7).Value = "001200000001";
            ws.Cell(2, 8).Value = "Bố";
            ws.Cell(2, 9).Value = "nguyenvanbo@example.com";
            ws.Cell(2, 10).Value = "Số 12 Phố Huế, Hà Nội";
        });

        // Act
        var result = await _importer.ParseExcelAsync(stream);

        // Assert
        result.Should().NotBeNull();
        result.Success.Should().BeTrue();
        result.Data.Should().HaveCount(1);
        result.Data![0].StudentCode.Should().Be("HS001");
        result.Data[0].FullName.Should().Be("Nguyen Van A");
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
            ws.Cell(2, 7).Value = "001200000001";
            ws.Cell(2, 8).Value = "Bố";
            ws.Cell(2, 9).Value = "bo1@example.com";
            ws.Cell(2, 10).Value = "Hà Nội";
            ws.Cell(3, 1).Value = "HS001";
            ws.Cell(3, 2).Value = "Nguyen Van Duplicate";
            ws.Cell(3, 3).Value = "15/05/2020";
            ws.Cell(3, 4).Value = "Nam";
            ws.Cell(3, 5).Value = "Nguyen Van Bo";
            ws.Cell(3, 6).Value = "0901234567";
            ws.Cell(3, 7).Value = "001200000001";
            ws.Cell(3, 8).Value = "Bố";
            ws.Cell(3, 9).Value = "bo1@example.com";
            ws.Cell(3, 10).Value = "Hà Nội";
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
        result.Code.Should().Be(SystemMessages.MSG49.Code);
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

    #region SSAWP-152: guardian records only, matched by identity card or email (UC-09 A3, A4, BR-66)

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

    private static ImportStudentRowDto Row(string code, string guardian, string? email = null, string idCard = "", string phone = "") => new()
    {
        RowNumber = 2, StudentCode = code, FullName = "Hoc Sinh Moi", DateOfBirth = "2019-01-01", Gender = "Nam",
        GuardianName = guardian, GuardianEmail = email, GuardianIdentityCard = idCard, GuardianPhone = phone, Relationship = "Mẹ"
    };

    [Fact]
    public async Task UTCID10_Import_CreatesGuardianRecordsAndNoUserAccounts()
    {
        var (users, guardians, links) = SetupImport();

        var result = await _importer.ImportStudentsAsync(new ImportStudentsConfirmDto
        {
            SchoolYearId = 1,
            ValidRows = new List<ImportStudentRowDto> { Row("HS901", "Tran Thi Me", "me@example.com", "001100000001", "0901111111"), Row("HS902", "Le Van Bo") }
        }, 10);

        result.Success.Should().BeTrue();
        users.Should().BeEmpty("UC-09: no user accounts are created");
        guardians.Should().HaveCount(2);
        guardians.Should().OnlyContain(g => g.UserId == null);
        links.Should().HaveCount(2).And.OnlyContain(l => l.IsPrimaryContact);
        result.Data!.GuardiansCreated.Should().Be(2);
        result.Data.GuardiansWithoutEmail.Should().Be(1, "A4: imported, not eligible for an account");
        result.Data.GuardiansEligibleForAccountIds.Should().HaveCount(1);
    }

    [Fact]
    public async Task UTCID11_Import_ReusesRecordByIdentityCardOrEmail_NeverByPhone()
    {
        var byId = new Guardian { Id = 1, FullName = "Me A", IdentityCardNumber = "001100000001" };
        var byEmail = new Guardian { Id = 2, FullName = "Bo B", Email = "bob@example.com" };
        var byPhone = new Guardian { Id = 3, FullName = "Ong C", PhoneNumber = "0903333333" };
        var (_, guardians, links) = SetupImport(byId, byEmail, byPhone);

        var result = await _importer.ImportStudentsAsync(new ImportStudentsConfirmDto
        {
            SchoolYearId = 1,
            ValidRows = new List<ImportStudentRowDto>
            {
                Row("HS911", "Me A", idCard: "0011 0000 0001", email: "mea@example.com"),
                Row("HS912", "Bo B", email: "BOB@example.com"),
                Row("HS913", "Ong C", phone: "0903333333")
            }
        });

        result.Data!.GuardiansReused.Should().Be(2);
        result.Data.GuardiansCreated.Should().Be(1, "the same phone number does not make it the same guardian");
        guardians.Should().HaveCount(4);
        byId.Email.Should().Be("mea@example.com", "an empty field of a reused record is filled");
        links.Select(l => l.GuardianId).Should().Contain(new[] { 1, 2 });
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

    [Fact]
    public async Task UTCID13_Import_IdentityCardAndEmailOfDifferentRecords_RowSkipped()
    {
        var (_, guardians, _) = SetupImport(
            new Guardian { Id = 1, FullName = "A", IdentityCardNumber = "001100000001" },
            new Guardian { Id = 2, FullName = "B", Email = "b@example.com" });

        var result = await _importer.ImportStudentsAsync(new ImportStudentsConfirmDto
        {
            SchoolYearId = 1,
            ValidRows = new List<ImportStudentRowDto> { Row("HS931", "Nguyen Van A", "b@example.com", "001100000001") }
        });

        result.Data!.SuccessCount.Should().Be(0);
        result.Data.SkippedCount.Should().Be(1);
        result.Data.Errors.Should().ContainSingle().Which.Should().Contain("hai hồ sơ");
        guardians.Should().HaveCount(2);
        StudentRepoMock.Verify(r => r.AddAsync(It.IsAny<Student>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task UTCID14_ParseExcel_PreviewShowsNewReusedConflictAndEligibility()
    {
        SetupRepository(new List<Student>());
        SetupRepository(new List<Guardian>
        {
            new() { Id = 1, FullName = "Co San", Email = "cosan@example.com", UserId = 50 },
            new() { Id = 2, FullName = "Khac", IdentityCardNumber = "001100000009" }
        });
        using var stream = CreateExcelStream(ws =>
        {
            void Put(int r, string code, string guardian, string id, string email)
            {
                ws.Cell(r, 1).Value = code; ws.Cell(r, 2).Value = "Hoc Sinh"; ws.Cell(r, 3).Value = "15/05/2020"; ws.Cell(r, 4).Value = "Nam";
                ws.Cell(r, 5).Value = guardian; ws.Cell(r, 6).Value = "0901234567"; ws.Cell(r, 7).Value = id;
                ws.Cell(r, 8).Value = "Bố"; ws.Cell(r, 9).Value = email; ws.Cell(r, 10).Value = "Hà Nội";
            }
            Put(2, "HS941", "Moi Mot", "001100000001", "moi@example.com");     // new, eligible
            Put(3, "HS942", "Moi Mot", "001100000001", "moi@example.com");     // sibling: reuses the record of row 2
            Put(4, "HS943", "Co San", "001100000002", "cosan@example.com");    // reused, already has an account
            Put(5, "HS944", "Xung Dot", "001100000009", "cosan@example.com");  // conflict
            Put(6, "HS945", "Khong Email", "001100000003", "");                // missing email -> invalid
            Put(7, "HS946", "Sai Email", "001100000004", "khong-phai-email");  // invalid email
        });

        var rows = (await _importer.ParseExcelAsync(stream)).Data!;

        rows[0].GuardianMatch.Should().Be("New"); rows[0].GuardianEligibleForAccount.Should().BeTrue();
        rows[1].GuardianMatch.Should().Be("Reused");
        rows[2].GuardianMatch.Should().Be("Reused"); rows[2].GuardianEligibleForAccount.Should().BeFalse();
        rows[3].GuardianMatch.Should().Be("Conflict"); rows[3].IsValid.Should().BeFalse();
        rows[4].IsValid.Should().BeFalse(); rows[4].ErrorMessage.Should().Contain("Email");
        rows[5].IsValid.Should().BeFalse(); rows[5].ErrorMessage.Should().Contain("Email");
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
            void PutFull(int r, string code, string name, string dob, string gender, string gName, string phone, string cccd, string rel, string email, string addr)
            {
                ws.Cell(r, 1).Value = code; ws.Cell(r, 2).Value = name; ws.Cell(r, 3).Value = dob; ws.Cell(r, 4).Value = gender;
                ws.Cell(r, 5).Value = gName; ws.Cell(r, 6).Value = phone; ws.Cell(r, 7).Value = cccd; ws.Cell(r, 8).Value = rel;
                ws.Cell(r, 9).Value = email; ws.Cell(r, 10).Value = addr;
            }
            // Valid dd/MM/yyyy -> must NOT swap day/month, and lowercase name auto-capitalized
            PutFull(2, "HS2401", "nguyen van an", "01/06/2020", "Nam", "nguyen van bo", "0901234567", "001200000001", "Bố", "bo@example.com", "Hà Nội");
            // Invalid DOB "abc"
            PutFull(3, "HS2402", "Tran Thi B", "abc", "Nữ", "Tran Van Bo", "0901234568", "001200000002", "Bố", "bo2@example.com", "Hà Nội");
            // Future DOB 2030
            PutFull(4, "HS2403", "Le Van C", "01/06/2030", "Nam", "Le Van Bo", "0901234569", "001200000003", "Bố", "bo3@example.com", "Hà Nội");
            // Underage 3yo (2023)
            PutFull(5, "HS2404", "Pham Thi D", "01/06/2023", "Nữ", "Pham Van Bo", "0901234570", "001200000004", "Bố", "bo4@example.com", "Hà Nội");
            // Gender "Khác"
            PutFull(6, "HS2405", "Hoang Van E", "15/03/2020", "Khác", "Hoang Van Bo", "0901234571", "001200000005", "Bố", "bo5@example.com", "Hà Nội");
            // Bad phone "12345"
            PutFull(7, "HS2406", "Do Thi F", "20/04/2020", "Nữ", "Do Van Bo", "12345", "001200000006", "Bố", "bo6@example.com", "Hà Nội");
            // Code not starting with HS
            PutFull(8, "ABC007", "Bui Van G", "15/03/2020", "Nam", "Bui Van Bo", "0901234572", "001200000007", "Bố", "bo7@example.com", "Hà Nội");
            // dd-MM-yyyy dash format must fail
            PutFull(9, "HS2408", "Ngo Van K", "15-03-2020", "Nam", "Ngo Van Bo", "0901234573", "001200000008", "Bố", "bo8@example.com", "Hà Nội");
            // 9-digit CCCD must fail
            PutFull(10, "HS2409", "Vu Van L", "15/03/2020", "Nam", "Vu Van Bo", "0901234574", "123456789", "Bố", "bo9@example.com", "Hà Nội");
            // Invalid relationship "Ông" must fail
            PutFull(11, "HS2410", "Dang Thi M", "15/03/2020", "Nữ", "Dang Van Ong", "0901234575", "001200000010", "Ông", "ong@example.com", "Hà Nội");
            // Missing ResidentialArea must fail
            PutFull(12, "HS2411", "Ly Thi N", "15/03/2020", "Nữ", "Ly Thi Me", "0901234576", "001200000011", "Mẹ", "me@example.com", "");
        });

        var result = await _importer.ParseExcelAsync(stream);
        result.Success.Should().BeTrue();
        var rows = result.Data!;

        rows[0].IsValid.Should().BeTrue();
        rows[0].FullName.Should().Be("Nguyen Van An");
        rows[0].DateOfBirth.Should().Be("2020-06-01"); // 01/06/2020 must be June 1, NOT Jan 6!
        rows[1].IsValid.Should().BeFalse(); // abc
        rows[2].IsValid.Should().BeFalse(); // 2030 future
        rows[3].IsValid.Should().BeFalse(); // 3 years old
        rows[4].IsValid.Should().BeFalse(); // Khác
        rows[5].IsValid.Should().BeFalse(); // 12345 phone
        rows[6].IsValid.Should().BeFalse(); // ABC007 not starting with HS
        rows[7].IsValid.Should().BeFalse(); // dd-MM-yyyy rejected
        rows[8].IsValid.Should().BeFalse(); // 9-digit CCCD rejected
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
}
