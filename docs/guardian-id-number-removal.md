# Removing the guardian ID number (CMND/CCCD)

Status: **decided by the team on 06/12/2026 as OVR-11** (see [srs-overrides.md](srs-overrides.md)), implemented on branch `fix/parent-info-cccd`. This note is for team members and their AI coding agents: read it before touching guardian
data, the student import, or guardian matching.

## Decision in one line

SAWP does not store a parent's / guardian's ID number (CMND, CCCD, căn cước, số định danh). A guardian record is
identified by its **email address**; matching an import row or a form to an existing guardian uses the
guardian-record email only.

## Why

1. **It has no job in SAWP.** Every use the field might have is covered elsewhere or is outside SAWP's scope:

   | Possible use | Covered by |
   |---|---|
   | Recognising an existing parent at import (siblings share one record) | Guardian-record email (exact, case-insensitive). The email is required in the import and for every parent account (BR-64). |
   | Making sure an account goes to the right person | The school knows the family; the account is activated through the email (Office Staff create the account from the guardian record, UC-67). SAWP never checks the number against the national ID database, so a stored number proved nothing. |
   | Checking who someone is before an email change or a disputed request | Staff look at the card or VNeID in person, outside SAWP. Looking at it does not need storing it. |
   | Grade 1 admission (proof of residence) | Out of scope: SAWP does not do admissions (BR-10). Admission is done on the city/province enrolment portal. |
   | Reporting to the education sector database (CSDL ngành) | Its parent fields are name, year of birth, occupation and phone. The ID field there is the **student's** personal ID number, not the parent's. |
   | Telling apart two parents with the same name | Email (and phone for display). |

2. **It was never a designed requirement.** The field came from the early guardian model (October 2026). The SRS
   decision on parent accounts (OVR-04, 22/11/2026) was meant to replace phone-based matching with **email**
   matching, because a phone number can be changed by the user and cannot be verified. The ID number was carried
   along in that rule without a review.

3. **It is personal data with real obligations.** Decree 13/2023 and the newer personal data protection law:
   consent, purpose limitation, masking, access control, deletion requests. Education departments also ask schools
   not to keep parent data outside the official sector database (e.g. HCMC, January 2026). Data we do not keep cannot
   leak and needs no consent flow.

4. **Validating it properly is costly and still wrong often.** Old 9-digit CMND stopped being valid on 01/01/2025;
   one person's CMND and CCCD numbers differ, so the same parent can appear with two numbers; a typo silently created
   a second guardian record or joined the wrong one. Doing it right means structure checks (province code, century
   digit, birth year), migration of stored CMND values and more UI - effort with no user benefit.

5. **The demo showed the risk.** The supervisor added a letter to a CCCD in the import file and the row looked
   accepted. Removing the field removes this whole class of problems.

## What changed (branch `fix/parent-info-cccd`)

- **Database:** migration `RemoveGuardianIdentityCardNumber` drops `Guardians.IdentityCardNumber` (stored numbers
  are deleted; `Down()` brings back an empty column). `Guardian.IdentityCardNumber` and every DTO field
  (`IdentityCardNumber`, `GuardianIdentityCard`, profile `IdentityCardNumber`) are gone.
- **Matching:** `GuardianMatcher.Match(fullName, email, candidates)` - reuse only on an exact guardian-record email;
  several records with the same email → conflict (MSG112). Phone, name and account email never match.
- **Student import template (9 columns):** Mã học sinh, Họ và tên, Ngày sinh (dd/MM/yyyy), Giới tính, Họ tên phụ
  huynh, SĐT phụ huynh, Quan hệ (Bố/Mẹ/Người giám hộ), Email phụ huynh, Địa chỉ thường trú. A file whose header row
  still contains "CCCD" or "CMND" is refused with a message asking for the new template (an old file would shift
  every later column).
- **Forms and pages:** no ID input in Create Student, Link Guardian or Edit Guardian Contact; no ID in guardian
  lists, guardian search or the parent profile (the "Đã xác thực CCCD" badge is removed - SAWP never verified it).
- **Messages:** MSG109, MSG110, MSG113 (ID vs email conflicts) and MSG124 (ID format) are retired; MSG112 now reads
  "Có nhiều hồ sơ người giám hộ trùng email; cần kiểm tra lại dữ liệu."
- **Seed data:** `demo-data.yaml` has no `identity_card` / `identity_format`; both demo seeders stop sending it.
- **Test files:** the student import test files are generated from `docs/CAPSTONE_TEST_DOCS/import_test_cases.yaml`
  in the new 9-column layout (no binary Excel files in the repository, see README.md section 6).

## Rules for code changes (agents: follow these)

- Do **not** add a parent/guardian ID number field, column, input, DTO property or seed value back. If a task seems
  to need one, stop and ask the team: it is a scope change.
- Match guardians by guardian-record email only. Never by phone, name or the account (login) email.
- The import reads columns by position (layout above). When you change the template, update
  `StudentImporter.GenerateExcelTemplateAsync`, the parser and its tests together, and keep refusing old layouts with
  a clear message instead of misreading them.
- Validate input as typed: trim leading/trailing spaces only; never change a value to make it pass (no upper-casing,
  no re-capitalising names, no stripping dashes). Report **every** validation error of a row or form, in the page,
  not only a summary or a tooltip.
- A **student's** personal ID number (số định danh, 12 digits, from birth registration) is a different thing. It is
  not in SAWP either; adding it would also be a scope change for the team to decide.

## Open questions for the team

- The SRS (UC-06, UC-07, UC-09, UC-10, UC-11, MSG109-MSG113, MSG124, ERDs, screen descriptions) still describes the
  ID number; it is being updated to match this decision.
- The import now requires a guardian email. The SRS allows importing a guardian without email (UC-09 A4: no account
  until an email is added). Decide whether the import keeps email required.
