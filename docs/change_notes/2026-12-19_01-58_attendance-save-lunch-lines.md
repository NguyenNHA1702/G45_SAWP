# Attendance save dialog: the lunch lines say what the save does

- **Written:** 19/12/2026, 01:58 UTC. The change was made on 18/12/2026 (notes `2026-12-18_03-22` and `2026-12-18_05-41`,
  together with other changes) and moved to its own branch `fix/attendance-save-lunch-lines` (from `main` after pull
  request #113).
- This note describes the app on that day. Where it disagrees with the code or with `srs-overrides.md`, they win.

## Problem

The save confirmation "Xác nhận lưu điểm danh" said "Không có học sinh vắng có phép mới cần trừ suất ăn." whenever no
student became excused absent with this save. Since 15/12 a leave request cancels the meal **when it is sent**
([2026-12-15_10-53](2026-12-15_10-53_leave-takes-effect-when-sent.md)), so students absent under a leave request had
their meal cancelled already, and the sentence read as if no meal changed. The line also promised to cancel meals
after the lunch cutoff, which the server does not do, and said nothing about lunches the save gives back.

Example: two children are absent under leave requests and one more is marked excused absent today before the cutoff.
The dialog should say that two meals were already cancelled by the leave requests and that this save cancels one more.

## Requirement

Texts describe what the app does (UC-24, ATT-10: only a new excused absence in the morning cancels the day's lunch, and
only before the lunch cutoff; OVR-74 for the leave timing).

## What changed

- **`hooks/useAttendanceSheet.ts`, `impact`:** counts what the save does, following the server's save
  (`AttendanceService.RecordDailyAttendanceAsync`): lunches change only for the morning session and only for students
  whose status this save changes.
  - `cancelledByLeave`: students absent under a leave request whose lunch was cancelled when the Parent sent it;
  - `lunchToCancel`: new excused absences whose lunch is still active (cancelled before the cutoff);
  - `lunchToRestore`: students changed from excused absent to present or late whose lunch this sheet cancelled earlier;
  - `attendingDespiteLeave`: students with a leave request marked present or late (the meal cancelled by the request is
    not given back; the server warns about each one).
- **`pages/TeacherPortal/AttendancePage.tsx`, `SaveLunchImpact`:** the dialog lists one line per count under
  "Suất ăn bán trú:"; with none of them it says "Lần lưu này không thay đổi suất ăn nào."
- **New `docs/attendance-save-lunch-message.md`:** follows these lines from the database to the screen, so a reader can
  check that they tell the truth.

## How it was checked

- Type check and web build pass; lint shows the same warnings as `main`; `tools/check_user_text_ids.py` finds none.
- In the browser as teacher1 on a copy of the demo database: marking a student excused absent and pressing "Lưu" shows
  the dialog with "Suất ăn bán trú:" and the lines, never the old sentence; the dialog was cancelled, so nothing was
  saved.

## Left open

- The dialog cannot tell whether the cutoff has passed (the sheet does not carry it), so it says "only before the lunch
  cutoff"; the server's result after saving says what it did.
