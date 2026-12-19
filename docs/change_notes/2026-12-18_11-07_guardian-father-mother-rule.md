# One guardian is never Bố of one student and Mẹ of another

- **Written:** 18/12/2026, 11:07 UTC; moved to its own branch `feature/guardian-father-mother-rule` (from `main` after
  pull request #107) on 19/12/2026.
- This note describes the app on that day. Where it disagrees with the code or with `srs-overrides.md`, they win.

## Problem

A guardian record is one person, found by its email (BR-66). The relationship is stored on each link between the
guardian and a student, so nothing stopped one record from being "Bố" of one student and "Mẹ" of another. Example:
Nguyễn Thị Lan is "Mẹ" of An. Office Staff add Bình in the student form with Lan's email; the relationship box starts
at "Bố", and if it is left unchanged, Lan becomes Bình's father. The same happens with a wrong cell in an import.
Teachers then see a wrong relationship, and two parents sharing one email are joined into one record.

## Decision

OVR-75 (18/12/2026): a link is refused when its guardian record is already the opposite parent of another student.
"Người giám hộ" (and "Người thân khác") go with either: a mother may be the legal guardian of a niece. The decision
adds a rule to BR-12, which lists the relationship types.

## What changed

- New message MSG349 in `SystemMessages.cs`, with one placeholder constant per key:
  "Người giám hộ "{guardianName}" được ghi là {otherRelationship} của học sinh {otherStudent}, nên không thể là
  {relationship} của học sinh này: một người không thể vừa là Bố vừa là Mẹ. Nếu đây là hai người khác nhau, mỗi người
  cần một email riêng."
- New `Services/Implementations/GuardianRelationshipRule.cs`: `Contradicts` (only Bố with Mẹ), `ClashWithStoredLinks`
  (compares with the record's links, skipping the student being changed) and `Message`.
- `StudentService`:
  - new student, duplicate code and "add a new guardian": `MatchGuardianAsync` loads the reused record's links and
    adds MSG349 to its errors;
  - linking a guardian picked from the search, and changing a link's relationship, are checked too.
- `StudentImporter` (new students):
  - guardian records are loaded with their links;
  - a row is compared with the stored record's links (next to MSG347 and MSG348) and with the other rows of the file
    that have the same email (`AddRelationshipContradiction`);
  - the error is in the "Quan hệ" column and names the other student, or its code and row.
- `StudentImporter.Updates.cs` (updates only): `CheckGuardianRelationships` takes the relationship each student of the
  guardian will have after the file (stored, or the row's new one) and refuses a row whose change clashes. A file that
  changes every child of a guardian from "Bố" to "Mẹ" is accepted.
- Docs: `srs-overrides.md` (OVR-75) and `import-warnings.md`.

## How it was tested

- Unit tests: `GuardianRelationshipRuleTests` (which pairs clash, the message, the student's own link skipped) and
  OVR75 tests in `StudentImporterTests` (a stored father as a new student's mother refused, as "Người giám hộ"
  accepted, two rows Bố and Mẹ both refused) and `StudentUpdateImportTests` (one sibling changed refused, both changed
  accepted, an only child accepted). All 1,198 unit tests pass on this branch.
- In the browser as Office Staff (18/12/2026, before the change moved to this branch; the rule's code is the same): a new student whose guardian email belongs to a mother of another student is refused
  with the message while the form's relationship is "Bố", nothing is saved, and the same form saves with
  "Người giám hộ".

## Left open

- The SRS (BR-12, UC-07, UC-09, UC-10 and section 4.2) describes the rule only in its next update; the reports are
  frozen.
- A student has at most one guardian today (OVR-37, not built), so the rule only compares links of different students.
