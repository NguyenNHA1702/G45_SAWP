# Parent header: the child pill no longer slides under the bell

Date: 17/12/2026 (UTC 17:28)

## Problem

On a phone the Parent's header shows the menu button, the word "SAWP", the child pill (the dropdown that picks which
child the pages show, `ChildSelectorPill`) and, on the right, the notification bell and the account button. The pill
kept its full width (up to 180 px) because a flex item never shrinks below its content by default. On a 360 px phone
it ended at 304 px while the bell starts at 266 px; on a 320 px phone the bell starts at 226 px. The child's name
("Trần Gia L…") was hidden under the bell, and the bell partly covered the pill.

## Requirement

`docs/ui-guidelines.md`, "Supported screen sizes": Parent portal screens work at 360 x 640 and still fit at 320 px;
nothing may overlap or stick out.

## What changed

- `components/parent/ChildSelectorPill.css`: on phones (≤ 640 px) the pill and its dropdown may shrink
  (`min-width: 0`, `flex: 0 1 auto`); the name ends with an ellipsis instead of pushing the pill to the right.
- `components/parent/ChildSelectorPill.tsx`: the dropdown wrapper gets `minWidth: 0` and `flex: '0 1 auto'`, so it
  shrinks inside the pill.
- With the shrinking alone, a 320 px phone showed only "T…" of the name. Below 400 px the word "SAWP" next to the
  menu button is therefore hidden while the child pill is shown (`.header-left:has(.child-selector)`); the menu
  button and the page title still show where the Parent is. Other roles keep the word.

Result: "Trần Gia L…" at 320 px and "Trần Gia Lan …" at 360 px, both ending before the bell.

## How it was tested

- New test in `tests/system/specs/25_screen_sizes.spec.ts`: as parent1 at 360 px and at 320 px, the pill's right edge
  is left of the bell and account buttons; it saves a screenshot of the header.
- The test fails on the old code (pill to 304 px against 266 px and 226 px) and passes with the change, twice in a
  row. All 20 Parent screen-size tests pass, on a copy of the demo database.

## Left open

- The full name is still cut on phones; the dropdown list shows every child's full name and class.
