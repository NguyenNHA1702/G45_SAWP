# Every date box reads DD/MM/YYYY; the school year name follows its dates

- **Written:** 18/12/2026, 11:54 UTC; moved to its own branch `fix/dates-dd-mm-yyyy` (from `main` after pull request
  #108) on 19/12/2026.
- This note describes the app on that day. Where it disagrees with the code or with `srs-overrides.md`, they win.

## Problem

After the school year form moved to the app's own date box (`DateInput`, note 2026-12-18_11-17), ten other date boxes
still used the browser's own `<input type="date">`, which shows the date in the device's format: 12/31/2026 on an
English computer. They were the leave request (from, to), the Parent's class transfer request (wished date), the audit
log filter (from, to), the date of birth in the new student form and in the student detail, and the dates of the three
request review dialogs (document issue date, Board's effective date, Office Staff's proposed transfer date).

In the same form, the school year name ("2027-2028") was typed by hand next to the two dates, and a name that did not
match the dates' years was refused, so the user typed the same years twice.

## Decision

- Every date box of the app reads and shows DD/MM/YYYY, whatever the language of the browser (18/12/2026).
- The school year name is not typed: it is the year of the start date and the year of the end date, shown read-only
  (18/12/2026).

## What changed

- `DateInput` has a new option `showError`. With it, the box keeps the typed text and shows its own error under
  itself, and reports the date as '' until it is right, so the form's "required" check stops the save:
  - "Ngày không hợp lệ: hãy nhập theo dạng DD/MM/YYYY." for text that is not a date (e.g. 12/31/2026);
  - "Ngày phải từ 18/12/2026 trở đi.", "Ngày không được sau …" or "Ngày phải từ … đến …" for a date outside the box's
    min / max (e.g. a leave day in the past, an end date before the start date).
  A new `required` option passes the browser's required check to the text box.
- The ten date boxes above use `DateInput` with `showError`; their limits (min, max), required flags and handlers are
  unchanged.
- `CreateSchoolYearModal.tsx`: the name field is read-only and shows `startYear-endYear` (empty while a date is
  missing), with the hint "Tự động theo năm của ngày bắt đầu và ngày kết thúc bên dưới." The rules of the name became
  rules of the dates: the start year must be within five years of now (error under the start date), and the end year
  must be the start year + 1 (error under the end date: "Năm của ngày kết thúc (2029) phải bằng năm của ngày bắt đầu
  (2027) + 1, để tên năm học là 2027-2028."). The server still checks the name it receives.
- The school year form shows every error under its own field (`components/common/FieldError.tsx`), and an answer of
  the server above the buttons, instead of one toast. This belongs to the form's rewrite above: the date rules and
  the errors under the dates are one change.

## How it was tested

- Type check, lint (no new warnings), web build, `tools/check_user_text_ids.py`.
- In the browser with the language set to English: the leave form shows the school's today as dd/mm/yyyy; 12/31/2026
  stays as typed with the error under the box; a past day says from which day it may be; an end date before the start
  date is refused under the end date. The new student form reads 15/03/2020 and refuses 03/15/2020.
- The school year form: the name cannot be typed and follows the dates; an end date two years after the start is
  refused under the end date and the name shows both years; an empty end date empties the name; a right date gives it
  back. Creating a school year, the duplicate year, the leave, request review, student and audit log flows still work.

- On this branch (19/12/2026): type check, web build, `tools/check_user_text_ids.py`; in an English browser on a copy
  of the demo database, the school year form (errors under the fields, the name following the dates, DD/MM/YYYY), the
  leave form and the new student form's date of birth.

## Left open

- The meal board's date picker (`DatePickerPill`) already shows its own dd/mm/yyyy label and was not changed.
