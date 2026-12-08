using Core.DTOs;

namespace Services.Interfaces;

// Import workflow: planned redesign, see docs/import-workflow-redesign.md. Do not change the import flow, its
// validation messages or its result model unless the team agreed on the task; keep the rules listed there.
/// <summary>UC-69 Import Class Assignments into a Draft school year.</summary>
public interface IClassImporter
{
    /// <summary>Reads sheets "Classes" and "Students" of an .xlsx file; MSG41 when it cannot (E1).</summary>
    ApiResponse<ClassImportRowsDto> ParseWorkbook(Stream fileStream);

    /// <summary>Validates the rows against the Draft school year and shows what the import would do (step 3, A2).</summary>
    Task<ApiResponse<ClassImportPreviewDto>> PreviewAsync(int schoolYearId, ClassImportRowsDto rows, CancellationToken cancellationToken = default);

    /// <summary>Validates the rows again and imports the valid ones in one transaction (steps 4-6).</summary>
    Task<ApiResponse<ClassImportResultDto>> ImportAsync(int schoolYearId, ClassImportRowsDto rows, int? actorUserId = null, CancellationToken cancellationToken = default);

    /// <summary>The .xlsx template with both sheets, sample rows and instructions.</summary>
    byte[] GenerateTemplate();

    /// <summary>A result file (check result, refused rows or import result) in the template's layout with a "Kết quả" column.</summary>
    byte[] BuildResultWorkbook(ClassImportWorkbookDto rows);
}
