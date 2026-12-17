using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Threading.Tasks;
using ClosedXML.Excel;
using Core.Entities;
using FluentAssertions;
using Moq;
using Services.Implementations;
using Services.Interfaces;
using Xunit;

namespace SAWP.UnitTests;

/// <summary>
/// The limits of the imports, each tested at its boundary: exactly at the limit is accepted, one more is refused
/// (code/docs/import-spec.md, IMP-F05 and IMP-F11). The files stay small: rows hold short values, and the archives
/// that unpack to the limit hold zeros written in chunks, never kept in memory.
/// </summary>
public class ImportLimitTests : TestBase
{
    // The limits as the imports define them
    private const int StudentRowLimit = 5000;
    private const int StaffRowLimit = 1000;
    private const int ClassSheetRowLimit = 5000;
    // The words of a refusal for too many rows
    private const string RowLimitWords = "giới hạn tối đa";
    // Bytes written per chunk into an archive of zeros
    private const int ChunkBytes = 1024 * 1024;

    private static readonly string[] StaffHeader =
        { "Họ và tên (*)", "Email (*)", "SĐT (10 số)", "Vai trò (*)", "Mã nhân viên", "Chức vụ", "Tổ / Bộ phận" };

    private static MemoryStream Save(XLWorkbook workbook)
    {
        var stream = new MemoryStream();
        workbook.SaveAs(stream);
        workbook.Dispose();
        stream.Position = 0;
        return stream;
    }

    /// <summary>A student file with the given number of data rows (one code each; the other cells empty).</summary>
    private static MemoryStream StudentFile(int dataRows)
    {
        var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("DanhSachHocSinh");
        sheet.Cell(1, 1).Value = "Mã học sinh (*)";
        for (var row = 0; row < dataRows; row++)
        {
            sheet.Cell(row + 2, 1).Value = $"HS{row + 1:D5}";
        }
        return Save(workbook);
    }

    /// <summary>A staff file with the given number of rows, each a complete Office Staff row.</summary>
    private static MemoryStream StaffFile(int dataRows)
    {
        var workbook = new XLWorkbook();
        var sheet = workbook.AddWorksheet("NhanSu");
        for (var column = 0; column < StaffHeader.Length; column++)
        {
            sheet.Cell(1, column + 1).Value = StaffHeader[column];
        }
        for (var row = 0; row < dataRows; row++)
        {
            sheet.Cell(row + 2, 1).Value = "Nguyễn Văn An";
            sheet.Cell(row + 2, 2).Value = $"nv{row + 1}@truong.edu.vn";
            sheet.Cell(row + 2, 4).Value = "Giáo vụ / Văn phòng";
        }
        return Save(workbook);
    }

    /// <summary>A class file: one class on sheet Lop, the given number of student rows on sheet HocSinh.</summary>
    private static MemoryStream ClassFile(int studentRows)
    {
        var workbook = new XLWorkbook();
        var classes = workbook.AddWorksheet("Lop");
        classes.Cell(1, 1).Value = "Class name";
        classes.Cell(1, 2).Value = "Grade";
        classes.Cell(1, 3).Value = "Homeroom teacher code";
        classes.Cell(2, 1).Value = "1A";
        classes.Cell(2, 2).Value = "1";
        var students = workbook.AddWorksheet("HocSinh");
        students.Cell(1, 1).Value = "Student code";
        students.Cell(1, 2).Value = "Full name";
        students.Cell(1, 3).Value = "Class name";
        for (var row = 0; row < studentRows; row++)
        {
            students.Cell(row + 2, 1).Value = $"HS{row + 1:D5}";
            students.Cell(row + 2, 3).Value = "1A";
        }
        return Save(workbook);
    }

