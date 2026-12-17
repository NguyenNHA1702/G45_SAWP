using System.IO.Compression;
using ClosedXML.Excel;

namespace Services.Implementations;

/// <summary>
/// Protects the server from an Excel file made to exhaust its memory, before and right after the file is loaded.
///
/// An .xlsx file is a zip archive. The uploads are limited to 5 MB, but repeated text packs very well: a 5 MB file can
/// unpack to gigabytes (a "zip bomb"), or hold one cell of hundreds of megabytes (Excel itself stops at 32,767
/// characters; a file written by a script does not). ClosedXML loads the whole workbook into memory, several times the
/// size of its text, so such a file could stop the API for everyone. And every value is shown again in the preview, so
/// a huge value would also reach the browser.
///
/// Two checks, used by the class, student and staff imports:
///   1. <see cref="CheckPackage"/> before loading: the parts of the archive, unpacked, stay under
///      <see cref="MaxUnpackedBytes"/>. The real unpacked size is counted in small chunks (the sizes written in the
///      archive could lie), so nothing large is held in memory.
///   2. <see cref="FindOverlongCells"/> right after loading: no cell is longer than <see cref="MaxCellLength"/>. The
///      file is refused as a whole before any row is checked, so a long value is never copied into a message.
/// A formula is never calculated: ClosedXML reads the result stored in the file (checked 17/12/2026).
/// </summary>
public static class ImportFileGuard
{
    /// <summary>
    /// The largest unpacked size of a file, in bytes. A full template file (5,000 rows of 9 columns) unpacks to about
    /// 10 MB, so 30 MB leaves room for formatting while keeping the loaded workbook well within memory.
    /// </summary>
    public const long MaxUnpackedBytes = 30L * 1024 * 1024;

    /// <summary>The largest number of parts in the archive; a workbook saved by Excel has a few dozen.</summary>
    public const int MaxArchiveParts = 1000;

    /// <summary>
    /// The longest text of one cell. The longest column of a template holds 200 characters (the address), so 250 leaves
    /// room, and a longer cell is a mistake or an attack; Excel's own limit is 32,767. Lowered from 1,000 on 17/12/2026:
    /// with 1,000, the largest allowed file gave a preview answer of 118 MB.
    /// </summary>
    public const int MaxCellLength = 250;

    /// <summary>How many overlong cells the refusal names before "và n ô khác".</summary>
    private const int OverlongCellsNamed = 5;

    // The size of each chunk read while counting the unpacked size
    private const int CountingBufferBytes = 81920;

    private const double BytesPerMegabyte = 1024 * 1024;

    /// <summary>
    /// Checks the archive of an uploaded file before it is loaded. Returns the reason to refuse it, or null when it may
    /// be loaded. A file that is not a zip archive is left to the loader, which refuses it with its own message. The
    /// stream is put back at its start.
    /// </summary>
    public static string? CheckPackage(Stream file)
    {
        if (!file.CanSeek)
        {
            throw new ArgumentException("The upload must be readable twice: copy it to a MemoryStream first.", nameof(file));
        }
        var start = file.Position;
        try
        {
            using var archive = new ZipArchive(file, ZipArchiveMode.Read, leaveOpen: true);
            if (archive.Entries.Count > MaxArchiveParts)
            {
                return "Excel file có cấu trúc bất thường (quá nhiều thành phần). Hãy lưu lại dữ liệu vào Mẫu Excel rồi thử lại.";
            }

            // The sizes written in the archive first: a quick refusal without unpacking anything
            long declared = 0;
            foreach (var entry in archive.Entries)
            {
                declared = declared + entry.Length;
            }
            if (declared > MaxUnpackedBytes)
            {
                return TooLargeMessage();
            }

            // Then the real size, counted while unpacking in small chunks and stopped as soon as it is too large
            long unpacked = 0;
            var buffer = new byte[CountingBufferBytes];
            foreach (var entry in archive.Entries)
            {
                using var part = entry.Open();
                while (true)
                {
                    var read = part.Read(buffer, 0, buffer.Length);
                    if (read == 0)
                    {
                        break;
                    }
                    unpacked = unpacked + read;
                    if (unpacked > MaxUnpackedBytes)
                    {
                        return TooLargeMessage();
                    }
                }
            }
            return null;
        }
        catch (InvalidDataException)
        {
            // Not a zip archive (or a damaged one): the loader refuses it with "Không đọc được Excel file"
            return null;
        }
        finally
        {
            file.Position = start;
        }
    }

    /// <summary>
    /// The cells of the sheets that are longer than <see cref="MaxCellLength"/>, as a refusal naming them
    /// ("Ô B12 trang HocSinh có 50.000 ký tự …"), or null when there is none.
    /// </summary>
    public static string? FindOverlongCells(IXLWorkbook workbook)
    {
        var named = new List<string>();
        var count = 0;
        foreach (var sheet in workbook.Worksheets)
        {
            var resultColumns = ResultColumnsOf(sheet);
            foreach (var cell in sheet.CellsUsed())
            {
                // The "Kết quả" column of a marked or result file holds SAWP's own notes and is not read by the imports
                if (resultColumns.Contains(cell.Address.ColumnNumber))
                {
                    continue;
                }
                var length = cell.GetString().Length;
                if (length <= MaxCellLength)
                {
                    continue;
                }
                count = count + 1;
                if (named.Count < OverlongCellsNamed)
                {
                    named.Add($"ô {cell.Address.ToStringRelative()} trang {sheet.Name} ({length} ký tự)");
                }
            }
        }
        if (count == 0)
        {
            return null;
        }
        var list = string.Join(", ", named);
        if (count > named.Count)
        {
            list = $"{list} và {count - named.Count} ô khác";
        }
        return $"Mỗi ô chỉ được tối đa {MaxCellLength} ký tự; Excel file có {list}. Hãy sửa các ô này rồi nhập lại.";
    }

    /// <summary>
    /// The columns whose header is "Kết quả": SAWP adds it to the files it gives back (marked file, result file, name
    /// review) and the imports ignore it (IMP-F08), so its notes may be longer than a cell the import reads.
    /// </summary>
    private static HashSet<int> ResultColumnsOf(IXLWorksheet sheet)
    {
        var columns = new HashSet<int>();
        foreach (var header in sheet.Row(1).CellsUsed())
        {
            var text = header.GetString().Trim().Normalize(System.Text.NormalizationForm.FormC);
            if (text == ImportResultWorkbook.ResultHeader)
            {
                columns.Add(header.Address.ColumnNumber);
            }
        }
        return columns;
    }

    /// <summary>Copies an upload that cannot be read twice into memory (an upload is at most 5 MB).</summary>
    public static Stream Rereadable(Stream file)
    {
        if (file.CanSeek)
        {
            return file;
        }
        var copy = new MemoryStream();
        file.CopyTo(copy);
        copy.Position = 0;
        return copy;
    }

    private static string TooLargeMessage()
    {
        var megabytes = MaxUnpackedBytes / BytesPerMegabyte;
        return $"Excel file chứa quá nhiều dữ liệu khi giải nén (tối đa {megabytes:0} MB): đây không phải file theo Mẫu Excel. Hãy lưu lại dữ liệu vào Mẫu Excel rồi thử lại.";
    }
}
