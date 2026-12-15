# The student forms refuse a guardian email that belongs to another name (OVR-67)

- **Written:** 13/12/2026, 11:08 UTC.
- **Branch:** `feature/update-import-guardian`, on top of `main` after PR #95. Not committed when this note was written.
- **Decision:** OVR-67 in [srs-overrides.md](../srs-overrides.md) (13/12/2026). UC-07, UC-08, UC-10; BR-66; new MSG347.

> Later the same day the rule was extended to every difference and to the import:
> [2026-12-13_12-07_guardian-difference-refused.md](2026-12-13_12-07_guardian-difference-refused.md).

## The problem, with an example

Trần Văn Nam is stored with a@example.com. Office Staff add a new student by hand, with guardian Lê Thị Hoa and, by
mistake, the same email. SAWP found Nam's record by email and linked the child to Nam. The name "Lê Thị Hoa" was dropped
and the form showed only "saved". If Nam has a Parent account, it saw Hoa's child at once. Correcting
such a link takes several steps: set the student to Inactive, unlink the guardian, link the right one, activate the
student again.

## What changed

- The save is refused when the typed guardian email is on a guardian record with a different name. Nothing is saved, the
  form stays open, and the message names the stored guardian:
  > Email này thuộc về hồ sơ người giám hộ "Trần Văn Nam". Nếu là cùng một người, hãy nhập đúng họ tên này; nếu là người
  > khác, hãy dùng email khác hoặc để trống email và nhập số điện thoại.
- It applies where a form creates a guardian (`StudentService.MatchGuardianAsync`): the new-student form, a new guardian
  on the student page, and solving a duplicate student code.
- Names are equal apart from letter case, outer spaces and the two Unicode forms of a Vietnamese letter
  (`GuardianMatcher.IsSameName`). There is no guessing with similar names: "Lan" and "Loan" are different people.
- The same name still shares the record, so siblings stay under one guardian.
- A single error message longer than 100 characters now stays on screen for 12 seconds (`errorToast.tsx`); 4 seconds was
  too short to read this one.

## How it was tested

- Unit tests: 1134 of 1134 pass, with new cases for the three forms and the name comparison.
- System tests: new `OVR67_01` in spec 11 (refused with another name, then saved with the stored name). Specs 11, 17, 29,
  34 and 35 pass; two cases of spec 11 were already skipped.

## Left open

- **The new-students import** still imports such a row with the warning MSG111, which nobody has to acknowledge. The
  decision covers the forms only.
- A different phone number or address under the same name is still dropped without a message.
- A stored name that breaks the name rules of today (for example with a digit) cannot be typed in the form. Correct the
  guardian record first.
- Two parents with the **same name** are not caught: the email of the other parent still links the child to that parent.
  A warning when the phone number or address differs would catch it.
