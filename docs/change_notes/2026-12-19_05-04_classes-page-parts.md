# Classes page split into parts

- **Written:** 19/12/2026, 05:04 UTC. The change was made on 18/12/2026 (note `2026-12-18_05-41`, together with other
  changes) and moved to its own branch `refactor/classes-page-parts` (from `main` after pull request #122).
- This note describes the app on that day. Where it disagrees with the code or with `srs-overrides.md`, they win.

## Problem

`pages/OfficeStaffPortal/ClassesPage.tsx` was about 880 lines, most of them one `return (…)` block: the header with the
school year selector and its buttons, the Draft year banner, the counters, the grade tabs, the loading and empty
states and every class card, all inline with their styles. A reader had to scroll through the whole layout to find
one part, and a change to a class card meant editing the middle of the page's state and dialogs.

## Requirement

Split the classes page's huge `return (…)` into parts (18/12/2026); `AGENTS.md`: readable code over clever code.

## What changed

- **New `components/classes/ClassesPageParts.tsx`:** `ClassesPageHeader` (title, school year selector, create /
  delete / activate year, import and new class buttons), `DraftYearBanner`, `ClassStatsCards`, `GradeFilterBar`,
  `ClassesLoading`, `ClassesEmptyState` and `ClassCard`. Each takes what it shows and the actions it offers as props;
  repeated styles are named constants.
- **`ClassesPage.tsx`** (now about 460 lines) keeps the data, the state, the handlers and the dialogs, and puts the
  parts together. Its logic is unchanged, including the school year kept in the address.
- Two small fixes came with the parts: the grade tabs say which one is chosen (`aria-pressed`), and the reload icons use
  the app's `animate-spin` class (the `spin` class they had is not defined, so they never turned).

## How it was checked

- Type check and web build pass; lint shows the same warnings as `main`; `tools/check_user_text_ids.py` finds none.
- The page's logic was compared line by line with `main`'s, and every text and style of `main`'s page was found in the
  new page and its parts (renamed variables aside).
- In the browser on a copy of the demo database: setting up a school year and its classes, the class import, assigning
  students, the school year in the address and the page at its screen size work as before.

## Left open

- None.
