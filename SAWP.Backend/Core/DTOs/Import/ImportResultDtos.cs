namespace Core.DTOs;

// Import workflow: planned redesign, see docs/import-workflow-redesign.md. Do not change the import flow, its
// validation messages or its result model unless the team agreed on the task; keep the rules listed there.

/// <summary>How serious an import message is.</summary>
public static class ImportSeverities
{
    /// <summary>A rule is broken: the row is not imported.</summary>
    public const string Error = "Error";

    /// <summary>The row is imported, but something should be checked (e.g. over-age, guardian reused under another name).</summary>
    public const string Warning = "Warning";

    /// <summary>For information only.</summary>
    public const string Info = "Info";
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
}

/// <summary>
/// A refused row sent back to be written into the "invalid rows" workbook (design B): the cell values as typed, in the
/// template's column order, and the row's messages.
/// </summary>
public class ImportInvalidRowDto
{
    public int RowNumber { get; set; }
    public List<string> Values { get; set; } = new();
    public List<ImportMessageDto> Messages { get; set; } = new();
}
