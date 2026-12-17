using System;
using System.IO;
using System.IO.Compression;
using System.Threading.Tasks;
using ClosedXML.Excel;
using Core.Constants;
using FluentAssertions;
using Moq;
using Services.Implementations;
using Xunit;

namespace SAWP.UnitTests;

/// <summary>
/// ImportFileGuard: an Excel file made to exhaust the server's memory is refused before and right after it is loaded.
/// The files here are small: the oversized archive holds zeros written in chunks, so the test never holds more than a
/// few kilobytes of it in memory.
/// </summary>
public class ImportFileGuardTests
{
    // Bytes written per chunk into the oversized archive
    private const int ChunkBytes = 1024 * 1024;

    private static MemoryStream Workbook(Action<IXLWorksheet> fill)
    {
        using var workbook = new XLWorkbook();
        fill(workbook.AddWorksheet("DanhSach"));
        var stream = new MemoryStream();
        workbook.SaveAs(stream);
        stream.Position = 0;
        return stream;
    }

    /// <summary>A zip archive with one part of the given unpacked size, all zeros: it packs to a few kilobytes.</summary>
    private static MemoryStream ArchiveUnpackingTo(long unpackedBytes)
    {
        var stream = new MemoryStream();
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Create, leaveOpen: true))
        {
            var entry = archive.CreateEntry("xl/sharedStrings.xml", CompressionLevel.Optimal);
            using var part = entry.Open();
            var zeros = new byte[ChunkBytes];
            long written = 0;
            while (written < unpackedBytes)
            {
                var size = (int)Math.Min(ChunkBytes, unpackedBytes - written);
                part.Write(zeros, 0, size);
                written = written + size;
            }
        }
        stream.Position = 0;
        return stream;
    }

    [Fact]
    public void IMPF_Guard_NormalWorkbook_Passes()
    {
        using var file = Workbook(sheet => sheet.Cell(1, 1).Value = "Mã học sinh");

        ImportFileGuard.CheckPackage(file).Should().BeNull();
        file.Position.Should().Be(0, "the stream is put back at its start for the loader");
        using var workbook = new XLWorkbook(file);
        ImportFileGuard.FindOverlongCells(workbook).Should().BeNull();
    }

    [Fact]
    public void IMPF_Guard_ArchiveThatUnpacksTooLarge_IsRefused()
    {
        using var file = ArchiveUnpackingTo(ImportFileGuard.MaxUnpackedBytes + 1);

        file.Length.Should().BeLessThan(1024 * 1024, "the archive itself is small");
        ImportFileGuard.CheckPackage(file).Should().Contain("quá nhiều dữ liệu khi giải nén");
    }

    [Fact]
    public void IMPF_Guard_NotAZipFile_IsLeftToTheLoader()
    {
        using var file = new MemoryStream(System.Text.Encoding.UTF8.GetBytes("not a workbook"));

        ImportFileGuard.CheckPackage(file).Should().BeNull();
    }

    [Fact]
    public void IMPF_Guard_CellLongerThanTheLimit_IsNamed()
    {
        using var file = Workbook(sheet =>
        {
            sheet.Cell(1, 1).Value = "Mã học sinh";
            sheet.Cell(12, 2).Value = new string('a', ImportFileGuard.MaxCellLength + 1);
            sheet.Cell(13, 2).Value = new string('b', ImportFileGuard.MaxCellLength);
        });
        using var workbook = new XLWorkbook(file);

        var refusal = ImportFileGuard.FindOverlongCells(workbook);

        refusal.Should().Contain("ô B12 trang DanhSach");
        refusal.Should().NotContain("B13", "a cell of exactly the limit is allowed");
        refusal.Should().NotContain(new string('a', 50), "the long value itself is never copied into the message");
    }

    [Fact]
    public void IMPF08_Guard_ResultColumn_MayHoldLongNotes()
    {
        using var file = Workbook(sheet =>
        {
            sheet.Cell(1, 1).Value = "Mã học sinh (*)";
            sheet.Cell(1, 2).Value = "Kết quả";
            sheet.Cell(2, 1).Value = "HS2027001";
            sheet.Cell(2, 2).Value = new string('n', ImportFileGuard.MaxCellLength + 300);
        });
        using var workbook = new XLWorkbook(file);

        ImportFileGuard.FindOverlongCells(workbook).Should().BeNull("the imports ignore the result column (IMP-F08)");
    }

    [Fact]
    public async Task IMPF_StudentImport_OverlongCell_RefusesTheFileBeforeTheRows()
    {
        var unitOfWork = new Mock<Core.Interfaces.IUnitOfWork>();
        var audit = new Mock<Services.Interfaces.IAuditService>();
        var importer = new StudentImporter(unitOfWork.Object, audit.Object);
        using var file = Workbook(sheet =>
        {
            // The cell length is checked right after loading, before the header row, so no header is needed here
            sheet.Cell(1, 1).Value = "Mã học sinh (*)";
            sheet.Cell(2, 1).Value = "HS2027001";
            sheet.Cell(2, 2).Value = new string('x', ImportFileGuard.MaxCellLength + 500);
        });

        var result = await importer.ParseExcelAsync(file);

        result.Success.Should().BeFalse();
        result.Code.Should().Be(SystemMessages.MSG41.Code);
        result.Errors.Should().ContainSingle().Which.Should().Contain("ô B2");
    }
}
