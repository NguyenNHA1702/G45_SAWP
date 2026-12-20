# Development only: Tab fills every free-text box

- **Written:** 20/12/2026, 00:51 UTC, branch `feature/dev-tab-fill-free-text` (from `main` after pull request #124).
- This note describes the app on that day. Where it disagrees with the code or with `srs-overrides.md`, they win.

## Problem

The development Tab fill helper ([2026-12-19_04-12](2026-12-19_04-12_dev-only-features.md)) filled a box only when its
placeholder was an example ("Ví dụ: …") or the box had its own `data-dev-fill` value. Most free-text boxes have a
placeholder that is an instruction instead ("Nhập lý do điều chỉnh…", "Họ và tên *"), so testers still typed names,
addresses, reasons and notes by hand on almost every form.

## Requirement

In development, every free-text box can be filled with Tab (20/12/2026).

## What changed

- **48 boxes in 19 files** got a `data-dev-fill` value: realistic Vietnamese test data that passes the field's checks
  (names of two or more capitalised words, addresses under the length limits, reasons long enough for their minimum, no
  `<` or `>`). They cover the student, guardian and staff forms (names, addresses, occupation, position, department),
  the profile, contact notes, the attendance sheet's remarks and corrections, the contact book (posts, comments,
  evaluations, replies), announcements, the meal board's lock note and menu description, and every request form and
  review dialog (reasons, contents, remarks, replies, notes).
- **Not filled, on purpose:** search and filter boxes, emails and phone numbers (fixed formats), passwords, codes, the
  inner boxes of `CustomSelect` and `DateInput`, the read-only school year name and the dish library's one-per-line
  list. `docs/dev-tab-fill-fields.md` states this rule and lists every field with its value.
- Nothing changes in production: the `vite build` plugin removes the attributes, and the helper is not in the build.

## How it was checked

- Type check passes; lint shows the same warnings as `main`; `tools/check_user_text_ids.py` finds none.
- A production build was searched: no `data-dev-fill`, none of the new values and no Tab helper.
- In the browser on a copy of the demo database: with Vite's development server, Tab fills the contact book post's
  details box with its value and the link box with its link, and leaves the sign-in email empty; with the production
  build, the sign-in page has no sample accounts and Tab fills nothing.

## Left open

- None.
