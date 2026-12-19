# Roster print, phone buttons and text size on the Teacher's roster

- **Written:** 18/12/2026, 03:21 UTC (clock checked against the internet); moved to its own branch `fix/roster-print`
  (from `main` after pull request #116) on 19/12/2026.
- This note describes the app on that day. Where it disagrees with the code or with `srs-overrides.md`, they win.

## Problem

- **"In danh sách" printed blank pages** on `/teacher/roster` (and every other page printed blank too). A print rule in
  `styles/components.css` hid everything except an element `#printable-handover-sheet`. That element was the boarding
  handover sheet, which no longer exists, so the rule hid the whole page in every print.
- The roster table used the helper text size (14 px) for every cell, too small to read in class.
- The parent's phone in the roster used the old `ContactActions` pills, not the shared `PhoneContact` buttons the other
  screens use since 18/12.

## Requirement

Find and fix UI defects that break `docs/ui-guidelines.md` (text sizes from the role tokens, one shared component per
job), and make every action button do what it says (18/12/2026).

## What changed

- **Printing (`styles/components.css`, new `components/common/PrintSheet.tsx`):** the dead rule is gone. A page that
  prints a document of its own renders it with `<PrintSheet>`: it is placed directly under `<body>`, hidden on screen,
  and is the only thing printed while it exists. A page without one prints as shown, without the `.no-print` parts.
- **Roster print (`HomeroomRosterPage.tsx`, `PrintableRoster`):** a black-and-white table of every student the filters
  keep (all pages, not only the page shown): number, code, name (with the special-support note), date of birth, gender,
  parent, phone and lunch. The heading names the class, the school year and the number of students (and says when the
  list is filtered).
- **Phone buttons:** the roster's table and phone cards use the shared `PhoneContact` with its `compact` option (32 px
  buttons with a mouse, 44 px on touch screens; already on `main` with the attendance parent contact change) instead
  of `ContactActions`.
- **Text size:** table cells and student names use `--type-body`, headers `--type-label`.

## How it was tested

- In the browser: "In danh sách" with the print preview shows the whole class on the sheet, without menus and buttons.
- Every button and link of every screen was pressed once on a copy of the demo database, checking that each has a
  visible effect, prints a non-empty page when it prints, and causes no script error.
- Type check, lint and `npm run build` pass.
- On this branch (19/12/2026): type check, web build, lint (same warnings as `main`) and `tools/check_user_text_ids.py`;
  in the browser on a copy of the demo database as teacher1: the print sheet holds every student of the class, the
  roster's phone buttons are the shared ones and its text is body size, and the record still opens from the address.

## Left open

- None. The last `ContactActions` uses (Parent dashboard, Parent attendance page, attendance detail view) were
  replaced in the same branch: [2026-12-19_03-17](2026-12-19_03-17_phone-contact-everywhere.md).
