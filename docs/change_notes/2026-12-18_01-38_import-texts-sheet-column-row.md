# Import texts: Sheet, Column and Row everywhere

## Problem

On 17/12/2026 the web client's grouped message boxes started to name the parts of a file in English ("Column Giới
tính", "Row 8", "(3 rows)", "Sheet Lop"). The texts the server writes kept the Vietnamese words, so one import screen
mixed both, for example:

- the group line "Column Mã học sinh" above a refusal "Cột G có tiêu đề 'CCCD…' không có trong mẫu";
- "Row 2" next to "SĐT phụ huynh khác với dòng 3 …";
- "Lỗi ở 15 rows" above "Excel file có 15 dòng lỗi nên không có dòng nào được nhập".

## Requirement

Every import text names the parts of a file with Sheet, Column and Row, inside the Vietnamese sentence, so one screen
uses one set of words (decided 18/12/2026). SRS messages (MSG…) keep their SRS text.

## What changed

- Server (`ImportTemplateHeader.cs`, `StudentImporter.cs`, `StudentImporter.Updates.cs`, `StaffImporter.cs`,
  `ClassImporter.cs`, `ImportFileGuard.cs`, `ImportResultDtos.cs`, the import endpoints of the Students, Admin and
  Classes controllers): "Cột" → "Column", "dòng" → "row" or "rows", "trang" / "trang tính" → "sheet", e.g.
  - "Column G có tiêu đề 'CCCD phụ huynh' không có trong mẫu: cần column 'Quan hệ …'."
  - "Row 12 đặt cùng email này cho một phụ huynh khác.", "… khác với row 3 …", "… đã có ở row 5 của Excel file."
  - "Lớp 4A xuất hiện nhiều lần ở sheet Lop (rows 5, 6).", "Sheet HocSinh, row 3: …"
  - "Excel file có 15 rows lỗi nên không có row nào được nhập. …" (`ImportTexts.RowCount` writes "1 row" or "n rows").
  - The class import instructions in the template ("Excel file gồm 2 sheets …", "Row 1 của mỗi sheet là tên column …").
- The staff import's "no sheet" refusal now uses MSG114 itself (it had the same words as a literal).
- Web client: the import screens' own texts ("Không có row nào được lưu", "Rows bị bỏ qua", "Đã nhập row này.", the
  region labels "Rows lỗi" / "Rows cảnh báo" / "Rows có ghi chú", "2 sheets").
- `docs/import-spec.md`: a term for the wording; the N10 text. `docs/import-warnings.md`: the staff tick box text.

"trang Tài khoản phụ huynh" (a page of the app, not a sheet) and "xuống dòng" (a line break) keep their words.

## How it was tested

- Unit tests that check these texts were updated; all 1180 pass.
- Specs 14, 15, 16, 20, 29, 35, 40 (with their expected texts updated, and `scripts/make_import_xlsx.py`): 43 of 43 pass
  on a copy of the demo database.
- `tools/check_user_text_ids.py`: 0 texts with a requirement id. Type check and web build pass.

## Left open

- The demo videos recorded before this change show the old words; record them again to show the new ones.
