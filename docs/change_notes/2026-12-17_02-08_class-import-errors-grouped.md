# Class import: errors grouped, no warnings tick box while the file has errors

## Problem

Two things on the preview of a class import (UC-21, the popup "Nhập xếp lớp từ tệp" of Office Staff) made a file with
mistakes hard to handle:

- **The tick box for the warnings was shown on a file with errors.** A file with refused rows and, say, a class without
  students showed "Tôi đã kiểm tra 6 cảnh báo ở trên với hồ sơ của trường." although nothing can be imported until the
  errors are fixed (OVR-13, all or nothing). It invited Office Staff to check warnings first, and the warnings of a
  file with errors can change once the errors are fixed.
- **Every refused row was one line of a table.** A sheet "HocSinh" with 300 rows without a student code gave a table of
  300 lines, each saying "Thiếu mã học sinh (Student code).", which filled the page.

## Decision

The errors are handled first: the warnings tick box shows only when the file has no errors. The warnings stay listed
(so Office Staff see them early), and the confirm button stays disabled while any row is refused, as before. The error
texts are unchanged; only the way they are shown changes, as for the age warnings (change note
`2026-12-16_22-52_class-import-warnings-grouped.md`).

## What changed (web client only)

- **`ClassImportErrors.tsx`** (new) replaces the table of refused rows:
  - title "{n} dòng lỗi – chưa dòng nào được nhập; sửa tệp rồi nhập lại toàn bộ";
  - one closable group per sheet and column, using the column each error already names (OVR-53), e.g.
    "Trang HocSinh, cột Student code";
  - when every row of a group has the same text, the text is shown once on the group's line with "({n} dòng)", and the
    rows under it are "Dòng 2 (Học Sinh Số 1 | 1A)"; otherwise each row line ends with its own error text;
  - the rows scroll in a box of at most 200 px; with at most 5 refused rows the groups start open, with more closed;
  - a row with errors in two columns is listed in both groups.
- **`ImportClassAssignmentsModal.tsx`:** the errors box now comes right after the counts and the download buttons,
  before the differences and the warnings; the tick box shows only when there are warnings and no refused rows.
- Styles: `.import-errors*` in `components.css` (text colours from role tokens, helper size).

In the example the 300 lines become one closed line: "Trang HocSinh, cột Student code: Thiếu mã học sinh (Student
code). (300 dòng)".

## Tests

- Playwright `tests/system/specs/14_class_import.spec.ts`:
  - new CI69_11: 300 rows without a student code and a class without students; one closed group with "(300 dòng)", a
    short box, the opened rows scroll, the warning is listed but the tick box is absent and the confirm button
    disabled; the fixed file brings the tick box back;
  - CI69_02 and CI69_09 now read the errors from the groups.
  - The spec (11 tests) passes.
- Web client lint (no new warnings) and build pass.

## Left open

- The student and staff imports list their row messages in their own scrolling box and were not changed.
