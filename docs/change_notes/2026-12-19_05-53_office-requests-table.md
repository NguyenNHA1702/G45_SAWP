# Office requests table: fixed columns, long texts wrap or are cut; notes describe their checks in the team's terms

- **Written:** 19/12/2026, 05:53 UTC. The table change was made on 18/12/2026 (note `2026-12-18_03-23`, together with
  the school year address, which is on `main` already) and moved to its own branch `fix/office-requests-table` (from
  `main` after pull request #123).
- This note describes the app on that day. Where it disagrees with the code or with `srs-overrides.md`, they win.

## Problem

- **`/office/requests`:** the table had no column widths, three columns that never wrapped (code and date, status,
  actions) and reasons of up to 1,000 characters without a limit. The browser shared out the width by content, so one
  long reason squeezed the other columns, and the two action buttons side by side made the table wider than a 1024 px
  screen.
- **Four older change notes and `import-workflow-redesign.md`** still described how they were tested with the file
  names of a test suite that is not part of this repository, which a team member cannot open. The reference cleanup of
  [2026-12-19_00-49](2026-12-19_00-49_notes-describe-checks-in-team-terms.md) missed them.

## Requirement

`docs/ui-guidelines.md`: Office screens work at 1024 x 768 without sideways scroll, long values wrap or are cut inside
their cell, text sizes come from the role tokens (18/12/2026). Notes describe their checks so a team member can repeat
them with what this repository has.

## What changed

- **`pages/OfficeStaffPortal/AdminRequestsManagementPage.tsx`:**
  - the table has fixed column widths (`table-layout: fixed`, a `colgroup`): code and date 150 px, student and class 24 %,
    request type and details the rest, status and actions 180 px each; it scrolls in its own box below 900 px;
  - every cell wraps a long value (`overflow-wrap: anywhere`), and a transfer reason or a document purpose is cut after
    three lines, with the whole text in the cell's tooltip and in the review dialog;
  - status badges may wrap; the action buttons stand one under the other, so they fit their column;
  - headers use the label size, request codes and student names the body size.
- **Docs:** the four notes and `import-workflow-redesign.md` say what was checked in the team's terms (in the browser,
  with the development clock, "Jira still uses the old ids"). Two more places found on the way are reworded too: an
  open point of `2026-12-13_01-05` (now pointing to the calendar fix of 19/12) and the examples of
  `2026-12-19_00-49`.

## How it was checked

- Type check and web build pass; lint shows the same warnings as `main`; `tools/check_user_text_ids.py` finds none.
- In the browser on a copy of the demo database: transfer reasons and document purposes of 1,000 characters (one with a
  60-letter word without a space) stay inside their cells of the Office requests table at 1024 px and at 360 px, and the
  page does not scroll sideways; the other long-value tables (students, leave approval, Parent requests) too. The Office
  Staff and School Board request flows work as before.

## Left open

- None.
