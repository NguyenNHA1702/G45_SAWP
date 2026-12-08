using Core.DTOs;

namespace Services.Interfaces;

// Import workflow: planned redesign, see docs/import-workflow-redesign.md. Do not change the import flow, its
// validation messages or its result model unless the team agreed on the task; keep the rules listed there.
public interface IStudentImporter
{
    Task<ApiResponse<List<ImportStudentRowDto>>> ParseExcelAsync(Stream fileStream, CancellationToken cancellationToken = default);

    /// <summary>The preview in a mode (OVR-13): new only or update only.</summary>
    Task<ApiResponse<List<ImportStudentRowDto>>> ParseExcelAsync(Stream fileStream, string mode, CancellationToken cancellationToken = default);
    Task<ApiResponse<ImportStudentsResultDto>> ImportStudentsAsync(ImportStudentsConfirmDto request, int? actorUserId = null, CancellationToken cancellationToken = default);
    Task<byte[]> GenerateExcelTemplateAsync(CancellationToken cancellationToken = default);

    /// <summary>The refused preview rows written back into the template with a "Kết quả" column (design B).</summary>
    byte[] BuildInvalidRowsWorkbook(IEnumerable<ImportStudentRowDto> rows);

    /// <summary>
    /// OVR-17 option: the uploaded file checked with every student and guardian name re-cased that breaks only the
    /// capital-letter rule, written back with a "Kết quả" column, the changed cells in their own colour. Nothing is
    /// stored; the user reviews the file and imports it again.
    /// </summary>
    Task<ApiResponse<byte[]>> BuildNameCaseReviewWorkbookAsync(Stream fileStream, string mode, CancellationToken cancellationToken = default);
}
