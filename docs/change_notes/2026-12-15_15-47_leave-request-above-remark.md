# The leave request sits above the remark on the attendance sheet

Date: 15/12/2026 (UTC 15:47). Follows [the OVR-74 change](2026-12-15_10-53_leave-takes-effect-when-sent.md).

## Problem

The OVR-74 change put the request button ("Phụ huynh xin nghỉ – …") in the place of the remark field. Three things broke:

- **The remark disappeared.** For a student with a request, the Teacher could not write a remark, and a saved remark
  (for example "Phụ huynh báo cháu sốt") was shown nowhere.
- **Phone:** the request button, "Sửa" and "Ghi chú liên hệ" shared one row that did not wrap. For a rejected request
  saved as an unexcused absence, the contact note button was pushed past the card's edge (only "Ghi" showed).
- **Desktop at 1280 px:** the four statuses in one line took about 340 px, so the "Liên hệ GĐ" column lay outside the
  table's frame and the Teacher had to scroll sideways.

## What changed

- `components/attendance/AttendanceRosterTable.tsx`
  - Desktop: the column is now "Đơn nghỉ / Ghi chú". It holds the request button (when there is a request) with the
    remark field under it. The status column is narrower (216 px minimum).
  - Phone card: one row for the request button, one for the remark field, then a row of actions ("Sửa", "Ghi chú liên
    hệ") that wraps. The actions row is left out when the card has no action (`hasMobileActions`).
- `pages/TeacherPortal/AttendancePage.css`: the desktop table shows the four statuses as a 2 x 2 grid, as the phone card
  already did; `.roster-mobile-card__foot` became `.roster-mobile-card__actions` (wrapping).

No API or data change: the remark is saved as before.

## Tests

- System spec 38, new OVR74_05: on a 360 px phone the request button is above the remark field and the card does not
  scroll sideways; at 1280 px both are in the row and the table does not scroll sideways.
- Recording `tests/system/recordings/leave_cases_on_the_sheet.rec.ts` (phone and desktop side by side): a waiting
  request, a rejected one saved with a remark next to the contact note button, an approved afternoon one.

## Left open

- GAP-12 in [requirements-gaps.md](../requirements-gaps.md): whether a sent request counts as the family contact, so
  that a rejected or waiting request saved as an unexcused absence would need no contact note.
