# Long confirmations stay readable; attendance name buttons say what they show

- **Written:** 20/12/2026, 07:50 UTC, branch `fix/long-confirm-and-name-labels` (from `main` after pull request #130).
- This note describes the app on that day. Where it disagrees with the code or with `srs-overrides.md`, they win.

## Problem

1. **Parent accounts confirmation with many guardians.** Office Staff can tick guardians on several pages and create
   all their Parent accounts at once (UC-14). The confirmation (MSG325) lists every chosen guardian. With 85 of them
   it opened scrolled to the bottom, because the browser moves the focus to the dialog's buttons: the title and the
   question "Tạo 85 tài khoản phụ huynh? …" were out of view, and the list was 2,437 px tall at 1280 x 800 (4,666 px on
   a 360 px phone). `ConfirmDialog` is a native `<dialog>` without a height limit, so the whole dialog scrolled.
2. **Attendance sheet, name buttons.** The student's name and code open the parents' contact details. The button's
   accessible name was "Liên hệ phụ huynh của <name>", which does not contain the code the button shows, and the
   button's own text read "<name><code>" with no space. An accessibility check (axe, "label-content-name-mismatch",
   WCAG 2.5.3 Label in Name) failed on every row: a user of speech input says what they see, and the name did not
   match it.

## Requirement

`docs/ui-guidelines.md` (popups, WCAG 2.2 AA); found by a full check of the screens on 20/12/2026.

## What changed

- **`styles/components.css`:** an open `.dialog` (every `ConfirmDialog`, including the app's `useConfirm`) is a column
  at most the window's height minus 32 px; only its body scrolls, so its title and buttons always stay in view.
- **`pages/OfficeStaffPortal/AccountRequestsPage.tsx`:** the list of chosen guardians has its own framed scroll box (at
  most 40 % of the window or 320 px), and so has the list of guardians who cannot get an account (at most 20 % or
  160 px); both can be focused, so the keyboard scrolls them.
- **`components/attendance/AttendanceRosterTable.tsx`:** the button's accessible name is "<name> <code>, liên hệ phụ
  huynh", starting with the text it shows, and a space now separates the name and the code in the button's text.

## How it was checked

- Type check, web build, lint (same warnings as `main`) and `tools/check_user_text_ids.py` pass.
- In the browser on a copy of the demo database: with 85 guardians chosen, the confirmation shows its title, the
  question and both buttons inside the window at 1280 x 800 and at 360 x 740, and the list scrolls in its box; the
  Teacher's attendance sheet passes the axe accessibility check; pressing a name or the avatar still opens the parents'
  contact details; the other confirmations (deleting a comment, the Parent accounts flows) work as before.

## Left open

- The admin Parent accounts table's scroll box cannot be reached with the keyboard (requirements gap GAP-09h).
