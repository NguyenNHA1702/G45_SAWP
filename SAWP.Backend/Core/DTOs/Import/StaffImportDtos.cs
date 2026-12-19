using Core.Common;
namespace Core.DTOs;

// Import workflow: planned redesign, see docs/import-workflow-redesign.md. Do not change the import flow, its
// validation messages or its result model unless the team agreed on the task; keep the rules listed there.

/// <summary>One row of the staff import file, as typed (only leading/trailing spaces removed), with its result.</summary>
public class StaffImportRowDto
{
    public int RowNumber { get; set; }
    [VietnameseText]
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }

    /// <summary>The role label as typed; one of the labels the app shows (e.g. "Giáo viên").</summary>
    public string Role { get; set; } = string.Empty;
    public string? StaffCode { get; set; }
    public string? Position { get; set; }
    public string? Department { get; set; }

    public bool IsValid { get; set; } = true;

    /// <summary><see cref="ImportRowOutcomes"/>: Create, Duplicate or Error.</summary>
    public string Outcome { get; set; } = ImportRowOutcomes.Create;
    public List<ImportMessageDto> Messages { get; set; } = new();
}

public class StaffImportConfirmDto
{
    public List<StaffImportRowDto> Rows { get; set; } = new();

    /// <summary>"Kích hoạt tài khoản ngay": Pending Activation with an activation link instead of Disabled (UC-54, OVR-07).</summary>
    public bool EnableNow { get; set; }

    /// <summary>
    /// The Administrator has read the warnings of the file (for example MSG338) and still imports it (BR-77: warnings do
    /// not refuse a row but are acknowledged before confirming).
    /// </summary>
    public bool WarningsAcknowledged { get; set; }
}

public class StaffImportResultDto
{
    public int CreatedCount { get; set; }
    public int SkippedCount { get; set; }
    public bool EnableNow { get; set; }

    /// <summary>Emails of the new accounts whose activation link could not be sent (only with EnableNow).</summary>
    public List<string> ActivationLinksNotSent { get; set; } = new();

    /// <summary>Every row with its outcome after the import (Create = account created).</summary>
    public List<StaffImportRowDto> Rows { get; set; } = new();
}
