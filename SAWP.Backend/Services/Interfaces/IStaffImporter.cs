using Core.DTOs;

namespace Services.Interfaces;

// Import workflow: planned redesign, see docs/import-workflow-redesign.md. Do not change the import flow, its
// validation messages or its result model unless the team agreed on the task; keep the rules listed there.
/// <summary>Staff account import by the System Administrator: template, preview, confirm, invalid rows (design C).</summary>
public interface IStaffImporter
{
    /// <summary>Reads and checks every row; writes nothing.</summary>
    Task<ApiResponse<List<StaffImportRowDto>>> PreviewAsync(Stream fileStream, CancellationToken cancellationToken = default);

    /// <summary>Checks every row again and creates the accounts of the valid rows (Disabled unless EnableNow).</summary>
    Task<ApiResponse<StaffImportResultDto>> ImportAsync(StaffImportConfirmDto request, int? actorUserId = null, CancellationToken cancellationToken = default);

    byte[] GenerateTemplate();

    /// <summary>The refused rows written back into the template with a "Kết quả" column (design B).</summary>
    byte[] BuildInvalidRowsWorkbook(IEnumerable<StaffImportRowDto> rows);
}
