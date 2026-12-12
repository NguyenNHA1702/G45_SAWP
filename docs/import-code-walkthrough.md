# Batch imports – code walkthrough (UI → database)

How each Excel import travels through the system, so it can be followed and shown in the code: what the user does,
which component handles it, which API call it makes, which controller and service run, and which tables change.
The planned redesign and its open questions are in [import-workflow-redesign.md](import-workflow-redesign.md); the
generated test files are in [CAPSTONE_TEST_DOCS/](CAPSTONE_TEST_DOCS/).

Owner: the batch imports (student, class placement, staff) are handled by one owner in the team, who knows this path
end to end; changes go through them (see [system-parts.md](system-parts.md)).

Paths below are relative to `sawp-frontend/src/` (UI) and `SAWP.Backend/` (server). Functions are named rather than
line numbers, so the page stays true when lines move.

## Shared plumbing (all three imports)

| Layer | Where | What it does |
|---|---|---|
| API client | `services/apiClient.ts` | One axios instance; base URL `/api` (or `VITE_API_URL`); adds `Authorization: Bearer <token>` to every request |
| Response wrapper | `Core/DTOs/Common/ApiResponse.cs` (`ApiResponse<T>`) | Every endpoint returns `{ success, code, message, data, errors }`; `code` is an SRS message id (e.g. MSG48) |
| Access check | `[Authorize(Roles = "...")]` on each controller action | Role check on the server; the UI hiding a button is not the check |
| Data access | `Core/Interfaces/IUnitOfWork`, `Infrastructure/Data/ApplicationDbContext` | Repositories over EF Core; `BeginTransactionAsync` / `CommitTransactionAsync` wrap a whole import |
| Audit | `Services/Implementations/AuditService.LogActionAsync` | Writes one `AuditLogs` row per confirmed import (who, action, counts) |
| Row results | `Core/DTOs/Import/ImportResultDtos.cs`, `Services/Implementations/ImportResultWorkbook.cs`, `components/import/ImportResultParts.tsx`, `utils/importResult.ts` | The shared outcome and message model (`ImportMessageDto`), the invalid-rows workbook, the counters / badges / message list used by every import dialog |
| Messages | `Core/Constants/SystemMessages.cs`, `constants/messages.ts` | SRS message texts, the same ids on both sides |

## 1. Student and guardian import (UC-09) – Office Staff

**Screen:** menu **Hồ sơ học sinh** (`/students`) → **Nhập Excel**.

```text
StudentsPage ─► ExcelImportModal ─► studentApi ─► StudentsController ─► StudentImporter ─► tables
```

