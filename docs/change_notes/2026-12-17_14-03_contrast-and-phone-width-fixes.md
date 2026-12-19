# Contrast and phone-width fixes on the Parent leave, requests and lunch pages and the Office requests page

## Problem

A check of every screen on a copy of the fresh demo database (17/12/2026) found five UI defects. The demo data now shows
items these pages had not displayed before.

- **Contrast (WCAG 2.2 AA):**
  - Parent leave requests: the reviewer's note on a refused or returned request was written in the pink accent
    `#f472b6`, 2.6:1 on white.
  - Office administrative requests: the green "apply transfer" button had white text on `#16a34a`, 3.3:1.
- **Phone width:**
  - Parent administrative requests at 360 and 320 px: an attachment row (file name and "Tải về") ran past the screen's
    edge.
  - Parent lunch calendar at 320 px: the badge "Phụ huynh hủy trực tiếp" did too.

## Requirement

Find and fix UI defects that break `docs/ui-guidelines.md`: AA contrast, text colours from the role tokens, and no
sideways scroll at 320 px.

## What changed

- `pages/ParentPortal/LeaveRequestPage.tsx`: the note of a refused or returned request uses `--text-error` (6.5:1).
- `pages/OfficeStaffPortal/AdminRequestsManagementPage.tsx`: the apply button is `#15803D` with border `#166534`
  (white text 5.0:1).
- `components/common/AttachmentViewer.tsx`: the attachment row wraps (`flex-wrap`, `max-width: 100%`), and the file
  name is at most `min(200px, 60vw)`. On a narrow phone, "Tải về" goes under the name.
- `pages/ParentPortal/ParentLunchPage.tsx`: the cancellation-source badges (table and phone cards) may wrap
  (`white-space: normal`, `max-width: 100%`).

## Tests

- Checked in the browser as `docs/ui-guidelines.md` says (Lighthouse contrast, device toolbar at 320 and 360 px), on a
  copy of the demo database, with the demo clock and with the real clock.
- Type check, lint and build pass.
