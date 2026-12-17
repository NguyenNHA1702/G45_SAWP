using System.Text;
using ClosedXML.Excel;

namespace Services.Implementations;

/// <summary>
/// Header check of an import file (IMP-F04 in docs/import-spec.md). The importers read the cells by position, so a file
/// whose columns are missing, swapped or renamed would put each value into the wrong field (e.g. the parent's name as the
/// student's name). The first row must name the template columns in the template order; otherwise the file is refused
/// before any row is read, with one message per wrong column.
/// </summary>
public static class ImportTemplateHeader
{
    /// <summary>
    /// The errors of the header row, empty when it matches. A header cell matches its column when it equals the template
    /// header (e.g. "Họ và tên (*)") or the column's short label ("Họ và tên"), ignoring letter case, the Unicode form and
    /// leading/trailing spaces. Extra non-empty header cells after the template columns are refused as well, except the
    /// "Kết quả" column that the invalid-rows download adds right after them. <paramref name="formerHeaders"/> lists, per
    /// column, a header an earlier template used (null when unchanged), so files made from that template still import.
    /// </summary>
    public static List<string> Check(IXLWorksheet worksheet, IReadOnlyList<(string Label, string Header)> columns,
        IReadOnlyList<string?>? formerHeaders = null)
    {
        var errors = new List<string>();
        var header = worksheet.Row(1);

        for (var c = 0; c < columns.Count; c++)
        {
            var actual = header.Cell(c + 1).GetString()?.Trim() ?? string.Empty;
            if (Matches(actual, columns[c])
                || (formerHeaders != null && c < formerHeaders.Count && formerHeaders[c] is { } former && Same(actual, former)))
            {
                continue;
            }

            var letter = ColumnLetter(c + 1);
            var found = FindColumn(actual, columns);
            errors.Add(actual.Length == 0
                ? $"Cột {letter} thiếu tiêu đề: cần cột '{columns[c].Header}'."
                : found >= 0
                    ? $"Cột {letter} là '{actual}', nhưng theo mẫu cột này phải là '{columns[c].Header}' ('{columns[found].Label}' là cột {ColumnLetter(found + 1)}): các cột bị đổi thứ tự."
                    : $"Cột {letter} có tiêu đề '{actual}' không có trong mẫu: cần cột '{columns[c].Header}'.");
        }

        var lastUsed = header.LastCellUsed()?.Address.ColumnNumber ?? 0;
        for (var c = columns.Count + 1; c <= lastUsed; c++)
        {
            var extra = header.Cell(c).GetString()?.Trim() ?? string.Empty;
            // The "Kết quả" column of a downloaded invalid-rows file is ignored, so that file imports again as it is
            if (extra.Length > 0 && !(c == columns.Count + 1 && Same(extra, ImportResultWorkbook.ResultHeader)))
            {
                errors.Add($"Cột {ColumnLetter(c)} có tiêu đề '{extra}' không có trong mẫu (mẫu có {columns.Count} cột).");
            }
        }

        if (errors.Count > 0)
        {
            errors.Add("Excel file không đúng Mẫu Excel: hãy tải Mẫu Excel mới nhất và giữ nguyên tên, thứ tự các cột.");
        }
        return errors;
    }

    private static bool Matches(string actual, (string Label, string Header) column) =>
        Same(actual, column.Header) || Same(actual, column.Label);

    private static int FindColumn(string actual, IReadOnlyList<(string Label, string Header)> columns)
    {
        for (var i = 0; i < columns.Count; i++)
        {
            if (actual.Length > 0 && Matches(actual, columns[i])) return i;
        }
        return -1;
    }

    // Comparison only: the stored file is never changed
    private static bool Same(string a, string b) =>
        string.Equals(a.Trim().Normalize(NormalizationForm.FormC), b.Trim().Normalize(NormalizationForm.FormC),
            StringComparison.OrdinalIgnoreCase);

    private static string ColumnLetter(int column)
    {
        var letters = string.Empty;
        while (column > 0)
        {
            var rem = (column - 1) % 26;
            letters = (char)('A' + rem) + letters;
            column = (column - 1) / 26;
        }
        return letters;
    }
}
