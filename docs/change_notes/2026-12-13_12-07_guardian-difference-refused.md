# Any difference from the stored guardian is an error, in the forms and the import (OVR-67)

- **Written:** 13/12/2026, 12:07 UTC.
- **Branch:** `feature/update-import-guardian`, on top of `main` after PR #95. Not committed when this note was written.
- **Decision:** OVR-67 in [srs-overrides.md](../srs-overrides.md), extended on 13/12/2026. UC-07, UC-09 A2, UC-10; BR-66;
  MSG347, new MSG348; import rule IMP-S15. It continues
  [2026-12-13_11-08](2026-12-13_11-08_guardian-email-other-name-refused.md), which refused only another name, in the forms.

## The problem, with an example

Two parents are both called Trần Văn Nam. Staff copy the email of the first one into the row of the second one's child. The
name is the same, so nothing was reported: the child was linked to the first parent, whose account then saw it, and
the other phone number and address were dropped. In the import even another name was only a warning without a tick, and one
tick for a file with many warnings would not be read.

## What changed

- When the email is on a guardian record in SAWP, the given name, phone number and address must be the stored ones. Each
  difference is an error; in the import it refuses the whole file. There is no warning and no tick.
  - Another name (MSG347): the text of the earlier note.
  - Another value (MSG348): `SĐT phụ huynh khác với hồ sơ đã có của người giám hộ "Trần Văn Nam" ("0911111111"). Nếu là
    cùng một người, hãy ghi đúng giá trị đã có hoặc cập nhật hồ sơ đó trước; nếu là người khác, hãy dùng email khác.`
- Not a difference: letter case, outer spaces, the Unicode form of a letter, an empty phone, a value the record does not
  have yet (it is filled in), and the relationship.
- `GuardianDifferences.cs` holds the comparison and the two texts. The forms (`StudentService.MatchGuardianAsync`) and the
  import (`StudentImporter.DifferencesFromStoredGuardian`, in the preview and again at confirm) use it. Rows of one file
  that share a new guardian are still compared with each other (IMP-S22).
- Only one validation pop-up is shown at a time (`errorToast.tsx`): a new one replaces the old one. Two long ones
  together covered the save button of the student form.
- MSG111 is no longer shown. It stays in the message list until the SRS drops it.

## How it was tested

- Unit tests: 1140 of 1140 pass, with new cases for each field in the import and the form.
- System tests: `OVR67_01` (spec 11) and the new `OVR67_02` (spec 35). Specs 02, 11, 12, 15,
  16, 17, 18, 24, 29, 34 and 35 pass; two cases of spec 11 were already skipped. Spec 12 now uses the stored name of the
  guardian with a staff email, because it shares that record between runs.

## Left open

- **The age warnings** (OVR-23) and the two warnings of the update import (OVR-52) still use ticks.
- The address is compared as text: "12 Phố Huế" and "Số 12 phố Huế" are different, and the row is refused.
- A child who lives at another address than the stored guardian cannot be imported, because the template has one address
  column. Add that student in the form.
