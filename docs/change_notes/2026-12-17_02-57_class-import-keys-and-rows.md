# Class import preview: file names and values as keys, "row(s)", no click on a text selection

## Problem

On the class import preview (UC-21, popup "Nhập xếp lớp từ tệp"):

- The line of an error group read "Trang Lop, cột Class name: Thiếu tên lớp (Class name).". The sheet and column names
  are the file's own names, but they looked like the words around them, and "Trang" / "cột" did not match the names
  Office Staff see in Excel.
- Values from the file, such as the class 1A in "Lớp 1A chưa có học sinh nào.", were not set apart either.
- Counts said "dòng" ("300 dòng lỗi", "(300 dòng)", "Dòng 2", "Xác nhận nhập 5 dòng").
- Dragging over the text of a group header to copy it opened or closed the group, and dragging over the text of the
  file box opened the file picker.

## Decision (user, 17/12/2026)

- "Sheet" and "column" instead of "Trang" and "cột"; "row" / "rows" instead of "dòng".
- Sheet names, column names and values from the file are styled as keys (a soft violet background with a border).
- A click that only ends a text selection does nothing; a plain click still works.

## What changed (web client only)

- `components/import/TextWithKeys.tsx` (new): shows a message with given values marked as keys where they stand as whole
  words ("1A" in "Lớp 1A." but not inside "11A"). The server's texts are unchanged.
- `ClassImportErrors.tsx`: group line "Sheet [HocSinh], column [Student code]: …"; count "(300 rows)", "(1 row)"; title
  "Lỗi ở 300 rows – chưa có dữ liệu nào được nhập; sửa tệp rồi nhập lại toàn bộ"; each row "Row 2 [cell] [cell]" with
  its filled cells as keys (`cells` replaces the joined `content`); in an error text the error's value, the row's cells
  and the sheet names are marked; the download hint names the column [Kết quả].
- `ClassImportWarnings.tsx`: class warnings mark the sheet and class names ("Lớp [1A] có 114 học sinh, …"); the student
  lists mark the class name and each student code.
- `ImportClassAssignmentsModal.tsx`: counts "Sheet [Lop]: 2 rows hợp lệ, 0 rows lỗi"; button "Xác nhận nhập 5 rows".
- `utils/textSelection.ts` (new): `isTextSelected()` and `rowCountText()`. The group headers (`<summary>`) of both boxes
  and the file box (`FileDropZone`) ignore a click while text is selected.
- `components.css`: `.import-key` (text colour from the role token, contrast above 12:1), `.import-errors__place`.

## Tests

- `tests/system/specs/14_class_import.spec.ts`: the new wording; the keys in the group line, the count cards, an error
  text (9Z, Lop) and a class warning (3A); a drag selection over a group header leaves the group closed. 11/11 passed.
- `tests/system/specs/40_file_drop.spec.ts` FD_03: a drag selection over the file box's text opens no file picker. 3/3
  passed. The recording `class_import_one_mode.rec.ts` uses the new button text.
- Web client type check, lint (no new warnings) and build pass; screenshots of both boxes checked.

## Left open

- The result file after confirming still says "Đã nhập dòng này." (generated file text, not changed).
- The student and staff import screens keep "dòng" and their own message layout.
- A double click to select a word still opens a group on its first click.
