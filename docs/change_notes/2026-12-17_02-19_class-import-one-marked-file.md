# Class import: one download before confirming, the whole file with its errors marked

## Problem

The preview of a class import (UC-21, the popup "Nhập xếp lớp từ tệp" of Office Staff) offered the two downloads of the
student and staff imports:

- "Tải kết quả kiểm tra (.xlsx)": every row with what the import would do with it ("Kiểm tra: hợp lệ, sẽ nhập khi đã
  sửa hết các dòng lỗi của tệp.");
- "Tải các dòng lỗi (.xlsx)": only the refused rows, with the hint "sửa rồi nhập lại chính tệp đó".

Neither fits the class import. It has one mode: every import replaces the whole Draft school year's classes and class
assignments (OVR-56), and nothing is imported while a row is refused (OVR-13). Example: a file of 300 students with 2
wrong rows. Fixing the 2 rows of the refused-rows file and importing that file "again" would replace the Draft with
those 2 students. The check-result file's notes describe a partial outcome per row that cannot happen.

## Decision

Before confirming, the class import offers one file, only when rows are refused: the whole file with its errors marked.
It is the file Office Staff fix and import again. The student and staff imports keep their downloads.

## What changed (web client only)

- `ImportClassAssignmentsModal.tsx`: the preview no longer shows `ImportDownloads`. The download `marked` sends every
  row of both sheets to the existing result-file endpoint with only its errors (a valid row gets an empty "Kết quả");
  file name `Xep_lop_danh_dau_loi.xlsx`. The check and refused-rows files and the "Kiểm tra: …" row notes are gone.
  After confirming, the result file stays ("Tải kết quả nhập (.xlsx)", now a plain button).
- `ClassImportErrors.tsx`: the errors box has the button "Tải tệp đã đánh dấu lỗi (.xlsx)" under its title, with the
  hint "Toàn bộ tệp, mỗi ô lỗi được đánh dấu và cột "Kết quả" ghi lỗi của dòng. Sửa ngay trong tệp này rồi nhập lại
  toàn bộ tệp."
- `components.css`: `.import-errors__download`.
- `docs/import-spec.md`: IMP-R04 and IMP-R15 say what the class import offers and why.

## Tests

- Playwright `tests/system/specs/14_class_import.spec.ts`:
  - CI69_03: no check-result or refused-rows button; the marked file holds the error and the valid rows and no
    "Kiểm tra:" note; the marked file, uploaded again as it is, is read and gives the same error.
  - CI69_09: the marked file names the column of the error.
  - The spec (11 tests) passes.
- Web client type check, lint (no new warnings) and build pass.

## Left open

- After a successful confirm the result file says "Đã nhập dòng này." on every row (all or nothing), so it adds little.
  It was kept; removing it is a small follow-up if the team agrees.
- The warnings are still not written into the file (GAP-03 item 1).
