# School year form: dates typed and shown as DD/MM/YYYY

- **Written:** 18/12/2026, 11:17 UTC; moved to its own branch `fix/dates-dd-mm-yyyy` (from `main` after pull request
  #108) on 19/12/2026.
- This note describes the app on that day. Where it disagrees with the code or with `srs-overrides.md`, they win.

## Problem

The new school year form says "Định dạng ngày tháng: DD/MM/YYYY", but its two date boxes were the browser's own date
box (`<input type="date">`). That box shows the date in the format of the browser or the device, and the page cannot
change it: on an English computer the suggested end of the year, 31 May, was shown as 05/31/2028. A user following
the hint typed day first and got another date, or none.

## Decision

The form's hint is right: Vietnamese dates are day first, as everywhere else in the app. The date boxes must read and
show DD/MM/YYYY whatever the language of the browser (18/12/2026).

## What changed

- `sawp-frontend/src/components/common/DateInput.tsx`, the app's shared date box (a text box plus a calendar button):
  - it now shows dates as dd/mm/yyyy (before: dd-mm-yyyy); it still reads both separators, so "1-9-2027" becomes
    01/09/2027;
  - new optional props `ariaInvalid` and `ariaDescribedBy`, for a form that shows its errors under the field;
  - new optional prop `onTextStateChange`: the caller is told whether the typed text is a date, empty, or not a date.
    With it, text that is not a date is kept as typed and reported, instead of being put back to the last date
    without a word. Without it (the other screens), the box works as before.
- `sawp-frontend/src/components/classes/CreateSchoolYearModal.tsx`: both dates use `DateInput`. Text that is not a date
  (e.g. 05/31/2028, month first) is refused under its box: "Ngày không hợp lệ: hãy nhập theo dạng DD/MM/YYYY, ví dụ
  01/09/2027."
- The other screens that use `DateInput` (attendance date, absence follow-up, school calendar) now show slashes too.

## How it was tested

- Type check, lint (no new warnings) and the web build.
- In the browser with the language set to English (en-US): the suggested dates are shown as 01/09/… and 31/05/…;
  "05/31/2028" stays as typed and shows the error under the box with the box marked; "31/05/2028" clears the error;
  "1-9-2027" is shown as 01/09/2027. Creating a school year still works, and the attendance, follow-up and school
  calendar date boxes read and show dd/mm/yyyy.

## Left open

- Ten other date boxes still use the browser's own date box and show the device's format: the leave request (2), the
  Parent's administrative request, the audit log filter (2), the student form's date of birth, the student detail, and
  the three request review dialogs.