    /// <summary>A zip archive of the given number of parts, unpacking to the given size in total (zeros).</summary>
    private static MemoryStream Archive(int parts, long unpackedBytes)
    {
        var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            var zeros = new byte[ChunkBytes];
            for (var index = 0; index < parts; index++)
            {
                var entry = archive.CreateEntry($"xl/part{index}.xml", CompressionLevel.Optimal);
                using var part = entry.Open();
                // The whole size goes into the first part; the others are empty
                if (index != 0)
                {
                    continue;
                }
                long written = 0;
                while (written < unpackedBytes)
                {
                    var size = (int)Math.Min(ChunkBytes, unpackedBytes - written);
                    part.Write(zeros, 0, size);
                    written = written + size;
                }
            }
        }
        stream.Position = 0;
        return stream;
    }

    // ---- The archive (IMP-F11) ----

    [Fact]
    public void IMPF11_Archive_ExactlyTheUnpackedLimit_Passes()
    {
        using var file = Archive(1, ImportFileGuard.MaxUnpackedBytes);
        ImportFileGuard.CheckPackage(file).Should().BeNull();
    }

    [Fact]
    public void IMPF11_Archive_OneByteOverTheUnpackedLimit_IsRefused()
    {
        using var file = Archive(1, ImportFileGuard.MaxUnpackedBytes + 1);
        ImportFileGuard.CheckPackage(file).Should().Contain("quá nhiều dữ liệu khi giải nén");
    }

    [Fact]
    public void IMPF11_Archive_ExactlyThePartLimit_Passes()
    {
        using var file = Archive(ImportFileGuard.MaxArchiveParts, 100);
        ImportFileGuard.CheckPackage(file).Should().BeNull();
    }

    [Fact]
    public void IMPF11_Archive_OnePartOverTheLimit_IsRefused()
    {
        using var file = Archive(ImportFileGuard.MaxArchiveParts + 1, 100);
        ImportFileGuard.CheckPackage(file).Should().Contain("quá nhiều thành phần");
    }

    // ---- Rows (IMP-F05) ----

    [Fact]
    public async Task IMPF05_StudentImport_ExactlyTheRowLimit_IsRead()
    {
        var importer = new StudentImporter(UnitOfWorkMock.Object, AuditServiceMock.Object);
        using var file = StudentFile(StudentRowLimit);

        var result = await importer.ParseExcelAsync(file);

        result.Errors.Should().NotContain(error => error.Contains(RowLimitWords));
    }

    [Fact]
    public async Task IMPF05_StudentImport_OneRowOverTheLimit_IsRefused()
    {
        var importer = new StudentImporter(UnitOfWorkMock.Object, AuditServiceMock.Object);
        using var file = StudentFile(StudentRowLimit + 1);

        var result = await importer.ParseExcelAsync(file);

        result.Success.Should().BeFalse();
        result.Errors.Should().ContainSingle().Which.Should().Contain($"{RowLimitWords} {StudentRowLimit} dòng");
    }

    [Fact]
    public async Task IMPF05_StaffImport_ExactlyTheRowLimit_IsRead()
    {
        SetupRepository(new List<User>());
        SetupRepository(new List<StaffProfile>());
        SetupRepository(new List<Guardian>());
        var importer = new StaffImporter(UnitOfWorkMock.Object, new Mock<IAccountLinkService>().Object, AuditServiceMock.Object);
        using var file = StaffFile(StaffRowLimit);

        var result = await importer.PreviewAsync(file);

        result.Success.Should().BeTrue();
        result.Data.Should().HaveCount(StaffRowLimit);
    }

    [Fact]
    public async Task IMPF05_StaffImport_OneRowOverTheLimit_IsRefused()
    {
        var importer = new StaffImporter(UnitOfWorkMock.Object, new Mock<IAccountLinkService>().Object, AuditServiceMock.Object);
        using var file = StaffFile(StaffRowLimit + 1);

        var result = await importer.PreviewAsync(file);

        result.Success.Should().BeFalse();
        result.Errors.Should().ContainSingle().Which.Should().Contain($"{RowLimitWords} {StaffRowLimit} dòng");
    }

    [Fact]
    public void IMPF05_ClassImport_ExactlyTheRowLimitPerSheet_IsRead()
    {
        var importer = new ClassImporter(UnitOfWorkMock.Object, AuditServiceMock.Object);
        using var file = ClassFile(ClassSheetRowLimit);

        var result = importer.ParseWorkbook(file);

        result.Success.Should().BeTrue();
        result.Data!.Students.Should().HaveCount(ClassSheetRowLimit);
    }

    [Fact]
    public void IMPF05_ClassImport_OneRowOverTheLimitPerSheet_IsRefused()
    {
        var importer = new ClassImporter(UnitOfWorkMock.Object, AuditServiceMock.Object);
        using var file = ClassFile(ClassSheetRowLimit + 1);

        var result = importer.ParseWorkbook(file);

        result.Success.Should().BeFalse();
        result.Errors.Should().ContainSingle().Which.Should().Contain(ClassSheetRowLimit.ToString());
    }
}