| Step | UI | UI code | API call | Controller | Service | Database |
|---|---|---|---|---|---|---|
| Template | "Mẫu Excel" (on the page) | `StudentsPage.handleDownloadTemplate` → `studentApi.downloadTemplate()` | `GET /api/students/import/template` | `StudentsController.DownloadTemplate` | `StudentImporter.GenerateExcelTemplateAsync` (9 columns, code and phone as text) | – |
| Preview | Choose an `.xlsx` file | `ExcelImportModal.handleFileChange` → `studentApi.parseExcel(file)` | `POST /api/students/import/parse` (multipart, ≤ 5 MB) | `StudentsController.ParseExcel` (checks size and type) | `StudentImporter.ParseExcelAsync`: refuses the old layout; reads each row as typed; `ValidateRowFields` (every error of the row); duplicate codes in the file and in the system; `PreviewGuardian` → `GuardianMatcher.Match` (new / reused / conflict by email) | **Reads only:** `Students`, `Guardians`, `SchoolYears`, `Classes` |
| Review | One counter per outcome (Tạo mới / Dùng hồ sơ có sẵn / Cảnh báo / Trùng / Lỗi), each a filter; outcome badge per row; every message under the table as "Lỗi – Cột: …" | `ExcelImportModal` (`outcomeOf`, `messagesOf`, `shownRows`), `components/import/ImportResultParts` (`OutcomeFilterBar`, `OutcomeBadge`, `RowMessageList`) | – | – | `StudentImporter.ParseExcelAsync` sets `Outcome` and `Messages` (`ImportMessageDto`: column, value as typed, SRS code, text) | – |
| Invalid rows | "Tải các dòng lỗi (.xlsx)" in the warning banner | `ExcelImportModal.handleDownloadInvalidRows` → `studentApi.downloadInvalidRows(rows)` | `POST /api/students/import/invalid-rows` | `StudentsController.DownloadInvalidRows` | `StudentImporter.BuildInvalidRowsWorkbook` → `ImportResultWorkbook.Build`: the template columns, values as typed, a "Kết quả" column, the named cells highlighted | – (nothing stored) |
| Name-case review (option) | Tick "Tự động chuẩn hóa viết hoa họ tên", then choose the file | `ExcelImportModal.downloadNameCaseReview` → `studentApi.downloadNameCaseReview(file, mode)` | `POST /api/students/import/normalize-names` | `StudentsController.DownloadNameCaseReview` (same upload checks as parse, `CheckImportUploadAsync`) | `StudentImporter.BuildNameCaseReviewWorkbookAsync`: re-cases the name cells that break only the capital-letter rule, runs `ParseExcelAsync` on the result, writes every row with `ImportResultWorkbook.Build` (`NormalisedColumns` → light blue cells) | – (nothing stored) |
| Confirm | "Xác nhận nhập N học sinh hợp lệ" (asks first if rows will be left out) | `ExcelImportModal.handleConfirmImport` → `studentApi.confirmImport({ validRows, ageWarningsAcknowledged, mode })` | `POST /api/students/import/confirm` | `StudentsController.ConfirmImport` (passes the user id) | `StudentImporter.ImportStudentsAsync`: checks every row again (`ValidateRowFields`, the client's preview is not trusted), re-matches guardians, in chunks of 500 inside one transaction | **Writes:** `Students` (new), `Guardians` (new or empty fields filled), `StudentGuardians` (link, primary contact), `AuditLogs` (`StudentBulkImport`) |
| Result | "Kết quả nhập dữ liệu" card; "Yêu cầu cấp tài khoản" | `ExcelImportModal` → navigates to `/office/account-requests?guardianIds=…` | – | – | – | – |

Key rules to point at: values checked as typed (`StudentValidationHelper`), guardians matched by email only (OVR-11,
`GuardianMatcher`), no user accounts created by the import (OVR-04), everything rolled back if a row fails at save.

## 2. Class placement import (UC-69) – Office Staff

**Screen:** menu **Lớp học** (`/classes`), Draft school year → **Nhập xếp lớp từ tệp**.

```text
ClassesPage ─► ImportClassAssignmentsModal ─► classApi ─► ClassesController ─► ClassImporter ─► tables
```

| Step | UI | UI code | API call | Controller | Service | Database |
|---|---|---|---|---|---|---|
| Template | "Tải tệp mẫu" | `ImportClassAssignmentsModal.handleDownloadTemplate` → `classApi.downloadClassImportTemplate()` | `GET /api/classes/import/template` | `ClassesController.DownloadClassImportTemplate` | `ClassImporter.GenerateTemplate` (sheets "Classes", "Students") | – |
| Preview | Choose the file and Replace / Merge | `handlePreview` → `classApi.previewClassImport(yearId, file, mode)` | `POST /api/classes/school-years/{id}/import/preview` | `ClassesController.PreviewClassImport` → `ParseWorkbook`, then `PreviewAsync` | `ClassImporter.PreviewAsync` → `BuildPlanAsync`: row checks (class name per grade, one class per teacher, student exists, age), change summary (classes / students added, removed, moved) | **Reads only:** `SchoolYears`, `Classes`, `ClassAssignments`, `StaffProfiles`, `Students` |
| Change mode / re-check | Switch Replace ↔ Merge | `handleModeChange` → `classApi.previewClassImportRows(...)` | `POST /api/classes/school-years/{id}/import/preview-rows` | `ClassesController.PreviewClassImportRows` | `ClassImporter.PreviewAsync` | Reads only |
| Confirm | "Xác nhận nhập N dòng hợp lệ" | `handleConfirm` → `classApi.confirmClassImport(yearId, rows)` | `POST /api/classes/school-years/{id}/import/confirm` | `ClassesController.ConfirmClassImport` | `ClassImporter.ImportAsync`: plan built again, one transaction | **Writes:** `Classes` (add / update / remove in Replace mode), `StaffProfiles` (homeroom teacher), `ClassAssignments`, `AuditLogs` (`ClassImportAssignments`) |

Key rules: only a Draft school year (OVR-06, BR-72), no automatic placement (BR-70), Replace vs Merge (UC-69 A2).

## 3. Staff account import – System Administrator

**Screen:** menu **Quản lý tài khoản** (`/admin/users`) → **Nhập Nhân sự (.xlsx)** → dialog `StaffImportModal`.

```text
UsersManagementPage ─► StaffImportModal ─► adminApi ─► AdminController ─► StaffImporter ─► tables
```

| Step | UI | UI code | API call | Controller | Service | Database |
|---|---|---|---|---|---|---|
| Template | "Tải tệp mẫu" | `StaffImportModal.handleTemplate` → `adminApi.downloadStaffImportTemplate()` | `GET /api/admin/staff/import/template` | `AdminController.DownloadStaffImportTemplate` | `StaffImporter.GenerateTemplate` (8 columns; sheet "HuongDan" lists the accepted role labels) | – |
| Preview | "Chọn tệp Excel (.xlsx)" | `StaffImportModal.handleFile` → `adminApi.previewStaffImport(file)` | `POST /api/admin/staff/import/preview` (≤ 10 MB) | `AdminController.PreviewStaffImport` | `StaffImporter.PreviewAsync` → `ReadRows`, `CheckRowsAsync`: the account-form rules (UC-53) as typed, role exactly one of "Giáo viên", "Giáo vụ / Văn phòng", "Nhân viên Bếp / Bán trú", "Ban Giám hiệu" (no Parent, no System Administrator), email / staff code unique in the system and in the file; a file in the old layout (with a Tên đăng nhập column) is refused with its own reason; outcome Create / Duplicate / Error with messages | **Reads only:** `Users`, `StaffProfiles`, `Roles` |
| Invalid rows | "Tải các dòng lỗi (.xlsx)" | `handleDownloadInvalid` → `adminApi.downloadStaffInvalidRows(rows)` | `POST /api/admin/staff/import/invalid-rows` | `AdminController.DownloadStaffInvalidRows` | `StaffImporter.BuildInvalidRowsWorkbook` → `ImportResultWorkbook.Build` | – |
| Confirm | "Bật tài khoản ngay" (optional), "Xác nhận nhập N tài khoản hợp lệ" (asks first if rows will be left out) | `handleConfirm` → `adminApi.confirmStaffImport({ rows, enableNow })` | `POST /api/admin/staff/import/confirm` | `AdminController.ConfirmStaffImport` (passes the user id) | `StaffImporter.ImportAsync`: checks every row again, creates the valid accounts in one save – **Disabled** (OVR-07), or Pending Activation with an activation link when "enable now" | **Writes:** `Users`, `UserRoles`, `StaffProfiles`, `AuditLogs` (`StaffBulkImport`); `VerificationTokens` only with "enable now" |
| Result | "Kết quả nhập dữ liệu" card | `StaffImportModal` (`result`) | – | – | – | – |

The template has no username column: the email address is the sign-in name (OVR-09 in
[srs-overrides.md](srs-overrides.md)).

## Where to look when a reviewer asks…

| Question | Answer in the code |
|---|---|
| "Where is this field checked?" | `StudentImporter.ValidateRowFields` (import), `StudentValidationHelper` / `TextValidationHelper` (rules), `utils/validation.ts` (same rules in the browser) |
| "What if the file is edited after the preview?" | The confirm step re-checks every row on the server (`ImportStudentsAsync`, `ClassImporter.ImportAsync`) |
| "What if saving fails half-way?" | One transaction per import; `RollbackTransactionAsync` in the `catch` |
| "How do you know who imported what?" | `AuditLogs` row written by `AuditService.LogActionAsync` with the counts |
| "Can a teacher call this API?" | No – `[Authorize(Roles = "OfficeStaff")]` / `"Admin"` on the controller actions |
| "Is the test data real?" | Generated from `docs/CAPSTONE_TEST_DOCS/import_test_cases.yaml`; unit tests `StudentImporterTests.ImportTestCasesYaml_*` check every expected result |
