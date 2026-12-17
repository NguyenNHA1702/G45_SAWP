# Student and staff imports: grouped errors, one marked file, no tick boxes while rows are refused

## Problem

The class import preview was reworked on 16-17/12 (change notes 2026-12-16_22-52 to 2026-12-17_03-14): errors and
warnings grouped by sheet and column, one download (the whole file with its errors marked), no warnings tick box while
rows are refused, "row(s)" wording, file names and values styled as keys, a text selection that does not open a group.
The student and staff imports still had the old preview:

- one line per row with messages under the table, so 300 rows without a student code filled the page;
- "Tải kết quả kiểm tra" and "Tải các dòng lỗi" before confirming. Every import is all or nothing (OVR-13), so the
  refused rows alone, fixed and imported again, leave the valid rows out;
- the warnings tick boxes (age, record, staff warnings) and "Bật tài khoản ngay" shown next to errors, although the
  file cannot be confirmed until the errors are fixed.

## Decision

The user asked to apply the class import fixes to the other import flows (17/12/2026).

## What changed

- `components/import/ImportMessageGroups.tsx` (new): the grouped box of the class import, made general. One box per
  severity: errors (red, with the marked-file download), warnings (amber) and notes (plain: the changes an update will
  save, "'A' → 'B'", and the guardian record a row reuses). Groups by sheet (when the file has several) and column;
  a shared text once on the group line; each row as "Row N", its identifier as a key and the name. The identifier is
  left out only when the text already quotes it.
- `components/classes/ClassImportErrors.tsx`: now turns the class rows into that box's rows (same look and test ids).
- `ExcelImportModal.tsx` (students) and `StaffImportModal.tsx` (staff):
  - the per-row message list under the table is replaced by the three boxes (the notes leave out refused rows);
  - before confirming, one download when rows are refused: `Hoc_sinh_danh_dau_loi.xlsx` / `Nhan_su_danh_dau_loi.xlsx`,
    every row of the file with only its errors in "Kết quả"; the check-result and refused-rows files are gone. After
    confirming, "Tải kết quả nhập" stays;
  - the warnings tick boxes and "Bật tài khoản ngay" show only when no row is refused;
  - "Row" column header, counts as "N rows" (`rowCountText`).
- `ImportResultParts.tsx`: `ImportDownloads` keeps only the after-confirm download; `RowMessageList` removed (unused).
  `importResult.ts`: `plannedNote` removed (unused).
- `components.css`: `.import-errors--warning` and `.import-errors--info`.
- `docs/import-spec.md`: IMP-R02, IMP-R04 and IMP-R15.

## Tests

- New test helper `tests/system/lib/import-groups.ts` reads a row's messages from the groups (also from closed groups
  and from shortened values).
- Specs 14, 15, 16, 17, 24, 29, 34, 35 and 40: 54 passed, 1 skipped (OVR23_03 needs a Draft year with classes). Spec 16
  now checks the marked files of both imports and that the old downloads are gone; spec 29 checks the staff tick box
  wording "1 row".
- Type check, lint, build; `tools/check_user_text_ids.py`: no findings.

## Left open

- Server texts still say "dòng" (e.g. "Excel file có 4 dòng lỗi …", "Không nhập dòng này."); only the screens' own
  texts say "row(s)".
- The demo videos of the student and staff imports show the old preview until recorded again.
