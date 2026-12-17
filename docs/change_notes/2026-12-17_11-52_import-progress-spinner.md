# Imports show a spinner while the server reads the Excel file; spinners turn again

## Problem

After choosing a file, the student and staff imports showed nothing until the server answered. The class import only
changed its button to "Đang kiểm tra...". The largest allowed file takes about 2 seconds on the server
(2026-12-17_11-39 limit test), and the screen looked frozen meanwhile.

The app had no spin animation at all: the class `animate-spin` (a Tailwind name) was used on `Loader2` icons in 8
places (the file uploader, the audit log, the request pages, the profile page…), but no CSS defined it, so those
icons never turned.

## Decision

The user asked for a loading spinner while the client waits for the server to process the Excel file (17/12/2026).

## What changed

- `components/import/ImportProgress.tsx` (new): a turning `Loader2` and a line of text, as a live status
  (`role="status"`, `aria-live="polite"`), so screen readers announce it. Texts: "Đang đọc và kiểm tra Excel file…"
  while a file is checked, and "Đang nhập dữ liệu…" while a confirmed import is saved.
- `styles/base.css`: `@keyframes spin` and `.animate-spin` (0.9 s a turn). This also makes the 8 existing spinners
  turn. With reduced motion the existing rule stops every animation: the spinner stands still, and the words still say
  what is happening.
- `styles/components.css`: `.import-progress`.
- **Student import** (`ExcelImportModal.tsx`): the line shows under the file box while the file is checked, and while
  the import is saved.
- **Staff import** (`StaffImportModal.tsx`): a new `checking` state tells checking a file apart from saving
  (`busy` covers both); the line shows for each.
- **Class import** (`ImportClassAssignmentsModal.tsx`): the line shows while a file is checked. A new `saving` state
  shows it while the confirmed import is saved (`busy` also covers the downloads).

## Tests

- New spec `41_import_progress.spec.ts`, 3 tests (student, staff, class). Each holds the real server answer back for
  2.5 s and checks the line, its words, `role="status"` and that the icon's animation is `spin`. Then it checks that
  the line is gone once the answer arrives. 3/3 pass; specs 16 and 40 still pass.
- Type check, lint (no new warning), build.

## Left open

- The other screens that load lists still show their own loading texts; only the spin animation changed for them.
