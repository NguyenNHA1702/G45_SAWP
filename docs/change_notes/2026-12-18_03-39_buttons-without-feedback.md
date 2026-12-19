# Buttons that did nothing, tabs that did not say they were open, a leave card wider than a phone

- **Written:** 18/12/2026, 03:39 UTC (clock checked against the internet); moved to its own branch
  `fix/buttons-feedback` (from `main` after pull request #117) on 19/12/2026, with the Parent attendance calendar's
  day buttons from note `2026-12-18_03-22`.
- This note describes the app on that day. Where it disagrees with the code or with `srs-overrides.md`, they win.

## Problem

Pressing every button and link of every screen once (on a copy of the demo database) found buttons with no visible
effect and one card wider than the screen:

- **Tabs that do not say which one is open:** the contact book tabs (Parent, Teacher), the Parent's request tabs
  ("Danh sách đơn đã gửi", "Chuyển lớp", …), the Teacher's leave status tabs ("Chờ GVCN xử lý", …) and the School
  Board's approval tabs. The open tab only had a different colour, so a screen reader could not tell which one was open.
- **"Gửi" under a contact book post** was enabled with an empty comment and did nothing when pressed.
- **"Tìm kiếm" (audit log) and "Lọc" (Admin users)** did nothing when the search and the page were unchanged: the list
  reloads only when one of them changes, so pressing the button again (to see new entries) did not reload it.
- **Parent attendance calendar:** a day without a record was a button that did nothing when pressed, and neither the
  selected day nor the active list filter ("Tất cả" / days with issues) said that it was chosen.
- **Teacher leave approval at 360 px:** a leave card with a long reason was 529 px wide. The card is a grid item, which
  does not shrink below its longest word, so one long word (a link, a code) widened it past the screen.

## Requirement

Every action control does what it says; the state of a control is announced (WCAG 4.1.2); no sideways scroll at the
screen's size (`docs/ui-guidelines.md`). 18/12/2026.

## What changed

- `aria-pressed` on the tab buttons of `EContactBookPage.tsx`, `TeacherContactBookPage.tsx`,
  `AdministrativeRequestsPage.tsx`, `LeaveApprovalPage.tsx` and `AdministrativeApprovalPage.tsx`, and on the Parent
  contact book's category filters (the class contact book view already had it).
- `EContactBookPage.tsx`, `TeacherContactBookPage.tsx`: "Gửi" is disabled while the comment is empty.
- `AuditLogsPage.tsx` (`handleSearch`), `UsersManagementPage.tsx` (the filter form): with the same search on page 1 the
  button reloads the list.
- `LeaveApprovalPage.tsx`: the card has `min-width: 0` and the reason wraps anywhere.
- `AuditLogsPage.tsx`: "Đi tới" is disabled while the page box is empty or holds the page already shown.
- `StudentAttendanceDetailView.tsx` (Parent attendance): a day without a record is a disabled day; the selected day and
  the active filter say so with `aria-pressed`.

## How it was tested

- In the browser: each control above gives an effect; the leave card with a 500-character reason containing a
  60-character word stays inside a 360 px screen.
- Type check and lint pass.
- On this branch (19/12/2026): type check, web build, lint (same warnings as `main`) and
  `tools/check_user_text_ids.py`; on a copy of the demo database, every button and link of every screen was pressed
  once again, each with a visible effect, and the contact book flows of the Teacher and the Parent work as before.

## Left open

- None. The browser's own `window.confirm` boxes this note listed were replaced by the app's confirmation dialog
  ([2026-12-19_01-21](2026-12-19_01-21_app-confirm-dialog.md)).
