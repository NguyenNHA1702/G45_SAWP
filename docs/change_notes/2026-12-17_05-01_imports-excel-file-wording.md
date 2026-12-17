# Import screens say "Excel file" instead of "tệp"

## Decision (user, 17/12/2026)

On the class, student and staff import screens, the file is called "Excel file" (English), as these screens already
say Sheet, column and row(s) (`2026-12-17_02-57_class-import-keys-and-rows.md`). Every file on these screens is an
Excel workbook.

## What changed (web client only)

76 texts: "tệp mẫu Excel" became "Excel file mẫu", "tệp Excel" became "Excel file", and every other "tệp" became
"Excel file". Examples:

| Before | After |
|---|---|
| Nhập xếp lớp từ tệp | Nhập xếp lớp từ Excel file |
| Tệp dữ liệu xếp lớp / Tệp nhân sự / Tệp Excel hồ sơ học sinh | Excel file dữ liệu xếp lớp / Excel file nhân sự / Excel file hồ sơ học sinh |
| Kiểm tra tệp, Chọn tệp khác, Tải tệp mẫu | Kiểm tra Excel file, Chọn Excel file khác, Tải Excel file mẫu |
| Kéo thả tệp vào đây, hoặc / Thả tệp vào đây / Vui lòng kéo thả một tệp. | Kéo thả Excel file vào đây, hoặc / Thả Excel file vào đây / Vui lòng kéo thả một Excel file. |
| Tải tệp đã đánh dấu lỗi (.xlsx) | Tải Excel file đã đánh dấu lỗi (.xlsx) |
| Tệp có 4 dòng lỗi: chưa dòng nào được nhập. | Excel file có 4 dòng lỗi: chưa dòng nào được nhập. |

Files: `ImportClassAssignmentsModal.tsx`, `ClassImportErrors.tsx`, `FileDropZone.tsx` (used only by the imports),
`ExcelImportModal.tsx`, `StaffImportModal.tsx`, `ImportResultParts.tsx`, `ClassesPage.tsx` (the import button and the
empty-year hint), `StudentsPage.tsx` (the template download toasts) and `utils/importResult.ts` (the check notes written
into the downloaded check file, e.g. "Kiểm tra: dòng lỗi – sửa rồi nhập lại toàn bộ Excel file.").

## Tests

- The Playwright specs and recordings that use these texts are updated (specs 14, 15, 16, 20, 29, 40; recordings
  class_import_one_mode, class_import_age_warnings, class_import_errors, import_file_drag_and_drop).
- Specs 11, 14, 15, 16, 20, 29, 34, 35 and 40: 52 passed, 3 skipped. Two skips in spec 11 are as before. Spec 34
  OVR23_03 needs a Draft school year that has classes; the demo database has none now.
- `tools/check_user_text_ids.py`: 0 findings. Web client type check and build pass.

## Left open

- Server texts still say "tệp", e.g. "Tệp có {n} dòng lỗi nên không có dòng nào được nhập. …" (`ImportResultDtos.cs`),
  "Tệp có cảnh báo chưa được xác nhận …" (`StaffImporter.cs`), "Tệp thiếu trang tính …" (`ClassImporter.cs`), and SRS
  messages such as MSG336 ("… tệp có thể là dữ liệu cũ."). SRS message texts stay as in the SRS.
- Other screens keep "tệp" (document requests, contact book attachments).
