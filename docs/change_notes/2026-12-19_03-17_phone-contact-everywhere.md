# The shared phone buttons everywhere; ContactActions removed

- **Written:** 19/12/2026, 03:17 UTC, on branch `fix/roster-print` together with the roster print change
  ([2026-12-18_03-21](2026-12-18_03-21_roster-print-and-phone-buttons.md)).
- This note describes the app on that day. Where it disagrees with the code or with `srs-overrides.md`, they win.

## Problem

Since 18/12 the shared `PhoneContact` (call, copy, Zalo) shows phone numbers on the student record, the attendance
contact popup and the roster. Three Parent screens still used the older `ContactActions` pills for the homeroom
Teacher's number: the child's card on the Parent dashboard (`/parent/children`), the title of the Parent attendance page
(`/parent/attendance`) and the contact row of an unexcused absence in the attendance list (table and phone card). The
same action looked different on each screen, and the pills had no screen reader label saying whose number it was.

On the attendance page, the month calendar was also wider than a 320 px screen: its seven columns could not shrink
below their content, so the Sunday column ("CN") reached 323 px and the page scrolled sideways.

## Requirement

`docs/ui-guidelines.md`: one shared component per job; phone screens (the Parent portal) work at 360 x 640 and fit at
320 px without sideways scroll, with `minmax(0, 1fr)` grid columns.

## What changed

- `pages/ParentPortal/ChildDashboardPage.tsx`, `pages/ParentPortal/ChildAttendancePage.tsx` and
  `components/attendance/StudentAttendanceDetailView.tsx` (both places): `PhoneContact` with `compact` in place of
  `ContactActions`, with the owner label "giáo viên chủ nhiệm <name>" for screen readers.
- `components/common/ContactActions.tsx` is deleted: nothing uses it any more.
- The attendance month calendar (`StudentAttendanceDetailView.tsx`): `repeat(7, minmax(0, 1fr))` columns, a gap that
  shrinks with the screen, and day buttons that may shrink (`minWidth: 0`, no padding).

## How it was checked

- Type check and web build pass; lint shows the same warnings as `main`; `tools/check_user_text_ids.py` finds none.
- In the browser on a copy of the demo database, as parent1 at 360 and 320 px (touch): the teacher's call, copy and
  Zalo buttons on the dashboard card and under the attendance page title stay inside the page and nothing scrolls
  sideways; the calendar's last column ends inside the screen. The student record at 1024 px (Office Staff), 360 and
  320 px (Parent) and 360 px (Teacher) keeps its phone buttons inside their cards.

## Left open

- None.
