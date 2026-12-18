using System.Text.Json.Serialization;
namespace Core.DTOs;

// Import workflow: planned redesign, see docs/import-workflow-redesign.md. Do not change the import flow, its
// validation messages or its result model unless the team agreed on the task; keep the rules listed there.

/// <summary>How serious an import message is.</summary>
public static class ImportSeverities
{
    /// <summary>A rule is broken: the row is not imported.</summary>
    public const string Error = "Error";

    /// <summary>The row is imported, but something should be checked (e.g. an age warning, guardian reused under another name).</summary>
    public const string Warning = "Warning";

    /// <summary>For information only.</summary>
    public const string Info = "Info";
}

/// <summary>
/// OVR-13: the mode the user picks before uploading. New only creates records (an existing key refuses the row); update
/// only changes existing records (an unknown key refuses the row). There is no combined mode.
/// </summary>
public static class ImportModes
{
    public const string New = "New";
    public const string Update = "Update";

    public static bool IsValid(string? mode) => mode == New || mode == Update;
}

/// <summary>What happens to one import row (docs/import-workflow-redesign.md, design A).</summary>
public static class ImportRowOutcomes
{
    /// <summary>Valid; a new record is created.</summary>
    public const string Create = "Create";

    /// <summary>Valid; an existing record is reused (e.g. the guardian record with this email).</summary>
    public const string Reuse = "Reuse";

    /// <summary>Valid, but with a warning to check before confirming.</summary>
    public const string Warning = "Warning";

    /// <summary>The key (e.g. the student code) is already in the system or earlier in the file.</summary>
    public const string Duplicate = "Duplicate";

    /// <summary>At least one error: the row is not imported.</summary>
    public const string Error = "Error";

    /// <summary>Update only: the row changes at least one field of an existing record.</summary>
    public const string Update = "Update";

    /// <summary>Update only: the row matches the stored record; nothing is changed.</summary>
    public const string NoChange = "NoChange";
}

/// <summary>
/// One finding about an import row. <see cref="Column"/> is the template header it is about (empty for the whole row),
/// <see cref="Value"/> the cell as typed, <see cref="Code"/> the SRS message id when one exists.
/// </summary>
public class ImportMessageDto
{
    private string _text = string.Empty;

    public string Severity { get; set; } = ImportSeverities.Error;
    public string? Column { get; set; }
    public string? Value { get; set; }
    public string? Code { get; set; }

    /// <summary>
    /// The message as plain text, values in their quote marks (for the marked Excel file, toasts and logs). A text built
    /// with <see cref="ImportText.Key"/> marks its values; setting it takes the marks out and records where each value
    /// is in <see cref="Keys"/>.
    /// </summary>
    public string Text
    {
        get => _text;
        set
        {
            var parsed = ImportText.Parse(value ?? string.Empty);
            _text = parsed.Text;
            // A text without marks (e.g. sent back by the web client) keeps the keys it came with
            if (parsed.Keys.Count > 0)
            {
                Keys = parsed.Keys;
            }
        }
    }

    /// <summary>
    /// Where the values of the file are in <see cref="Text"/>, so the web client sets them apart without searching the
    /// text. Positions count UTF-16 units, as JavaScript strings do. None when the text marks no value.
    /// </summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public List<ImportTextKey>? Keys { get; set; }

    public static ImportMessageDto Error(string? column, string? value, string text, string? code = null) =>
        new() { Severity = ImportSeverities.Error, Column = column, Value = value, Text = text, Code = code };

    public static ImportMessageDto Warning(string? column, string? value, string text, string? code = null) =>
        new() { Severity = ImportSeverities.Warning, Column = column, Value = value, Text = text, Code = code };

    /// <summary>A note about the whole row, e.g. what the import did with it.</summary>
    public static ImportMessageDto Info(string text) => new() { Severity = ImportSeverities.Info, Text = text };

    /// <summary>A note about one cell, e.g. a field an update changes ('old' → 'new').</summary>
    public static ImportMessageDto Info(string? column, string? value, string text) =>
        new() { Severity = ImportSeverities.Info, Column = column, Value = value, Text = text };
}

/// <summary>One value of the file inside a message text: it starts at <see cref="Start"/> and has <see cref="Length"/> units.</summary>
public class ImportTextKey
{
    public int Start { get; set; }
    public int Length { get; set; }
}

