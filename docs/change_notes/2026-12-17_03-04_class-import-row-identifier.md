# Class import errors: only the row's identifier, long values shortened

## Problem

After the change of 02:57 (`2026-12-17_02-57_class-import-keys-and-rows.md`), each refused row of the class import
preview listed every filled cell of the row as a key, and the error text quoted the wrong value again. A class name typed
by mistake made a long line, and the value could not wrap:

    Row 47 HS2026046 Võ Bảo Tâm fashfuoihqweuirhhhh…(80 characters): Lớp fashfuoihqweuirhhhh…(80 characters) không có ở trang Lop.

The key style kept each value on one line (`white-space: nowrap`), so such a value pushed the box sideways, which the
UI guidelines do not allow.

## Decision (user, 17/12/2026)

Show only what identifies the row, show the wrong value once, shorten long values, and let keys wrap.

## What changed (web client only)

- `ClassImportErrors.tsx`: a row line is "Row 47 [HS2026046] Võ Bảo Tâm" – the identifier (student code on sheet
  HocSinh, class name on sheet Lop) as a key, then the student's name as typed in plain text. The identifier is left
  out when the error is about its own cell, because the error text already quotes it ("Row 5: Không tìm thấy học sinh
  có mã [ZZ_UNKNOWN_999]."). In an error text the error's value, the identifier and the sheet names are marked.
  `ClassImportRefusedRow` has `identifier`, `identifierColumn` and `name` instead of `cells`.
- `components/import/KeyValue.tsx` (new): a key of a file value. A value over 30 characters shows its first 12 and last 8
  characters around "…" ("fashfuoihqwe…hhhhhhhh"); the whole value is in the tooltip (`title`) and in the marked file.
  Used by `TextWithKeys` and the warnings box.
- `components.css`: `.import-key` wraps (`overflow-wrap: anywhere`) instead of `white-space: nowrap`.
- `ImportClassAssignmentsModal.tsx`: the re-import banner's text is in one `<span>`. `.banner` is a flex row, so the
  loose text around `<strong>thay thế</strong>` was laid out as three narrow columns.

## Tests

- `tests/system/specs/14_class_import.spec.ts`:
  - CI69_09: a student row with an 80-character class name; the group shows the value shortened, its tooltip holds the
    whole value, the row line is "Row 4 [code] [name]", and the errors box is not wider than its space; a screenshot is
    attached.
  - CI69_11: a row without a student code shows "Row 2 Học Sinh Số 1" (no identifier, no class name).
  - 11/11 passed.
- Web client type check, lint (no new warnings) and build pass; screenshots checked.

## Left open

- A group with one row shows its error text on the group line and only "Row N …" under it.
