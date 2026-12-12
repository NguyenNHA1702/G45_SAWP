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
    public string Severity { get; set; } = ImportSeverities.Error;
    public string? Column { get; set; }
    public string? Value { get; set; }
    public string? Code { get; set; }
    public string Text { get; set; } = string.Empty;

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

/// <summary>Texts shared by every import.</summary>
public static class ImportTexts
{
    /// <summary>OVR-13 all or nothing: the confirm is refused as a whole when any row is refused.</summary>
    public static string NothingImported(int refusedRows) =>
        $"Tệp có {refusedRows} dòng lỗi nên không có dòng nào được nhập. Sửa các dòng lỗi rồi nhập lại toàn bộ tệp.";

    /// <summary>The note of a valid row when the file is refused because of other rows.</summary>
    public const string ValidButNotImported = "Dòng hợp lệ, nhưng chưa được nhập vì tệp còn dòng lỗi.";

    public const string RowNotImported = "Không nhập dòng này.";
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
