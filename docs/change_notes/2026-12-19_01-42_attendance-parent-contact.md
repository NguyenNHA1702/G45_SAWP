# Attendance sheet: the parents' contact details one press away

- **Written:** 19/12/2026, 01:42 UTC. The change was made on 18/12/2026 (notes `2026-12-18_03-22` and `2026-12-18_05-41`,
  together with other changes) and moved to its own branch `feature/attendance-parent-contact` (from `main` after pull
  request #112).
- This note describes the app on that day. Where it disagrees with the code or with `srs-overrides.md`, they win.

## Problem

To call a family about a child's absence, the homeroom Teacher had to leave the attendance sheet and look the student up
on the roster. The "Liên hệ" button opens the contact notes of an unexcused absence, but not the number to call. The
student's round avatar looked like a button but did nothing.

Example: at 8:00 a child is missing without a leave request. The Teacher wants to call the mother at once, but the
sheet shows only the name; the number is two screens away.

## Requirement

The Teacher reaches the parents from the sheet by pressing a student's name, code or avatar, and from the contact notes
(18/12/2026). Texts describe what the app does (UC-24, ATT-10).

## What changed

- **New `components/attendance/ParentContactList.tsx`:**
  - `ParentContactList`: each guardian of the student (primary contact first) with the relationship, the shared phone
    buttons and the email, read through the student profile, which the homeroom Teacher may already read on the roster.
  - `ParentContactModal`: the dialog "Liên hệ phụ huynh: <name>". It shows the student's class, date of birth, gender
    and special-support note, then the parents, and a "Xem hồ sơ học sinh" button that opens
    `/teacher/roster?studentId=…`. It has one close button, the dialog's X.
- **Attendance sheet (`AttendanceRosterTable.tsx`):** the student's name and code are a button (desktop row and phone
  card) that opens the dialog, for the Teacher and Office Staff; the avatar opens it too (left out of the Tab order and
  the screen reader, since the name button does the same). Selecting the name to copy it does not open it. The name is
  shown at body size.
- **Contact notes dialog (`ContactNotesModal.tsx`):** shows the parents' contact details above the notes, from the sheet
  and from Office Staff's follow-up list (`AbsenceFollowUpPanel.tsx` passes the student).
- **`PhoneContact`:** a `compact` option with 32 px buttons for a list row (`.phone-contact--compact` in
  `styles/components.css`); on a touch screen the buttons stay 44 px high, as `docs/ui-guidelines.md` asks.
- **Homeroom roster (`HomeroomRosterPage.tsx`):** `?studentId=` in the address opens that student's record once, but
  only for a student of the Teacher's class; any other value ("abc", 0, a student of another class, script text) shows
  "Không tìm thấy học sinh này trong lớp chủ nhiệm của bạn." and asks the server for nothing. Either way the parameter
  is removed from the address, so a reload or the back button does not act on it again.

Not in this change (other work of the same day): the save confirmation's lunch lines and the Parent attendance
calendar's day buttons.

## How it was checked

- Type check and web build pass; `tools/check_user_text_ids.py` finds none. Lint has two more warnings than `main`, both
  the "setState in an effect" warning the app has in many places: the dialog starts loading the student, and the roster
  opens the record from the address.
- In the browser as teacher1 on a copy of the demo database: pressing a name opens the dialog with the guardians and
  their phone buttons; the avatar opens it with the student's details and one close button; "Xem hồ sơ học sinh" opens
  the record on the roster. Hand-made `?studentId=` values (letters, empty, 0, -1, 1.5, 1e3, an unknown id, a number
  past the 32-bit range, script and SQL text, a student of another class) each show the message, open nothing, are
  removed from the address and keep other parameters; a real id with spaces around it still opens.

## Left open

- The roster's student record still has a second "Đóng" button at the bottom, next to the dialog's X.
