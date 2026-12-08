using ClosedXML.Excel;
using Core.DTOs;

namespace Services.Implementations;

// Import workflow: planned redesign, see docs/import-workflow-redesign.md. Do not change the import flow, its
// validation messages or its result model unless the team agreed on the task; keep the rules listed there.

/// <summary>
/// Writes import rows back into the import's own template (design B): the same columns with the values as typed, a last
/// column "Kết quả" with every message of the row, and the cells a message names highlighted. Used for the refused rows
/// before confirming (the user fixes the cells and imports the file again) and for every row with its result after
/// confirming. The importers ignore the "Kết quả" column. Nothing is stored.
/// </summary>
public static class ImportResultWorkbook
{
    public const string ResultHeader = "Kết quả";

    /// <summary>Fill of a cell that a message names (light red, readable when printed).</summary>
    private static readonly XLColor ErrorFill = XLColor.FromHtml("#FDE2E2");
    private static readonly XLColor WarningFill = XLColor.FromHtml("#FEF3C7");
    /// <summary>Fill of a cell whose value SAWP changed on request (OVR-17 option), light blue.</summary>
    private static readonly XLColor NormalisedFill = XLColor.FromHtml("#DBEAFE");

    /// <param name="sheetName">Worksheet name, the same as the import template's.</param>
    /// <param name="columns">The template columns in file order: the label used in messages and the header text.</param>
    /// <param name="rows">The refused rows: cell values in column order and the row's messages.</param>
    public static byte[] Build(string sheetName, IReadOnlyList<(string Label, string Header)> columns, IEnumerable<ImportInvalidRowDto> rows) =>
        BuildSheets(new[] { (sheetName, columns, rows) });

    /// <summary>
    /// The same for an import with several sheets (the class import: "Classes" and "Students"): one sheet per entry, in
    /// order, each with its own columns and a "Kết quả" column.
    /// </summary>
    public static byte[] BuildSheets(
        IEnumerable<(string SheetName, IReadOnlyList<(string Label, string Header)> Columns, IEnumerable<ImportInvalidRowDto> Rows)> sheets)
    {
        using var workbook = new XLWorkbook();
        foreach (var (sheetName, columns, rows) in sheets)
        {
            WriteSheet(workbook.Worksheets.Add(sheetName), columns, rows);
        }

        using var stream = new MemoryStream();
        workbook.SaveAs(stream);
        return stream.ToArray();
    }

    private static void WriteSheet(IXLWorksheet ws, IReadOnlyList<(string Label, string Header)> columns, IEnumerable<ImportInvalidRowDto> rows)
    {

        for (var c = 0; c < columns.Count; c++)
        {
            ws.Cell(1, c + 1).Value = columns[c].Header;
        }
        var resultColumn = columns.Count + 1;
        ws.Cell(1, resultColumn).Value = ResultHeader;
        ws.Row(1).Style.Font.Bold = true;

        // Every cell is text, so a code or phone number keeps its leading zeros when the file is opened again
        ws.Columns(1, resultColumn).Style.NumberFormat.Format = "@";

        var r = 2;
        foreach (var row in rows)
        {
            for (var c = 0; c < columns.Count; c++)
            {
                ws.Cell(r, c + 1).Value = c < row.Values.Count ? row.Values[c] ?? string.Empty : string.Empty;
            }

            // Cells SAWP changed on request get their own colour first; a message's colour below replaces it only
            // for an error, so a changed name that still breaks a rule shows as an error
            foreach (var label in row.NormalisedColumns)
            {
                var changedIndex = IndexOf(columns, label);
                if (changedIndex >= 0)
                {
                    ws.Cell(r, changedIndex + 1).Style.Fill.BackgroundColor = NormalisedFill;
                }
            }

            // Highlight each cell a message names; an error colour wins over a warning colour on the same cell
            var flagged = row.Messages
                .Select(m => (Index: IndexOf(columns, m.Column), IsError: m.Severity == ImportSeverities.Error))
                .Where(x => x.Index >= 0)
                .GroupBy(x => x.Index);
            foreach (var cellGroup in flagged)
            {
                var hasError = cellGroup.Any(x => x.IsError);
                var columnLabel = columns[cellGroup.Key].Label;
                var wasNormalised = row.NormalisedColumns.Contains(columnLabel);
                if (hasError)
                {
                    ws.Cell(r, cellGroup.Key + 1).Style.Fill.BackgroundColor = ErrorFill;
                }
                else if (!wasNormalised)
                {
                    ws.Cell(r, cellGroup.Key + 1).Style.Fill.BackgroundColor = WarningFill;
                }
            }

            ws.Cell(r, resultColumn).Value = string.Join("\n", row.Messages.Select(Describe));
            ws.Cell(r, resultColumn).Style.Alignment.WrapText = true;
            r++;
        }

        ws.Columns(1, columns.Count).AdjustToContents();
        ws.Column(resultColumn).Width = 80;
    }

    /// <summary>One line of the "Kết quả" cell: "Lỗi – Cột: nội dung" / "Cảnh báo – …"; a row note is written as it is.</summary>
    public static string Describe(ImportMessageDto m)
    {
        if (m.Severity == ImportSeverities.Info && string.IsNullOrWhiteSpace(m.Column)) return m.Text;
        var kind = m.Severity == ImportSeverities.Error ? "Lỗi" : m.Severity == ImportSeverities.Warning ? "Cảnh báo" : "Ghi chú";
        return string.IsNullOrWhiteSpace(m.Column) ? $"{kind} – {m.Text}" : $"{kind} – {m.Column}: {m.Text}";
    }

    private static int IndexOf(IReadOnlyList<(string Label, string Header)> columns, string? label)
    {
        if (string.IsNullOrWhiteSpace(label)) return -1;
        for (var i = 0; i < columns.Count; i++)
        {
            if (columns[i].Label == label) return i;
        }
        return -1;
    }
}
