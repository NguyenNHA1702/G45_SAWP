# New-students import: rows that contradict each other about a guardian are refused

- **Written:** 13/12/2026 (UTC, see the file name).
- **Branch:** `feature/update-import-guardian`. Built and tested; not committed or merged when this note was written.

## The problem, with an example

Two siblings in one file have the same guardian email, so they share one guardian record. If row 2 says the guardian's
phone is A and row 3 says B, the import saved the first value and silently dropped the second. The preview also did not
say how many guardian records the file would create.

## What changed

- Requirement (user, 13/12/2026; rule IMP-S22 in `docs/import-spec.md`): rows with the same guardian email must agree on
  the guardian's name, phone and address. Otherwise each of them is an error naming the other row, and the whole file is
  refused, as the update import already does. A blank cell is not a conflict; the relationship may differ.
- This replaces, for two rows of one file, the warning about a different guardian name (IMP-S15). A difference between
  the file and a record already in SAWP stays a warning.
- `StudentImporter.FindSiblingConflicts` runs in the preview and again at confirm.
- The preview of a new-students file without refused rows shows the number of guardian records it will create and the
  number of existing ones it reuses.

## How it was tested

- Unit tests: 1123 of 1123 pass, with new cases for a different name, phone and address.
- In the browser: both new cases of the new-students import are refused with their messages; the other import cases
  work as before.

## Left open

- Rows without an email never share a record, so siblings listed with a phone number only get one record each. The
  summary counts them.