/// <summary>
/// Marks the values of the file inside an import message, so the web client shows them as keys (a framed word) without
/// searching the text for them: <c>$"Giới tính '{ImportText.Key(gender)}' không hợp lệ."</c>.
///
/// <see cref="Key"/> wraps the value between two characters of Unicode's private use area, which never occur in a
/// message. <see cref="ImportMessageDto.Text"/> takes them out again when the text is set, and records the place of
/// each value; the quote marks of the template stay in the plain text. Use Key only in a text given to an
/// <see cref="ImportMessageDto"/>: anywhere else the marks would stay in the text.
/// </summary>
public static class ImportText
{
    // The start and the end of a marked value (private use characters U+E000 and U+E001)
    private const char KeyStart = '\uE000';
    private const char KeyEnd = '\uE001';

    /// <summary>The value, marked as a value of the file.</summary>
    public static string Key(object? value)
    {
        return KeyStart + (value?.ToString() ?? string.Empty) + KeyEnd;
    }

    /// <summary>The text without its marks, and the place of each marked value in it.</summary>
    public static (string Text, List<ImportTextKey> Keys) Parse(string marked)
    {
        var keys = new List<ImportTextKey>();
        if (marked.IndexOf(KeyStart) < 0)
        {
            return (marked, keys);
        }
        var plain = new System.Text.StringBuilder(marked.Length);
        var keyStartsAt = -1;
        foreach (var character in marked)
        {
            if (character == KeyStart)
            {
                keyStartsAt = plain.Length;
                continue;
            }
            if (character == KeyEnd)
            {
                if (keyStartsAt >= 0 && plain.Length > keyStartsAt)
                {
                    keys.Add(new ImportTextKey { Start = keyStartsAt, Length = plain.Length - keyStartsAt });
                }
                keyStartsAt = -1;
                continue;
            }
            plain.Append(character);
        }
        return (plain.ToString(), keys);
    }
}

/// <summary>Texts shared by every import.</summary>
public static class ImportTexts
{
    /// <summary>
    /// The largest Excel file an import takes, and the request that carries it: the upload adds its own envelope (field
    /// names, file name), so the request may be a little larger than the file. The controllers check the file itself
    /// against <see cref="MaxImportFileBytes"/> and refuse it with <see cref="FileTooLarge"/>; a request over
    /// <see cref="MaxImportRequestBytes"/> is stopped before it is read.
    /// </summary>
    public const long MaxImportFileBytes = 5 * 1024 * 1024;
    public const long MaxImportRequestBytes = 6 * 1024 * 1024;

    /// <summary>The refusal of a file over 5 MB, the same in every import (the web client says it before uploading).</summary>
    public const string FileTooLarge = "Chỉ hỗ trợ Excel file (.xlsx) không quá 5 MB.";

    /// <summary>OVR-13 all or nothing: the confirm is refused as a whole when any row is refused.</summary>
    public static string NothingImported(int refusedRows) =>
        $"Excel file có {RowCount(refusedRows)} lỗi nên không có row nào được nhập. Sửa các row lỗi rồi nhập lại toàn bộ Excel file.";

    /// <summary>
    /// A number of rows in the words of the import screens ("1 row", "15 rows"). The import texts call the parts of a
    /// file Sheet, Column and Row, as the web client's preview does, so one screen uses one set of words.
    /// </summary>
    public static string RowCount(int count)
    {
        if (count == 1)
        {
            return "1 row";
        }
        return $"{count} rows";
    }

    /// <summary>The note of a valid row when the file is refused because of other rows.</summary>
    public const string ValidButNotImported = "Row hợp lệ, nhưng chưa được nhập vì Excel file còn row lỗi.";

    public const string RowNotImported = "Không nhập row này.";
}

/// <summary>What the confirm step did with one row it was sent: imported, or refused with every reason.</summary>
public class ImportRowResultDto
{
    public int RowNumber { get; set; }
    public string Key { get; set; } = string.Empty;
    public bool Imported { get; set; }
    public List<ImportMessageDto> Messages { get; set; } = new();
}

/// <summary>
/// A row sent back to be written into the result workbook (the refused rows before confirming, or every row with its
/// result after confirming) (design B): the cell values as typed, in the
/// template's column order, and the row's messages.
/// </summary>
public class ImportInvalidRowDto
{
    public int RowNumber { get; set; }
    public List<string> Values { get; set; } = new();
    public List<ImportMessageDto> Messages { get; set; } = new();

    /// <summary>
    /// Labels of the cells SAWP changed on request (OVR-17 option: name capitalisation normalised for review). They get
    /// their own fill so the user sees every value SAWP wrote before importing the file again.
    /// </summary>
    public List<string> NormalisedColumns { get; set; } = new();
}
