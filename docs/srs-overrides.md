# SRS overrides (OVR-xx) – team decisions referenced in the code

Code comments cite decisions as `OVR-xx` (for example `// OVR-10 (BR-62): …`). Each one is a team decision that
changed or added to the SRS (Report 3) after it was first written; most are now written into the SRS itself. This
page says what each one means, so a comment such as "OVR-10" can be understood without other documents.

Rules for code changes:

- Before you change code that cites an `OVR-xx`, read its entry here. The decision wins over older text in the SRS,
  over the old behaviour, and over a guess of what "looks right".
- A later override can revise an earlier one (shown as "revises"). Follow the latest.
- A new decision gets the next free number, an entry here, and the id in the comments of the code that implements it.
- Ids of use cases, business rules and messages (`UC-xx`, `BR-xx`, `MSGxx`) are those of the team's SRS.

| Id | Decision | Decided | Code |
|---|---|---|---|
| [OVR-01](#ovr-01) | Never notify a parent of an absence automatically | 25/10/2026 | Revised by OVR-10 |
| [OVR-02](#ovr-02) | No parent link request; the school links every guardian | 22/11/2026 | Built |
| [OVR-03](#ovr-03) | Password recovery and account activation by emailed link | 22/11/2026 | Built |
| [OVR-04](#ovr-04) | Parent accounts from guardian records through account requests; staff accounts are never Parent accounts | 22/11/2026 | Built (matching revised by OVR-11; requests and approval revised by OVR-25) |
| [OVR-05](#ovr-05) | Only the school changes an email address | 22/11/2026 | Built |
| [OVR-06](#ovr-06) | Class setup by file import into a Draft school year | 26/11/2026 | Built |
| [OVR-07](#ovr-07) | Accounts are Disabled until the System Administrator enables them | 26/11/2026 | Partly built |
| [OVR-08](#ovr-08) | Email address unique among enabled accounts only | 26/11/2026 | Built |
| [OVR-09](#ovr-09) | Sign in with the email address, no username | 26/11/2026 | Built |
| [OVR-10](#ovr-10) | Contact note instead of the absence notice | 28/11/2026 | Built |
| [OVR-11](#ovr-11) | No guardian ID number; guardian records matched by email only | 06/12/2026 | Built |
| [OVR-12](#ovr-12) | Several contacts per child, one managing Parent account | 08/12/2026 | Partly built (step 1) |
| [OVR-13](#ovr-13) | Excel imports: one explicit mode, all or nothing | 08/12/2026 | Built |
| [OVR-14](#ovr-14) | One standard lunch, no meal types, diets or allergy tracking | 08/12/2026 | Built |
| [OVR-15](#ovr-15) | A student always has a guardian with name, relationship, address and phone or email | 08/12/2026 | Built |
| [OVR-16](#ovr-16) | Person names: Vietnamese letters and single spaces only | 08/12/2026 | Built |
| [OVR-17](#ovr-17) | Person names: each word starts with a capital letter; the fix is offered, never applied silently | 08/12/2026 | Built |
| [OVR-18](#ovr-18) | A student is created without a class; placement only by the class tools | 08/12/2026 | Built |
| [OVR-19](#ovr-19) | The System Administrator runs the system, not school operations | 08/12/2026 | Built |
| [OVR-20](#ovr-20) | A past unexcused absence may become excused when a contact note exists | 08/12/2026 | Built |
| [OVR-21](#ovr-21) | No System Administrator review of an email change | 08/12/2026 | Built |
| [OVR-22](#ovr-22) | The staff Excel import is part of Manage User Accounts | 08/12/2026 | Built |
| [OVR-23](#ovr-23) | A student's age is a warning, never a refusal | 08/12/2026 | Built |
| [OVR-24](#ovr-24) | System Administrator accounts are created only by the deployment operator | 08/12/2026 | Built |
| [OVR-25](#ovr-25) | Office Staff create Parent accounts; no System Administrator approval (revises OVR-04) | 08/12/2026 | Built |
| [OVR-26](#ovr-26) | Contact notes: School Board read-only, no System Administrator, no note text in the audit log | 09/12/2026 | Built |
| [OVR-27](#ovr-27) | Student history and school notices as built; no announcement acknowledgement use case | 09/12/2026 | Built |
| [OVR-28](#ovr-28) | No class timetables; the timetable is a pinned class feed post | 09/12/2026 | Built |
| [OVR-29](#ovr-29) | No reference data or notification template use cases | 09/12/2026 | Built |
| [OVR-30](#ovr-30) | Office Staff may delete a student created by mistake, only while it has no history | 09/12/2026 | Built |
| [OVR-31](#ovr-31) | No room field on a class | 09/12/2026 | Built |
| [OVR-32](#ovr-32) | Attendance as the team built it: the Teacher re-saves the same day; Office Staff unlock a past day | 09/12/2026 | Built |
| [OVR-33](#ovr-33) | Failed sign-ins are limited per email address; link requests are also limited per client | 09/12/2026 | Built |
| [OVR-34](#ovr-34) | Sign-ins and refused account actions are written to the audit log | 09/12/2026 | Built |
| [OVR-35](#ovr-35) | The School Board reads the staff list | 09/12/2026 | Built |
| [OVR-36](#ovr-36) | Feature group 3 is called "School Year & Class Management" | 09/12/2026 | Documents only |
| [OVR-37](#ovr-37) | No maximum number of guardians per student; SAWP records no custody decision | 09/12/2026 | Not built (the app still allows one guardian) |
| [OVR-38](#ovr-38) | A change of homeroom Teacher takes effect at once; no dated assignments | 09/12/2026 | Built |
| [OVR-39](#ovr-39) | Student import in two dialogs: new students, and updates of students with their primary guardian | 09/12/2026 | Partly built |
| [OVR-40](#ovr-40) | No temporary passwords; Reset User Password (former UC-60) is removed | 09/12/2026 | Built |
| [OVR-41](#ovr-41) | No boarding incident records | 09/12/2026 | Built |
| [OVR-42](#ovr-42) | Contact book: an acknowledged weekly evaluation is final; the homeroom Teacher can remove comments | 09/12/2026 | Built |
| [OVR-43](#ovr-43) | Weekly evaluations: finalize, end-of-week lock and unlock, as built | 09/12/2026 | Built |
| [OVR-44](#ovr-44) | Office Staff and the School Board read the contact book of every class | 09/12/2026 | Built |
| [OVR-45](#ovr-45) | Only Service Staff restore a cancelled meal | 10/12/2026 | Built |
| [OVR-46](#ovr-46) | Sign-in: the account's state is shown only after the correct password | 10/12/2026 | Built |
| [OVR-47](#ovr-47) | The role is called "Parent"; "guardian record" is the contact record | 10/12/2026 | Documents only |
| [OVR-48](#ovr-48) | Student profile: one shared detail view for every role | 10/12/2026 | Built |
| [OVR-49](#ovr-49) | The requirements decide which actions are audit logged; a missing entry is a code gap | 10/12/2026 | Partly built |
| [OVR-50](#ovr-50) | One role per account; the role changes only before the account is first activated | 10/12/2026 | Built |
| [OVR-51](#ovr-51) | A whole-school notice goes to the five school roles, never to the sender | 10/12/2026 | Built |
| [OVR-52](#ovr-52) | Student update import: three warnings | 10/12/2026 | Built |
| [OVR-53](#ovr-53) | Class import: Vietnamese sheet names, values checked as typed, age warnings | 10/12/2026 | Built |
| [OVR-54](#ovr-54) | Staff import: email rules and no invented default values | 10/12/2026 | Built |
| [OVR-55](#ovr-55) | The "other request" is a fourth parent request type | 10/12/2026 | Built (one text fix) |
| [OVR-56](#ovr-56) | Class import: one mode, the file replaces the Draft school year | 10/12/2026 | Built |
| [OVR-57](#ovr-57) | Saving an unlocked attendance sheet is an exception to the past-day rules (settles the conflict of OVR-32) | 10/12/2026 | Built |
| [OVR-58](#ovr-58) | Service Staff own the lunch cutoff; Manage System Settings (former UC-59) is removed | 10/12/2026 | Built |
| [OVR-59](#ovr-59) | Parents are notified when a day's lunch cutoff moves earlier | 10/12/2026 | Not built |
| [OVR-60](#ovr-60) | Office Staff take no part in the leave review | 10/12/2026 | Built |
| [OVR-61](#ovr-61) | Accounts are linked to their profile when created; the manual link tool (former UC-55) is removed | 10/12/2026 | Built |
| [OVR-62](#ovr-62) | Use case ids are never renumbered or reused | 10/12/2026 | Replaced by OVR-69 |
| [OVR-63](#ovr-63) | The old email address is told when the school changes an account's email (MSG340) | 10/12/2026 | Built |
| [OVR-64](#ovr-64) | Known limitation: no identity check when an emailed link is opened | 10/12/2026 | Documents only |
| [OVR-65](#ovr-65) | Unlinking a guardian who has a Parent account shows a warning (MSG341) | 10/12/2026 | Built |
| [OVR-66](#ovr-66) | A Teacher account has a staff code in a fixed format; the System Administrator can correct it (MSG342, MSG343) | 11/12/2026 | Built |
| [OVR-67](#ovr-67) | Guardian data that differs from the stored record with the same email is refused, in the forms and the new-students import (MSG347, MSG348) | 13/12/2026 | Built |
| [OVR-68](#ovr-68) | No role permissions: access is decided by the role of the account | 14/12/2026 | Built |
| [OVR-69](#ovr-69) | Use cases are numbered UC-01 to UC-59 without gaps (replaces OVR-62) | 14/12/2026 | Comments converted |
| [OVR-71](#ovr-71) | No monthly meal quota and no waiting list for lunch | 14/12/2026 | Built |
| [OVR-73](#ovr-73) | Import template sheets have ASCII names (class import: "Lop", "HocSinh") | 15/12/2026 | Built |
| [OVR-74](#ovr-74) | A leave request takes effect when it is sent: meal cancelled, days Vắng không phép until approved | 15/12/2026 | Built |
| [OVR-75](#ovr-75) | One guardian is never Bố of one student and Mẹ of another | 18/12/2026 | Built |

---

## OVR-01

**Never notify a parent of an absence automatically.** Recording or correcting attendance creates no notification
to the Parent / Guardian. The original version let Office Staff send one in-app absence notice per unexcused absence
after checking it.

- Why: a Teacher can misclick when taking attendance; a wrong "absent" alert must not reach the family.
- **Revised by OVR-10:** the Office Staff absence notice was removed; the rule "never notify automatically" stays.

## OVR-02

**No parent link request – the school links every guardian.** Parents cannot request to be linked to a child. Office
Staff link guardian records to students (UC-11); a Parent account is linked to its guardian record by the school.
A Parent with no linked child is told to contact the school office.

- Why: the school enrolls the child and records the family, so the parent has nothing to do; a request path let
  guessed student codes or wrong details reach another family's child (SSAWP-116).
- Code: the link-request screens, endpoints and the `GuardianLinkDetails` table were removed
  (migration `DropGuardianLinkDetails`).

## OVR-03

**Password recovery and account activation by emailed link.** Every account starts in Pending Activation with no
usable password and becomes Active when its holder sets a password through a single-use, time-limited link sent to
the account's email. Users other than the System Administrator recover a forgotten password the same way (UC-06).
The same kind of link confirms an email change (OVR-05). The token is used only when the user confirms on the page,
so email scanners that open links do not use it up. Defaults: 15 minutes for recovery, 72 hours for activation and
email change.

- Why: no shared default password and no temporary passwords handed to parents; the holder proves control of the
  email address the school has on record.
- Code: `VerificationToken`, `AccountStatus.PendingActivation`, Forgot Password / Set Password pages.

## OVR-04

**Parent accounts come from guardian records through account requests; staff accounts are never Parent accounts.**

- Student import and the student forms create guardian records, never user accounts. A guardian record may exist
  without an email and without an account (BR-64).
- Office Staff send an account request for guardians with an email and no account (UC-14); the System Administrator
  approves or rejects each row with a reason (former UC-68); an approved account is created already linked to its guardian
  record and is activated by email (OVR-03).
- A staff account (any role other than Parent) is never a Parent account; a staff member who is also a guardian gets
  a separate Parent account with another email (BR-68).
- Why: Office Staff own the facts (who the guardian is, which child, the enrolment email) and the
  System Administrator owns access; linking never relies on a phone number or email the user can change (SSAWP-120).
- **Revised by OVR-25:** the account request and the System Administrator's approval are gone; Office Staff create
  Parent accounts directly. The rest of this entry stands.
- **Revised by OVR-11:** an existing guardian record is reused only on an exact guardian-record email match (the ID
  card number key is gone).

## OVR-05

**Only the school changes an email address.** Users cannot change the email of their own account. Office Staff
change it for a Parent account (UC-12), the System Administrator for any other account (UC-54), after confirming the
person's identity outside SAWP. The new address replaces the old one only when the confirmation link sent to it is
opened (no sign-in needed); until then the account keeps working. The change is audit logged (BR-69).

- Why: with OVR-03 the verified email carries activation and recovery; a self-service change would weaken it.
- Code: `EmailChangeRequest`, Confirm Email Change page.

## OVR-06

**Class setup by file import into a Draft school year; no automatic placement.** Placement is decided by the school
outside SAWP (BR-70); each year's classes are independent, with no automatic promotion (BR-71). A new school year
starts as a Draft; classes and class assignments are imported from a school-provided file (UC-21, with Replace or
Merge re-import); each class is marked Reviewed; the year is activated only when all classes are Reviewed, or the
Draft is discarded (BR-72).

- Why: the school decides placement; the earlier rule-based "smart placement" was not in the SRS.
- Code: `SchoolYear.Status` (Draft / Active / Archived), `Class.IsReviewed`, `ClassImporter`.

## OVR-07

**Accounts are Disabled until the System Administrator enables them.** An account the System Administrator creates
cannot sign in until it is enabled; enabling and role changes need a confirmation that names the role (MSG65); the
activation link is sent on enabling; the role can change only while the account has no associated data (MSG64); an
Administrator cannot disable or change the role of their own account. A Parent account created from an approved
account request is enabled by that approval (BR-73).

- Code: partly built – check the account status flow (`AccountStatus`) before relying on it.

## OVR-08

**Email address unique among enabled accounts only** (amends OVR-04). One email address may belong to only one
enabled account; a disabled account does not reserve it. Enabling an account or approving an account request is
refused while another enabled account uses the address (MSG66). Sign-in, activation and password recovery consider
enabled accounts only.

- Code: filtered unique index on `Users.Email` over accounts that are not deactivated; checks on enable, approve and
  email change.

## OVR-09

**Sign in with the email address, no username.** Users sign in with their account's email address and password
(BR-01); MSG02 is "Email hoặc mật khẩu không chính xác." Before a staff account is created, the school provides a
personal email address for that person (no shared or placeholder addresses).

- Code: built 08/12/2026. Migration `RemoveUsername` drops `Users.Username` and its unique index. What changed:
  - sign-in: `LoginRequestDto.Email` (required message "Vui lòng nhập email."), `GetByEmailWithRolesAsync`; the
    login page sends `email`;
  - the JWT has no name claim; the login, current-user and profile responses carry the email address instead;
  - the account form (System Administrator) has no username field, and an email already used by any account is
    refused; the account and staff lists, the audit log and the profile page show the email address;
  - the staff import template has 7 columns (no "Tên đăng nhập", import-spec D9); a file in the old layout is refused
    with a reason (MSG41);
  - the first Admin needs only `Seed:Admin:Email` and `Seed:Admin:Password`; the demo accounts are found by email;
  - the activation email (MSG92) names the account by its email address (`{{Email}}`).
- Do not bring a username back: identify an account by its email address (or its id). `Smtp:Username` is the mail
  server's login and stays.

## OVR-10

**Contact note instead of the absence notice** (revises OVR-01). SAWP never notifies a Parent / Guardian of an
absence. The homeroom Teacher contacts the family outside SAWP (phone, Zalo, in person) and records a **contact note**
on the unexcused absence: when, channel, outcome (reached / not reached) and a short note (UC-24 A1, BR-62).

- Office Staff see the unexcused absences of a date range that have no contact note, follow them up and may record a
  note themselves (UC-24 A2). There is no deadline.
- A saved note is never edited or deleted; a later contact is a new note. A wrong note is marked superseded by its
  author or by Office Staff, with a reason of 5–500 characters (MSG319); it stays visible as superseded.
- Notes are visible to school staff with access to the class, never to Parents.
- Editing an attendance record (UC-23) is for Office Staff only: the Teacher asks through a re-attendance request,
  and the System Administrator is not an actor.
- Why: the homeroom Teacher is the one who contacts the family first; an Office Staff notice repeated what parents
  already see in View Child Attendance (UC-25).
- Code: `AbsenceContactNote`, the contact-note endpoints of `AttendanceController`, `ContactNotesModal`,
  `AbsenceFollowUpPanel`; migration `RemoveAbsenceNoticeNotifications` (SSAWP-155).

## OVR-11

**No guardian ID number; guardian records matched by email only** (revises OVR-04). SAWP stores no CMND / CCCD for
parents or guardians. An import row or form reuses an existing guardian record only on an exact (case-insensitive)
guardian-record email match; several records with that email are a conflict (MSG112). Phone, name and login email
never match. MSG109, MSG110, MSG113 and MSG124 are retired. The student import template has 9 columns; a file in the
old layout (with a CCCD column) is refused with a reason.

- Why and details: [guardian-id-number-removal.md](guardian-id-number-removal.md).
- Code: migration `RemoveGuardianIdentityCardNumber`, `GuardianMatcher`, `StudentImporter`.

## OVR-12

**Several contacts per child, one managing Parent account** (team decision, 08/12/2026). A student may have several
guardian records (BR-12), each with a relationship and a calling order; order 1 is the primary contact (BR-13). At most
one linked guardian per student manages the child in the app ("Quản lý trên ứng dụng"): only that guardian's Parent
account sees the child and is notified about it. The other contacts are for the school to call, also when they hold a
Parent account for another child. Teachers see the contacts in calling order, and the contact note (OVR-10) records the
contact tried.

- Parent account requests stay per guardian: a guardian is eligible when they manage at least one student, have a
  valid email and no account. The manager is unique per student (database index) and is checked again when the System
  Administrator decides. Changing the manager is an Office Staff action with an audit entry; the new manager needs an
  account request. (These request details are proposed and still to confirm.)
- Code, step 1 (built): `StudentGuardian.ContactOrder` and `ManagesInApp`, unique per student (migration
  `StudentGuardianContactOrder`; existing links: a guardian with a Parent account first, then the primary contact, then
  the oldest record, and the first one manages the child). Every "is this the Parent's child" and "which Parents to
  notify" check goes through `Core/Common/ParentScope.cs`; the unit test
  `ParentScopeTests.OVR12_NoServiceChecksAGuardianAccountOnALinkDirectly` fails on a direct check.
- Not built yet: several guardians in the guardian section (the one-guardian limit in `StudentService` stays until
  then), contacts for the Teacher, account request checks, the guardian import columns.

## OVR-13

**Excel imports: one explicit mode, all or nothing** (team decision, 08/12/2026). Before uploading a student file, the
user picks **Chỉ thêm mới** (new only: a student code already in SAWP refuses the row) or **Chỉ cập nhật** (update only:
an unknown code refuses the row; an empty cell means "no change"; the code never changes; the guardian columns are not
used). There is no combined mode. Every import – students, staff accounts, class placement – is **all or nothing**: if
any row is refused, nothing is saved; the user fixes the file with the feedback (error list, check-result and
refused-rows downloads) and imports the whole file again. There is no partial import and no "leave the refused rows out"
confirmation. Warnings (e.g. age) do not refuse a row.

- Changes UC-10 (modes, updates by import, all or nothing), UC-21 step 6 and the staff import; MSG49 is the code of a
  refused file, with the text "Tệp có n dòng lỗi nên không có dòng nào được nhập …".
- Code: `ImportModes`, `ImportTexts` (`Core/DTOs/Import/ImportResultDtos.cs`); `StudentImporter` (mode-aware preview,
  `CheckNewRows`, `ImportUpdatesAsync`, one audit entry per updated student), `StaffImporter.ImportAsync`,
  `ClassImporter.ImportAsync`; the import dialogs (mode choice, confirm disabled while a row is refused).
- Not built: the class import keeps Merge / Replace (a placement, not an update); re-checking the age against the class
  grade when an update changes a date of birth; the split guardian file.

## OVR-14

**One standard lunch for every student; no meal types, diets or allergy tracking** (decided 08/12/2026, built under
SSAWP-589). Every registered student gets the menu the school serves that day. There is no choice of meal type
(standard, vegetarian, special diet), no special-diet note, no student meal profile and no matching of dishes against
allergies. The kitchen sees the counts (per class and in total) and the day's menu only, and does not change the menu
for one student. A student's allergy, diet or other need is the special-support note of the student record: Office
Staff keep it (UC-09), the homeroom Teacher reads it on the class roster, and the school acts on it outside SAWP. If a
student cannot eat what is served, the parents cancel that day's lunch before the cutoff (UC-31) or send a meal from
home.

- Changes UC-19, UC-30 (meal type choice, special-diet note, A1, E2), UC-32 (dietary note), UC-34 (meal/diet
  breakdown), UC-35 (meal-type update only; restore is unchanged), UC-36 and UC-52 (counts by class); MSG180 and MSG185
  are retired. This entry takes precedence over those texts until the SRS is updated.
- Code: built. Decisions, reasons, removed endpoints and the migration: [lunch-simplification.md](lunch-simplification.md).

## OVR-15

**A student is always created with a guardian; a guardian needs a name, a relationship, an address and a phone number
or an email** (team decision, 08/12/2026). Creating a student (the form or the student import) without its primary
guardian is refused. Every guardian record that is created or edited has a full name, a relationship to the student
(Bố, Mẹ, Người giám hộ), an address and at least one way to reach the guardian: a phone number, an email, or both. A
value that is given must still be valid (MSG122, MSG123). A guardian without an email is imported and can be called,
but cannot receive a Parent account (BR-64) and is not matched to other rows (siblings then get separate records).

- Changes UC-10 (phone and email each required before; now one of them), UC-11 (link a new guardian), UC-12 (the contact
  update cannot remove the address or the last contact; an account holder's email counts) and the create-student form.
- Student import: the template keeps its 9 columns; "Địa chỉ thường trú" is the student's address and is stored as the
  guardian's address too (a new record gets it; a reused record without an address is filled). Files made from the
  earlier template (headers "… (*)" on phone and email) are still accepted.
- Code: `StudentValidationHelper.MissingGuardianFields` and its three messages; `StudentService` (`CreateStudentAsync`,
  `ValidateGuardianInput`, `UpdateGuardianContactAsync`); `StudentImporter` (row check, template headers,
  `FormerHeaders`); `ImportTemplateHeader.Check`; the frontend `guardianFieldErrors`, `CreateStudentModal` (guardian
  address field, "Giống địa chỉ học sinh") and `StudentGuardiansSection`.
- Not changed: the update-only import still ignores the guardian columns; existing guardian records without an address
  or contact stay as they are until someone edits them.

## OVR-16

**Person names: the Vietnamese alphabet, at least a family name and a given name** (decided 08/12/2026). SAWP supports
the usual Vietnamese name; less common forms are out of scope and are typed in the closest supported form. The rule is
the same for every person name – student, guardian, staff account, own profile – in every form and import.

In scope (checked):

1. A name is required; only leading and trailing spaces are removed, nothing else is changed (values are checked as
   typed).
2. **At least 2 words** – family name and given name, with an optional middle name (Civil Code 2015, art. 26) –
   separated by **one** space. A word may be one letter ("Lê Y", "Phạm Như Ý").
3. Words use only the letters of the Vietnamese alphabet: a–z (f, j, w, z included), đ, and the vowels
   a ă â e ê i o ô ơ u ư y with or without one of the five tone marks; upper or lower case.
4. At most **100 characters**. There is no character minimum: rule 2 sets the shortest name.
5. **One Unicode form for names and addresses.** A Vietnamese letter can be stored composed ("ễ" as one character, NFC)
   or decomposed ("e" plus separate accent marks, NFD; some keyboards, text pasted from PDFs, some Excel files); both
   look the same. Person names and addresses are converted to NFC where they enter: every `FullName`, `GuardianName`,
   `Address` and `ResidentialArea` property of a DTO carries `[VietnameseText]` (a unit test fails on one without
   it), and the importers convert the name and address cells. Checks, comparisons and stored values then see one
   form, and the length counts letters, not marks. This invisible conversion is the one change SAWP makes to typed
   text.
   **Every other field is read exactly as typed** – codes, emails, phones, passwords, tokens: NFC also maps
   a few look-alike characters to ASCII (the Kelvin sign U+212A becomes "K"), which would let an invalid student code
   pass its check. Gender and relationship cells are matched in either form and saved as fixed values. Database
   searches find text in either form anyway (the collation treats both forms as equal).
6. One message per broken rule, checked in this order: missing, too long, HTML, repeated spaces / tab / line break,
   character not allowed (the message names it), fewer than 2 words.

Out of scope (refused; the school types the closest supported form):

- Single-word names (some elderly people of ethnic groups): add the family name used on the school's records.
- Apostrophes and hyphens, e.g. the Ê Đê prefix "H'Hen Niê": typed "H Hen Niê", as official records also do.
- Letters of other alphabets and foreign names (ü, ñ, Cyrillic, Chinese …): typed without them ("Muller Hans").
- Names longer than 100 characters.
- Letter case: decided separately in [OVR-17](#ovr-17) (each word starts with a capital letter).
- Names stored before this change are not converted or re-checked until someone edits them (database searches find
  them in either form).

- Code: `StudentValidationHelper.ValidateFullName` and `VietnameseLetters`; `Core/Common/UnicodeText.cs` (`Nfc`,
  `NfcStringJsonConverter`, `VietnameseTextAttribute`); the importers' name and address cells; frontend `validatePersonFullName` (`utils/validation.ts`), which the
  student detail form uses too. Every form and import calls these.
- Where the rule is checked (each with a unit test; the forms also in the browser spec of person names):

  | Name | Backend | Frontend |
  |---|---|---|
  | Student | `StudentService` create, edit, duplicate resolution; `StudentImporter` | create-student form, student detail form |
  | Guardian | `StudentService` guardian input (create student, add guardian) and contact edit; `StudentImporter` | create-student form, guardian section (`guardianFieldErrors`) |
  | Staff account | `AdminService.CreateUserAsync`; `StaffImporter` | account form (System Administrator) |
  | Own profile (every role, Parent included) | `AuthService.UpdateProfileAsync` | profile page |
  | First Admin | `DbInitializer.SeedFirstAdminAsync` (`Seed:Admin:FullName`; start-up stops with an error) | – |

  Not a name entry: the class import's optional name cell is only compared with the stored name (IMP-C06), and a
  Parent account takes the name of its guardian record, which was checked when the record was saved.
- Every path stores the name trimmed only; no path collapses spaces inside a name.
- MSG103 ("2 đến 100 ký tự") is no longer used for names; the SRS messages are to be updated.

## OVR-17

**Person names: each word starts with a capital letter** (decided 08/12/2026; settles import spec D7; adds to
OVR-16). Applies to every person name that OVR-16 covers, in every form, import and API request.

1. **Rule.** Each word of a name starts with an upper-case letter and the rest of the word is lower case:
   "Nguyễn Văn An". This is how birth certificates and school records write names. A one-letter word is a capital
   letter ("Lê Y", "Như Ý", "H Hen Niê"). Checked by comparing each word with the same word written with its first
   letter upper-cased and the rest lower-cased; the .NET and browser case conversions are correct for every Vietnamese
   letter, đ/Đ included.
2. **Refused, with the fix offered.** A name that breaks the rule is refused with the reason and the suggested form
   (e.g. "nguyễn văn AN" → "Nguyễn Văn An"). The form shows the suggestion and saves it only when the user accepts it.
   SAWP never capitalises a name silently: values are checked as typed (import spec IMP-G01).
3. **Imports.** The row is an error whose message gives the suggested form. Office Staff correct the file, as for any
   other row error.
   **Option (added 08/12/2026):** the student import has a checkbox "Tự động chuẩn hóa viết hoa họ tên". With it on, the
   check saves nothing and gives back the file with every student and guardian name that broke the rule re-cased; each
   changed cell has another fill colour and the result column says what changed ("Họ và tên: 'nguyễn văn an' →
   'Nguyễn Văn An'"). Office Staff review that file, fix any other error and import it. Nothing is capitalised
   without the user seeing it, so rule 2 still holds.
4. **Existing names** are not re-checked until someone edits them (as in OVR-16).

- Code: built. The case check is the last check of `StudentValidationHelper.ValidateFullName` and of the frontend
  `validatePersonFullName`, so every path of OVR-16 (forms, imports, API, first admin) applies it.
  `SuggestNameCapitalisation` (backend) and `suggestNameCapitalisation` / `nameCapitalisationSuggestion` (frontend)
  give the suggested form. `components/common/NameCaseHint.tsx` shows it under each name field (student create and
  edit, guardian on the create form, guardian add and contact edit, staff account, profile) with a button that puts it
  into the field; nothing changes until the user clicks it. The default first-admin name and the demo data follow the
  rule ("Quản Trị Viên Hệ Thống").
- Message: "{Trường} phải viết hoa chữ cái đầu của mỗi từ (gợi ý: {tên đã viết hoa})."; the SRS message list is to be
  updated.

## OVR-18

**A student is created without a class** (decided 08/12/2026). The create-student form records the student only; it
has no class field. A student is placed in a class by the class-assignment import (UC-21, OVR-06) or by assigning
students to a class (UC-18), where the school year is always explicit.

- Why: the old "Xếp lớp dự kiến" list showed only the active school year's classes without naming the year, and was
  empty when there was no active year, so a student enrolled for the coming (Draft) year could not be placed there.
  One placement path keeps the class-size and age checks in one place.
- Changes UC-08 step 3 ("grade/initial class (optional)") and step 4 (class capacity).
- Code: built. `CreateStudentModal` / the create page has no class field; `CreateStudentDto` has no
  `InitialClassId`. MSG100 (class full on student create or update) is retired; the id is not reused.

## OVR-19

**The System Administrator runs the system, not school operations** (decided 08/12/2026). The System Administrator
keeps user accounts, roles and permissions, account links, reference data, notification templates, the audit log and
password resets. School operations belong to the school's staff: Office Staff keep the school calendar (UC-20) and the
student and class reports (UC-50, with the School Board read-only); Service Staff keep the lunch service days (UC-33)
and restore meals (UC-35).

- Why: least privilege and separation of duties. The System Administrator is IT staff; giving that role the calendar,
  the meal list and student reports gives it data and decisions it does not need.
- Changes UC-20, UC-33, UC-35 and UC-50 (the System Administrator is no longer an actor) and MSG202 (only Service Staff
  restore a meal after the cutoff). The former UC-59 Manage System Settings (calendar tab, lunch cutoff) is still to be settled.
- Code: built (10/12/2026). The school calendar is the Office Staff page "Lịch năm học & Học bù" (`/office/calendar`,
  `SchoolCalendarPage`); `GET /api/admin/calendar` is for the school roles and `PUT calendar/day`, `PUT calendar/range`
  for Office Staff only. System Configuration (`/admin/config`) is for the System Administrator and keeps only the role
  permissions. The lunch, report and meal restore endpoints already left the Administrator out; the unreachable
  Administrator branches of `LunchService` (lunch registration and cancellation) are removed too. (The route prefix
  `/api/admin/calendar` stays, so the API addresses do not change.)

## OVR-20

**A past unexcused absence may become an excused absence when a contact note exists** (decided 08/12/2026). Office
Staff may correct a past day's Unexcused absence to Excused absence only when the record has a contact note in effect
(OVR-10; not superseded), with the usual reason of 5 to 500 characters (BR-22) that cites the contact. Without such a
note the correction is still refused (MSG79, new text: "Chỉ được chuyển buổi vắng của ngày đã qua sang Vắng có phép khi
buổi vắng đó có ghi chú liên hệ gia đình còn hiệu lực."). The lunch meal of that day is not changed (BR-74).

- Why: a family that told the school about an absence (by phone, before or on the day) otherwise stayed "unexcused"
  for good, because the Teacher had forgotten to record it and a past day could not be excused.
- Changes UC-23 (E2, new A3), BR-23, MSG79.
- Code: built (11/12/2026).
  - `AttendanceService.CorrectAttendanceAsync` lets Office Staff change a past day's Unexcused absence to Excused
    absence when the record has a contact note that is not superseded (`HasContactNoteInEffectAsync`). Any other past
    change to Excused absence (no note, only superseded notes, a Present or Late record) is refused with MSG79 in the
    new text. The reason (5 to 500 characters) and the remark of an excused absence without an approved leave are
    checked as before; the audit entry is the usual `ATTENDANCE_CORRECT`; a past day's lunch is not touched (BR-74).
  - The Teacher's save of an unlocked sheet does not go through this check (OVR-57).
  - The contact note dialog stays open after a save; it now tells the modal whether anything typed is still unsaved,
    so Esc closes it after a save without the "discard changes?" question (`GeometricModal` prop `hasUnsavedInput`).
  - Unit tests `OVR20_*` in `AttendanceServiceTests`.

## OVR-21

**No System Administrator review of an email change** (decided 08/12/2026, confirmed by OVR-25). Office Staff change
a Parent account's email themselves after confirming the person's identity outside SAWP; the new address takes effect
when the confirmation link sent to it is opened (BR-69, UC-12). There is no request to the System Administrator and no
review step.

- Why: the System Administrator has no way to check the person's identity; Office Staff do, and they also create the
  Parent accounts (OVR-25).
- Code: built (10/12/2026). On "Tài khoản phụ huynh", tab "Đổi email phụ huynh", Office Staff pick a Parent account,
  type the new email and send the confirmation link (`POST /api/account-requests/email-change`, body `guardianId`,
  `newEmail`). The new email is refused when it is invalid (MSG134), the same as now, used by an account that is not
  deactivated (MSG136) or the email of a staff account (MSG135, BR-68). The list shows a change still waiting for its
  confirmation (an open email-change link) and sends the link again. Removed: the review flow added on 29/11
  (`EmailChangeRequest`, its table, the reason field, the Administrator's approve / reject / resend, the "requests I
  sent" list, the review notifications); migration `DropEmailChangeRequests`. The change is in the audit log
  (`USER_CHANGE_EMAIL` with Office Staff as the actor, and again when the Parent confirms).

## OVR-22

**The staff Excel import is part of Manage User Accounts** (decided 08/12/2026; UC-54 A6). The System Administrator
imports staff accounts from the template: full name, email and role required; phone, staff code (unique), position and
department optional. Roles are only Giáo viên, Giáo vụ / Văn phòng, Nhân viên Bếp / Bán trú and Ban Giám hiệu, never
Parent or System Administrator. The import creates new accounts only and saves the whole file or nothing (OVR-13).
Imported accounts are Disabled and get no email, unless "Kích hoạt tài khoản ngay" is ticked and the roles are confirmed
(MSG65, OVR-07); then each one is enabled and gets its activation link. No password is ever in the file.

- Code: built. Rules: [import-spec.md](import-spec.md) section 10.

## OVR-23

**A student's age is a warning, never a refusal** (decided 08/12/2026; BR-79 in the updated SRS). The age for a
school year is the school year's start year minus the year of birth; the standard age of Grade g is g + 5 (Grade 1: 6,
Grade 5: 10). Only a date of birth that is not a valid date or lies in the future is an error.

- Without a grade (student form, student import): an age outside 6–10 is a warning (MSG98).
- With a grade (assigning to a class, class import): older than the standard age is a warning naming the gap and the
  possible reasons (late entry, a decision of the commune People's Committee chairman, repeating a grade) (MSG99);
  younger is a warning naming the only reason, skipping a grade by the principal's decision (MSG324).
- Office Staff acknowledge the warning before saving; the audit entry records it. SAWP does not record which exception
  applies and keeps no documents for it.
- Why: SAWP does no admissions (BR-10), and the school charter allows late entry, repeating and skipping, so an age
  band that refuses a student had no source.
- Changes UC-08, UC-09, UC-18 (E2), MSG98 and MSG99 (now warnings), new MSG324.
- Code: built 12/12/2026. `Core/Common/StudentAgeRule.cs` is the one shared rule (age, standard age, the three
  warnings, the date-of-birth error); the 5–15 band, the per-grade age band and the over-age exception are gone.
  - Student form (`StudentService`): a new student is compared with the standard ages of the active school year; a
    changed date of birth with the grade of the student's class in the active and in a Draft school year
    (`StudentPlacements`), or with the standard ages when the student has no class. An unchanged date of birth is not
    checked again, so editing other fields asks nothing.
  - Class assignment (`ClassService.AssignStudentsToClassAsync`), student import (`StudentImporter`, both modes) and
    class import (`ClassImporter`) use the same rule.
  - Nothing is saved until the request says the warning was acknowledged (`AgeWarningAcknowledged` on the student
    form, `AgeWarningsAcknowledged` on class assignment and both imports). Without it the API answers with the
    warning's code (MSG98, MSG99 or MSG324) and the warning texts; the screens show them with a tick box and send the
    save again.
  - The audit entry of the save (`STUDENT_CREATE`, `STUDENT_UPDATE`, `CLASS_ASSIGN_STUDENTS`, `STUDENT_BULK_IMPORT`,
    `CLASS_IMPORT_ASSIGNMENTS`) lists the acknowledged warnings in `AcknowledgedAgeWarnings` (code, student code, age,
    grade, gap).
  - Rules: [import-spec.md](import-spec.md) section 5. Change note:
    [2026-12-12_00-51_age-warning.md](change_notes/2026-12-12_00-51_age-warning.md).

## OVR-24

**System Administrator accounts are created only by the operator of the deployment** (decided 08/12/2026; BR-80 in the
updated SRS). Within SAWP no one can create a System Administrator account or give an account that role (UC-54 step 3
and A5). The operator creates it outside the user interface with a temporary password to change at the next sign-in,
and the action is in the audit log. The email of a System Administrator account is for communication only: no
activation or password link is ever sent to it.

- Code: built (10/12/2026). Creating an account and changing a role refuse the System Administrator role, and the role of
  a System Administrator account cannot be changed in SAWP either (only the operator grants or withdraws it); the
  account form and the role editor no longer offer the role. The staff import already refused it.

## OVR-25

**Office Staff create Parent accounts; there is no account request and no System Administrator approval** (decided
08/12/2026; revises OVR-04). UC-14 becomes "Create Parent Accounts"; the former UC-68 Review Account Requests is removed.

1. Office Staff open Parent Accounts (directly, from a student's guardians, or from the student import result) and
   select guardians on "Phụ huynh chưa có tài khoản".
2. The system checks every row: the guardian manages at least one student (OVR-12), has a valid email that no enabled
   or staff account uses (BR-64, BR-68), has no account, and the same email is not selected twice.
3. Office Staff check each email against the school's enrolment form and confirm (MSG325: "Tạo {số lượng} tài khoản
   phụ huynh? Hãy đối chiếu email của từng người giám hộ với phiếu nhập học trước khi xác nhận.").
4. Each valid row is created on its own (BR-67): an enabled Parent account in Pending Activation, linked to the
   guardian record, with its activation link and an audit entry. A row whose email was taken meanwhile is not created
   (MSG291); a failed email still creates the account (MSG292), and Office Staff resend the link later.

- The System Administrator keeps oversight, not approval: a read-only list of the Parent accounts Office Staff created
  (who, when, from which guardian record, status), disabling an account, and the audit log.
- Why: the System Administrator saw only the checks the system had already run and had no way to know whether an email
  belongs to the right parent; only Office Staff can check that, against the enrolment form or with the parent in
  person. The approval added work without adding a check. The risk that remains, a valid but wrong email, is covered by
  that check against the enrolment form.
- Removed: the request's title, reason, note, drafts, resubmit and close; the statuses Draft, Submitted, InReview,
  Rejected and Closed; MSG61, MSG125, MSG126, MSG128–MSG130, MSG137, MSG287–MSG290. Reworded: MSG60 ("Đã tạo {số lượng}
  tài khoản phụ huynh; liên kết kích hoạt đã được gửi qua email."), MSG131, MSG138, MSG139. Changes BR-46 (the System
  Administrator creates staff accounts; Office Staff create Parent accounts), BR-63, BR-64, BR-66, BR-67, BR-73.
- Kept: accounts are created only from guardian records and linked at creation (BR-66); staff accounts are never Parent
  accounts (BR-68); the `AccountRequest` / `AccountRequestItem` tables stay as the record of one creation and its rows.
- Code: built (10/12/2026). Office Staff create the accounts on "Tài khoản phụ huynh" (`/office/account-requests`):
  select guardians, the checks of every row (`POST /api/account-requests/check`; the guardian must manage a student,
  BR-76), the MSG325 confirmation, then `POST /api/account-requests` creates each row on its own and returns the result
  of every row (MSG60, MSG139, MSG291, MSG292). "Tài khoản đã tạo" lists the rows an Office Staff member created and
  resends activation links. The System Administrator reads every row on `/admin/account-requests` (read only,
  `GET /api/account-requests/created/paged`). Removed: the request form, drafts, resubmit, close rows, the
  Administrator's review and its endpoints (`review`, `decisions`, `mine`, `{id}`), the request notifications, and the
  columns Title, Reason, Note, Status, FollowsUpRequestId, SubmittedAt, CompletedAt, DecidedByUserId and DecidedAt
  (migration `CreateParentAccountsDirectly`; `RequestedByUserId` is now `CreatedByUserId`). Each account gets the audit
  entry `PARENT_ACCOUNT_CREATE`. The Parent email change review (OVR-21) is not changed yet.

## OVR-26

**Contact notes: the School Board reads them, the System Administrator does not, and the audit log keeps no note
text** (decided 09/12/2026). BR-62 now names the roles: the homeroom Teacher and Office Staff record contact notes,
the School Board reads them (to follow up families that cannot be reached), and Parents and the System Administrator
never see them. The audit entry of a note records who, when and which absence, but not the note text.

- Why: notes hold personal information about families; the System Administrator has no school role and can read the
  audit log, so the text must not be copied there.
- Code: built (10/12/2026). `AttendanceService.AddContactNoteAsync` no longer writes the note text into the audit entry
  (it keeps the record, student, date, session, contact time, channel and outcome). Entries written before the fix
  still hold the text; they are test data and go with the next database reset. The access checks already matched.

## OVR-27

**Student history and school notices are specified as built; the former UC-65 (acknowledgements) is removed** (decided
09/12/2026).

- UC-13 View Student Administrative History is the "Lịch sử học sinh" tab of the student detail: class assignments of
  every school year, attendance counts, recent requests and lunch registrations; Office Staff and the School Board see
  any student and also the recent audit entries of the record; the homeroom Teacher sees the students of the class;
  the Parent sees the children they manage (MSG10 otherwise, MSG11 when the student does not exist).
- UC-48 Publish School Announcement is the "Phát thông báo trường" page: Office Staff and the School Board send a notice
  at once to the whole school, one role, a grade or a class (for a grade or a class: the homeroom Teacher and the
  managing Parents); title 5–150 and content 5–450 characters (MSG01), no recipients gives MSG43; no draft, no
  scheduling, no acknowledgement; the page shows the read count of each notice. MSG67 is the success text
  "Đã gửi thông báo tới {số người nhận} người nhận."
- Why: the SRS must describe what the app does; drafts, scheduling and formal acknowledgement were never asked for, and
  a read count is part of sending a notice.
- Open: should "the whole school" include System Administrator accounts and the sender?
- Code: built. Use the MSG67 id for the success message when the code is next touched.

## OVR-28

**SAWP keeps no class timetables** (decided 09/12/2026). The former UC-18 Manage Class Schedule and former UC-19 View Child or Class
Schedule are removed, with BR-19, MSG17 and the ClassSchedule entity. The school makes the timetable outside SAWP and
the homeroom Teacher posts its picture as a pinned post on the class feed (UC-56), which works today.

- Why: the team chose to post the timetable picture; a timetable module would be built and tested for something a
  picture already covers.
- Code: built (10/12/2026). The `ClassSchedule` entity, table, repository and demo seed are removed (migration
  `RemoveUnusedTablesAndClassRoom`); deleting a class no longer looks for a timetable.

## OVR-29

**No reference data or notification template use cases** (decided 09/12/2026). The former UC-56 Manage Reference Data and former UC-57
Configure Notification Templates are removed, with the ReferenceItem and NotificationTemplate entities.

- Why: nothing in the app reads these values (document types are fixed in the code, notification texts are written
  where they are sent), so the screens change nothing; messages stay fixed in the SRS message list.
- Code: built (10/12/2026). The Administrator's reference data and template tabs, their endpoints
  (`reference-items`, `notification-templates`), service methods, seeds, audit actions and tables are removed (migration
  `RemoveUnusedTablesAndClassRoom`).

## OVR-30

**Office Staff may delete a student created by mistake, only while it has no history** (decided 09/12/2026). UC-09
gets A2 (delete) and E2 (refused); new BR-81; MSG326 (confirm), MSG327 (deleted), MSG328 (refused, naming what the
student already has).

- History means any class assignment (Draft school years included), attendance record, lunch registration,
  administrative request, evaluation or boarding incident, or a Parent account that manages only this student.
- Deleting removes the student, its guardian links and the guardian records linked to no other student, frees the
  student code and writes an audit entry. A student with history is archived instead (BR-52).
- Why: a student created with a wrong code cannot be fixed any other way (an update import never changes the code);
  allowing it only without history means no record of a real student is lost.
- Code: built (10/12/2026). [Xóa học sinh] on the student record (Office Staff) asks MSG326 and calls
  `DELETE /api/students/{id}`; `StudentService.DeleteStudentAsync` checks the history and answers MSG327 or MSG328
  (naming what the student has), deletes guardian records linked to no other student (one that a Parent account
  creation record refers to is kept) and writes `STUDENT_DELETE`. The links from attendance records, class
  assignments, lunch registrations, evaluations and administrative requests are Restrict (migration
  `StudentHistoryRestrictAndOptionalStaffFields`); the guardian links stay Cascade.

## OVR-31

**A class has no room number** (decided 09/12/2026). The SRS never had it; UC-19 shows class name, grade and capacity.

- Why: the values are invented by the code ("Phòng 10D"), nothing uses them except one Office Staff card, and a field
  nobody keeps becomes wrong data.
- Code: built (10/12/2026). `Classes.RoomNumber` is dropped (migration `RemoveUnusedTablesAndClassRoom`) with its DTO
  fields, checks, the create and edit dialog field, the class card line and the demo seed values.

## OVR-32

**Attendance works as the team built it: the Teacher can save a sheet again on the same day, and Office Staff can
unlock the sheet of a past day** (decided 09/12/2026).

- Context: the SRS locked an attendance sheet for the Teacher as soon as it was submitted, and Office Staff corrected
  records one at a time. The app (commits `59c3e75`, 28/11, and `29c4c96`, 29/11) does something else: the Teacher can
  save the sheet again until the end of the day, and Office Staff can unlock the sheet of a past day.
- Decision:
  - On the same school day, the homeroom Teacher may save a submitted sheet again as often as needed, with no reason.
  - After that day the sheet is locked for the Teacher. The Teacher can send a re-attendance request with a reason of
    at least 5 characters.
  - Office Staff can unlock the whole sheet of any past school day, on a request or on their own, with an optional
    note. They can also reject a pending request.
  - The Teacher saves the unlocked sheet once. That save, or Office Staff locking the sheet again, ends the unlock.
  - A request is Pending, Unlocked, Completed or Rejected. The notifications are MSG329 (unlocked), MSG330 (rejected)
    and MSG331 (completed).
  - Office Staff still correct a single record with a reason of 5 to 500 characters (UC-23, BR-22).
- Why: this is the design of the team member who owns the attendance code, the demo uses it, and it lets a Teacher
  fix a mistake the same day without asking anyone.
- Settled by OVR-57 (10/12/2026): saving an unlocked sheet asks for no reason per record and is not bound by the rule
  of OVR-20 (a past unexcused absence may become excused only when a contact note exists). The unlock is the
  authorisation.
- Code: built. Do not rework it; ask before changing the unlock flow.

## OVR-33

**Failed sign-ins are limited per email address, and requests for emailed links are also limited per client**
(decided 09/12/2026).

- Context: nothing limited failed sign-ins, so anyone could keep guessing passwords for an email address (Jira
  SSAWP-179, SSAWP-346). Requests for password links were limited per email address only, so one client could ask
  for links for many addresses.
- Decision:
  - After 5 failed sign-ins for one email address within 15 minutes, every sign-in with that address is refused for
    15 minutes, even with the correct password, with message MSG332 (new in the next SRS version: "Bạn đã đăng nhập
    sai quá nhiều lần. Vui lòng thử lại sau ít phút."; amended 11/12/2026: no waiting time, as MSG58).
  - An email address that belongs to no account is counted the same way, so the answer never shows whether an account
    exists.
  - A successful sign-in clears the count. The number of failures and the waiting time are settings.
  - Password and activation link requests are also limited per client, by default 10 requests in 15 minutes from one
    network address (MSG58).
  - New business rule BR-82; BR-04 gains the per-client limit.
- Why: a limit stops password guessing. Counting per typed address, whether or not an account has it, gives no hint
  about which accounts exist. The wait is short, so someone who locks out another user on purpose cannot do it for
  long.
- Code: built (11/12/2026, SSAWP-179, SSAWP-346).
  - `AuthService.LoginAsync` checks the lock before the account lookup and counts every MSG02 failure for the address
    as typed (trimmed, any letter case); the correct password clears the count. A locked address gets MSG332, HTTP 429, audit reason `TooManyFailedSignIns`. MSG332 names no
    waiting time (amended 11/12/2026), so it says nothing about when the lock started or ends.
  - `RequestPasswordLinkAsync` also limits requests per client address (`AccountLinks:MaxRequestsPerClientPerWindow`,
    10; 200 in `appsettings.Development.json`, where every system test runs from one machine).
  - The counts live in memory behind `ISignInAttemptStore` (`MemorySignInAttemptStore`, entries expire with their
    window, size-limited). Settings: `SignInLimit:MaxFailures`, `WindowMinutes`, `LockMinutes`.
  - The client address is the connection's; only trusted proxies may forward the visitor's address
    (`ReverseProxy:TrustCloudflare` with Cloudflare's ranges in `ReverseProxy:CloudflareNetworks` of `appsettings.json`,
    `ReverseProxy:TrustedNetworks`; README, "Running behind Cloudflare").

## OVR-34

**Sign-ins and refused account actions are written to the audit log** (decided 09/12/2026).

- Context: the app has written these entries since 08/12/2026 (SSAWP-339), but BR-49 listed only roles, permissions,
  profile links and settings.
- Decision: BR-49 also requires audit entries for successful sign-ins, refused sign-ins, refused changes of one's own
  password, password link requests and refused links, each with its reason. An entry never holds a typed password or
  a link. It holds the email typed at a refused sign-in only when that text is a valid email address. The audit log
  shows the actor of an entry written before anyone signed in as "Người dùng chưa đăng nhập".
- Why: these are the security events an investigation needs, and the requirements must ask for what the app records.
- Open, not decided: Office Staff and the School Board read the audit log, so they see the emails typed at refused
  sign-ins (Jira SSAWP-537).
- Code: built.

## OVR-35

**The School Board reads the staff list** (decided 09/12/2026).

- Context: the app gives the School Board a read-only staff list ("Danh sách nhân sự", `/staff`); the SRS gave the
  staff list to the System Administrator only.
- Decision: the School Board reads the staff list: staff code, name, role, position, department, homeroom class,
  contact details and account status. It cannot import, create, enable or change accounts (UC-54 A7).
- Why: the Board manages the school's staff and needs to know who works there and how to reach them. Reading changes
  nothing, so least privilege still holds.
- Code: built.

## OVR-36

**Feature group 3 is called "School Year & Class Management"** (decided 09/12/2026).

- Context: the group was "School Year, Class & Schedule Management", but its schedule use cases were removed by
  OVR-28.
- Decision: the new name is used in the SRS headings, the use case list and the use case diagrams.
- Why: a group named after a function SAWP no longer has would mislead readers.
- Code: none. Use the new name in documents.

## OVR-37

**There is no maximum number of guardians per student, and SAWP records no custody decision** (decided 09/12/2026).

- Context: BR-12 allows several guardians per student, but nothing said whether there is a limit or what happens when
  a student's parents live apart.
- Decision: SAWP sets no maximum number of guardians per student. When parents live apart, the school decides from its
  own records which guardian manages the student in the app (OVR-12, BR-76). The other guardians stay contacts of the
  school and do not see the student's data. SAWP stores no custody information.
- Why: a fixed maximum would turn away real families. Custody is decided outside the school, and the single managing
  account (OVR-12) already lets the school follow that decision.
- Code: not built. `StudentService` still refuses a second guardian with "Mỗi học sinh chỉ được liên kết tối đa 1
  người giám hộ." This limit must go, together with the rest of OVR-12: a calling order for each guardian, and one
  guardian marked as managing the student in the app.

## OVR-38

**A change of homeroom Teacher takes effect at once; there are no dated homeroom assignments** (decided 09/12/2026).

- Context: the SRS had Office Staff choose a teacher and an effective date, and kept every assignment with its dates
  in a HomeroomAssignment table. The app has one homeroom teacher field on the class, changes it at once, and writes
  the previous and the new teacher to the audit log.
- Decision:
  - A class has at most one homeroom Teacher at a time, and a Teacher is homeroom Teacher of at most one class per
    school year (BR-16).
  - A change takes effect immediately. The previous Teacher loses homeroom access to the class, and the new Teacher
    gets it, the class's earlier records included.
  - The audit log is the record of who was homeroom Teacher when. Each record keeps its own author (who took the
    attendance, wrote the evaluation, decided the leave request).
- Why: homeroom teachers change rarely, for example for sick or maternity leave. The audit log answers who taught the
  class on a given date. Dated assignments would need a history table, a date field and date-aware access checks, for
  little use.
- Code: built. Do not add effective dates or a homeroom history table.

## OVR-39

**The student Excel import has two dialogs: one for new students, and one that updates existing students and their
primary guardian** (decided 09/12/2026; follows OVR-13).

- Context: there is one import dialog with a choice of mode (OVR-13) and one template. The template marks the guardian
  columns as required, but the update mode ignores them. A wrong guardian phone number or email could therefore only be
  fixed one student at a time.
- Decision:
  - Two buttons on Student Records, "Nhập học sinh mới" and "Cập nhật học sinh". Each dialog has its own template,
    checks, preview and result, and there is no mode choice.
  - Both follow the rules of every import: header check, all or nothing (BR-77), warnings acknowledged before
    confirming, refused rows downloadable with a result column, and audit entries.
  - **Import new students:** as today's new-only mode. Students are imported with their primary guardian (OVR-15).
  - **Update students:** the template has the same columns, but only "Mã học sinh" is required, and an empty cell means
    "no change". Office Staff can correct the file they imported and upload it again.
  - A row changes the student's name, date of birth, gender and address, and the student's **primary guardian**
    (calling order 1): name, relationship, phone, email, and the guardian's address from the same address column.
  - The student code and the status never change.
  - A row is refused when it would:
    - change the email of a guardian who has a Parent account (the school does that in the guardian form, BR-69);
    - use an email that belongs to another guardian record or to an enabled staff account (BR-68);
    - change a guardian record shared with a sibling differently from another row.
  - The update never adds, removes or replaces a guardian and never changes which guardian manages the student.
  - The preview shows each change as old value → new value, and says when a guardian record is shared with other
    students.
  - Other contacts (calling order 2 and later) are added and corrected one at a time in the student's guardian section.
- Why: each dialog has one job, so its template says exactly what it does. Most guardian data enters SAWP through the
  new-students import, so the update must be able to correct it, especially a wrong email, which blocks the family's
  Parent account.
- Code: partly built. The update mode changes the student and the primary guardian, with the refusals above and the
  warnings of OVR-52 (`StudentImporter.Updates.cs`; the guardian's address is shown and saved only for a filled address
  cell). A changed name or phone is also copied to the guardian's Parent account (`GuardianAccountContact.cs`), as the
  guardian form does. There is still one dialog with a mode choice and one template; the separate templates and the two dialogs are
  not built.

## OVR-40

**There are no temporary passwords, and Reset User Password (former UC-60) is removed** (decided 09/12/2026).

- Context: OVR-03 replaced default passwords with emailed links, but the former UC-60 still let the System Administrator set a
  temporary password for another user (the [MK] button in User Accounts).
- Decision:
  - SAWP never issues a temporary password.
  - A user who forgot the password uses the emailed reset link (UC-06). A user who lost access to their mailbox gets a
    new email address from the school after an identity check (BR-69), confirms it, then resets the password.
  - The only temporary password is the one the deployment operator sets for a System Administrator account (OVR-24,
    BR-80). It must be changed at the next sign-in, on the "Change Temporary Password" page, which stays for those
    accounts only.
  - MSG286 is retired.
- Why: a password handed over by another person is the weakest point of an account's life: it can be read, reused or
  sent to the wrong person. Every non-administrator case is already covered by emailed links. Administrators have no
  email recovery (BR-04, BR-65), so the operator's procedure stays for them.
- Code: built (10/12/2026). The [MK] button, `POST users/{id}/reset-password`, `AdminService.ResetUserPasswordAsync`
  and the audit action `UserResetPassword` are removed. The forced change page for operator-created Administrator
  accounts stays.

## OVR-41

**SAWP keeps no boarding incident records** (decided 09/12/2026).

- Context: a daily boarding incident log (meal or nap incidents recorded by the Teacher and shown to the Parent) was
  added on 14–15/11/2026 (migration `20261114171149_AddBoardingQuotaAndIncidents`). Its endpoints and screens were
  removed on 22–24/11 (SSAWP-175, SSAWP-177), but the `BoardingIncidents` table stayed, unused, and was copied into the
  SRS entity list.
- Decision: the BoardingIncident entity is removed from the SRS (entity table, both ERDs, BR-81).
- Why: no use case writes or reads it, and supervising meal or rest periods is outside SAWP's scope.
- Code: built (10/12/2026). The `BoardingIncident` entity, its table (migration `RemoveUnusedTablesAndClassRoom`) and the
  audit action `BoardingIncidentCreate` are removed.

## OVR-42

**Contact book: a weekly evaluation the Parent has acknowledged is final, and the homeroom Teacher can remove
comments** (decided 09/12/2026).

- Context: BR-59 asked for "a new follow-up weekly evaluation or note" after the Parent acknowledges an evaluation,
  while BR-61 allows one evaluation per student per week. The app refuses every change after the acknowledgement and
  has no follow-up. On the class feed, the app lets only a comment's author delete it (commit `208f681`), while BR-58,
  UC-56 A3 and UC-57 A1 let the homeroom Teacher remove inappropriate comments.
- Decision:
  - Once the Parent acknowledges a weekly evaluation, nobody changes it, and there is no follow-up evaluation or note.
    BR-59 loses its last sentence.
  - The homeroom Teacher can remove a Parent's comment on the class feed (BR-58 unchanged).
- Why: one evaluation per week and a signature that means "read and agreed" leave no room for a second version, and
  the app already works this way. A class feed shared by many families needs someone who can remove an inappropriate
  comment, and the homeroom Teacher answers for the class.
- Code: `EContactBookService.DeleteCommentAsync` lets the comment's author or the homeroom Teacher of the class delete
  a comment (anyone else gets MSG10), and writes the deletion to the audit log with the person who deleted it as the
  actor. The class feed (`GetClassPostsAsync`) shows the delete action on every comment to the homeroom Teacher.
  Unit test `TC_CTB_14_OVR42_…`; system test TC_CTB_14.

## OVR-43

**Weekly evaluations can be finalized, lock at the end of the week and can be unlocked, as the app does** (decided
09/12/2026).

- Context: the team built finalize, finalize-week and unlock on 29/11/2026 (commit `13944bc`, with unit tests), but
  UC-58 described only the lock after the Parent's acknowledgement.
- Decision:
  - The homeroom Teacher can finalize ("Chốt") one weekly evaluation, or every evaluation of the class for a week
    ("Chốt nhận xét Tuần n").
  - An evaluation also locks by itself when its week is over.
  - The Teacher can unlock ("Mở khóa nhận xét") a finalized or past-week evaluation to correct it, but not one the
    Parent has acknowledged.
  - Finalizing changes nothing for the Parent, who sees an evaluation as soon as it is saved.
  - New messages MSG333 (one evaluation finalized), MSG334 (a week finalized) and MSG335 (unlocked) take the app's
    texts.
- Why: the design of the team member who owns the contact book code, with tests. The end-of-week lock stops old
  evaluations from changing silently, and the Parent's acknowledgement still makes an evaluation final.
- Code: built. Give the success texts their message ids (MSG333–MSG335) when the code is next touched.

## OVR-44

**Office Staff and the School Board read the contact book of every class** (decided 09/12/2026).

- Context: the API already lets Office Staff and the School Board read class feed posts, attachments and weekly
  evaluations, and lets Office Staff upload attachments. No screen or menu gives them access: the Class Contact Book
  page is for Teachers only.
- Decision:
  - Office Staff and the School Board open the Class Contact Book of any class, read only: posts, attachments,
    comments, and the weekly evaluations with the private note to the Parent and the Parent's acknowledgement and
    feedback.
  - They never post, comment, like, moderate, write, finalize, unlock or acknowledge.
- Why: the school answers for what its teachers tell families, and Office Staff and the School Board follow up
  complaints and oversee the classes. Reading changes nothing, so least privilege still holds.
- Code: built (11/12/2026).
  - Page `ClassContactBookViewPage` at `/contact-book`, menu entry "Sổ liên lạc lớp" for Office Staff and the School
    Board: a class picker (the classes of the active school year; the chosen class stays in the address as
    `?classId=`), the tab "Bảng tin lớp" (posts, attachments, reactions as a count, comments) and the tab "Sổ nhận xét
    học sinh" (week picker, roster, and the details of a weekly evaluation with the private note to the Parent and the
    Parent's acknowledgement and feedback). The page has no control that changes anything.
  - The API already let both roles read the feed, the attachments and the evaluations (`HasClassAccessAsync`, the roster
    and the student evaluations); `ContactBookController` refuses every change to them by role (only Teacher or Parent
    endpoints). `upload-attachment` is now for Teachers only.
  - The school-week helper of the Teacher's page moved to `sawp-frontend/src/utils/schoolWeeks.ts` and is shared.

## OVR-45

**Only Service Staff restore a cancelled meal** (decided 10/12/2026).

- Context: the restore-meal endpoint (`LunchController`) accepts the homeroom Teacher (own class) and Office Staff
  before the cutoff, and Service Staff at any time. No screen gives Teachers or Office Staff a restore button: the
  button is on the kitchen pages and shown to Service Staff only, and the Teacher's Class Boarding page is read only.
  The SRS said both "Service Staff restore" and "the Teacher restores".
- Decision:
  - Service Staff restore a cancelled meal (UC-35). After the cutoff they must give a reason, and every restore is
    written to the audit log (BR-31).
  - A locked meal day refuses a restore until Service Staff unlock it (MSG27).
  - A meal cancelled because of attendance comes back by itself when the attendance changes back (BR-74).
- Why: the kitchen owns the meal count. One role restoring keeps the count and its audit trail in one place, and it is
  what the screens already do.
- Code: built (10/12/2026). `POST /api/lunch/restore-meal` is for Service Staff only; `RestoreMealForStudentAsync`
  refuses any caller with roles but without Service Staff. The restore after a Parent withdraws a leave request is a
  system action and passes no roles, so it works before the cutoff only, as before.

## OVR-46

**At sign-in, the account's state is shown only after the correct password** (decided 10/12/2026).

- Context: the question was whether a Disabled account should also get the general "wrong email or password" message
  (MSG02) instead of "account not active" (MSG03).
- Decision: keep the current behaviour.
  - An unknown email, a wrong password, or an account that has no password yet all get MSG02.
  - Only after the correct password does a Disabled or deactivated account get MSG03.
- Why: only a person who already knows the password sees MSG03, so it reveals nothing to an attacker. Without it, the
  owner of a disabled account cannot find out why sign-in fails, because password recovery is silent for disabled
  accounts. The failed sign-in limit (OVR-33) stops guessing.
- Code: built (`AuthService.LoginAsync`, see `docs/sign-in.md`). Do not check the account state before the password.

## OVR-47

**The role is called "Parent"; "guardian record" is the contact record** (decided 10/12/2026).

- Context: the SRS mixed "Parent / Guardian" and "Parent" for the same role.
- Decision: documents call the role "Parent" (Phụ huynh). A parent may be a legal guardian. "Guardian record" (Người
  giám hộ) is the contact record of a parent or other guardian, and "Người giám hộ" stays one of the relationship types.
  Names that are about records do not change, for example "Link or Unlink Guardian to Student" (UC-11).
- Why: the actor list, the terms table and the app's role label already say "Parent".
- Code: none. UI texts do not change. Use "Parent" for the role in new code comments and documents.

## OVR-48

**Student profile: every role uses one shared detail view** (decided 10/12/2026).

- Context: the app shows every role the same component (`StudentDetailModal`). Office Staff and the School Board see it
  as a page (`/students/:id`); the Teacher and the Parent see it as a pop-up. The SRS screen layout showed the Office
  Staff student list for all roles.
- Decision: the SRS shows one layout of the shared detail view. Only Office Staff act on it: they edit the record and
  manage its guardians. The School Board, the Teacher and the Parent only read it.
- Why: it matches the app, and one picture is enough when the view is shared.
- Code: built. Keep one shared component; do not split it into separate role screens.

## OVR-49

**The requirements decide which actions are written to the audit log; a required entry the app does not write is a
code defect** (decided 10/12/2026).

- Context: about half the use cases mentioned the audit entry and half did not, while the app logged some actions the
  use cases did not mention.
- Decision:
  - An action is audit logged when a business rule asks for it (BR-11, BR-16, BR-31, BR-45, BR-49, BR-62, BR-69, BR-72,
    BR-76, BR-79, BR-80, BR-81, BR-82), or when it is a material administrative action (SRS 3.2.4). Examples are a
    staff decision on a request and a change to school records.
  - Each such use case now says so in its steps.
  - The requirements are not changed to match the app: when the app does not write a required entry, the code is
    fixed.
- Why: the audit log must be complete where the school needs it (who changed a student's or guardian's data, who
  decided a request), and testers need to know which actions leave a trace.
- Code: partly built. Every required entry is written today, except:
  - Class assignment and the class import do not record an age warning that Office Staff acknowledged (BR-79). Check
    first that the class assignment shows the warning at all.
  - Nothing in the app updates or archives a school year, so neither is logged. Check what "updates and archives" in
    UC-15 should mean.
  - Features still to build must write their entries: deleting a student created by mistake (OVR-30), Office Staff creating Parent accounts (OVR-25), and the Teacher removing
    a Parent's comment (OVR-42).
  - Unused audit actions of removed features can be deleted: `LunchRegistrationWaitlist`,
    `LunchRegistrationUpdateMealType`, `LunchMonthlyQuotaConfigure`, `LunchMonthlyQuotaClear`,
    `StudentMealProfileUpdate` and `BoardingIncidentCreate`.
  - Entries no rule asks for, such as sign-out, may stay.

## OVR-50

**An account has one role, and the role can change only before the account is first activated** (decided
10/12/2026).

- Context: BR-73 said a role may change only while the account "has no associated data", without saying what that
  means. The app's check (`AdminService.HasAssociatedOperationalDataAsync`) refuses the change once the account has
  been activated, or when a guardian record, a homeroom class, attendance records or a request refer to it. The role
  editor still lets the Administrator tick several roles.
- Decision:
  - An account has exactly one role.
  - The role can be changed only before the account is first activated and while no record refers to it.
  - After that, the System Administrator disables the account and creates a new one with the new role. The new
    account may use the same email address, because a Disabled account does not reserve its address (BR-64).
  - A person who needs two roles has two accounts (BR-47, BR-68).
- Why: every past record stays with the account and role that created it. The rule needs no long per-role list of
  "associated data", and it is what the app already checks.
- Code: built (11/12/2026).
  - The role editor in `UsersManagementPage.tsx` offers the roles as radio buttons, one choice.
  - `UpdateUserRolesAsync` accepts exactly one role ("Vui lòng chọn đúng một vai trò.", MSG01), as the create form
    already did; the separate "Parent with another role" check went, since one role covers it.
  - The database refuses a second role: a unique index on `UserRoles.UserId` (migration `OneRolePerAccount`). The
    table and its composite key stay, so every read of `User.UserRoles` is unchanged.
  - The migration never picks a role and never drops a database. While an account has several roles it stops the
    start with the list "email (roles)" and the two ways out, which the README explains ("If the start stops at
    OneRolePerAccount"): delete the extra rows from UserRoles with SQL, as the school decides, or drop a development
    database and let the next start seed it again.
  - `HasAssociatedOperationalDataAsync` stays as it is. The staff import and the seed give one role per account.

## OVR-51

**A whole-school notice goes to the five school roles, and never to the sender** (decided 10/12/2026).

- Context: the "whole school" choice in `NotificationService.BroadcastAsync` sends to every active account, including
  the System Administrator and the sender. The "one role" choice offers only the five school roles.
- Decision:
  - "The whole school" means the active accounts of Parents, Teachers, Office Staff, Service Staff and the School Board.
    The System Administrator is not a recipient.
  - The sender never receives their own notice, whichever recipients are chosen (whole school, role, grade or class).
- Why: the System Administrator runs the system, not the school (OVR-19). The sender already sees the notice in the
  sent list, and the "read n/m" count should count only the people the notice was for.
- Code: built (10/12/2026). "All" reaches the active accounts of the five school roles; a role notice cannot target
  the System Administrator; the sender is left out of every scope, and so out of the read count. The option now reads
  "Toàn trường (Phụ huynh và nhân sự nhà trường đang hoạt động)".

## OVR-52

**The student update import shows three warnings** (decided 10/12/2026; adds to OVR-39).

- Context: the update dialog (OVR-39) can change a guardian's phone and email. Parents also correct these themselves in
  their profile, and Office Staff correct records in the forms. An old file could silently undo those corrections.
- Decision: three warnings, each acknowledged before confirming and never a refusal.
  1. **Changed after the last import:** the student or the primary guardian record was changed in SAWP, by anything
     other than an import, after it was last imported. The warning names who changed it and when (MSG336: "Hồ sơ đã
     được {người sửa} sửa ngày {ngày}, sau lần nhập trước; tệp có thể là dữ liệu cũ."). It is read from the audit log.
  2. **Guardian name change:** the primary guardian's name changes (MSG337: "Đổi họ tên người giám hộ chỉ để sửa lỗi
     gõ; người giám hộ khác thì liên kết ở mục Người giám hộ."). A different person is linked, not renamed.
  3. **Age against the class:** a changed date of birth is checked against the grade of the student's class in the
     active school year, and in a Draft school year if any (MSG99, MSG324). A student without a class is checked
     against the general range of 6–10 years (MSG98, BR-79).
- Why: an old file must not undo a newer correction without anyone noticing. Fixing typos in bulk stays possible. The
  age rule is BR-79.
- Code: built. The update dialog has one tick box for the age warnings and one for warnings 1 and 2, and the audit
  entries record what was acknowledged. Warning 1 reads the audit log: an update import writes an entry for each record
  it changes, the new-students import lists the students and guardian records it created, and a Parent's own profile
  change is audited. A record imported before the new-students import listed them gets no warning 1 until an update
  import writes it.

## OVR-53

**Class import: Vietnamese sheet names, values checked as typed, and age warnings** (decided 10/12/2026).

- Context: the class import template uses English sheet names ("Classes", "Students"). The import changes values to
  upper case before checking them, so "3a" is stored as "3A". Its messages name no column, and it still uses the old
  age band as an error.
- Decision:
  - The sheets are "Lớp" and "Học sinh". Files with the old names are still read.
  - Values are checked as typed (BR-77). A class name in lower case is an error that shows the expected form; it is not
    corrected silently.
  - Every message names its column and value, so the result file highlights the cell.
  - A student whose age differs from the standard age of the class's grade gets a warning (MSG99 older, MSG324
    younger, BR-79), as do a class over capacity and a class without students. All are acknowledged before confirming.
  - The homeroom teacher code belongs to an enabled Teacher account, appears once on the sheet, and that Teacher is
    homeroom Teacher of no other class of the year (BR-16).
- Why: every UI text is Vietnamese, and the import rules are the same for all imports (BR-77).
- Code: built (15/12/2026). The sheet names are ASCII since OVR-73 ("Lop", "HocSinh"). `ClassImporter.cs` checks every
  value as typed, and adds each error with its column and value (`Messages` of the row DTOs). One tick box covers all
  warnings (`ClassImportRowsDto.WarningsAcknowledged`); a confirm with class warnings and no tick is refused. The
  column headers are still English (import-spec IMP-C12).

## OVR-54

**Staff import: the email rules, and no invented default values** (decided 10/12/2026).

- Context: the staff import refuses an email used by any account, Disabled ones included. It accepts an email that
  belongs to a guardian record without a word. When optional columns are empty, it fills in the English role name as
  the position, "Nhà trường" as the department, and a generated staff code. Its file limit is 10 MB, while the other
  imports allow 5 MB.
- Decision:
  - The email must be unique among enabled accounts only (BR-64).
  - An email that belongs to a guardian record gets a warning naming the guardian, who can then not receive a Parent
    account with that address (MSG338: "Email này đang là email của người giám hộ {họ tên}; người này sẽ không nhận
    được tài khoản phụ huynh với email này.", BR-68).
  - Empty optional columns (position, department, staff code) stay empty.
  - The file limit is 5 MB, as for the other imports.
- Why:
  - A Disabled account must not block re-creating a staff member (OVR-50).
  - A staff member who is also a parent needs a second email address, and the school should know before confirming.
  - SAWP should not invent data: an English word in a Vietnamese list, or a made-up code, looks real but is not.
- Code: built (10/12/2026). The import checks the email against enabled accounts only and warns with MSG338 when a
  guardian record uses it; empty optional columns stay empty (also in the account form and when a role change adds a
  staff profile); `StaffProfile.StaffCode`, `Position` and `Department` are nullable with a filtered unique index on
  the code (migration `StudentHistoryRestrictAndOptionalStaffFields`); the file limit is 5 MB. Values invented before
  are kept.
  - The account form follows the same rules (11/12/2026): it has the optional staff code, position and department
    fields, checked as in the import (unique code, column lengths, `StaffProfileRules`), and it refuses an email only
    when an enabled account uses it (MSG66 when "enable now" is ticked), so a Disabled account no longer blocks
    re-creating a staff member. Without a code field, a Teacher created in the form could never be named in the class
    import.
  - Import warnings (MSG338) are acknowledged before confirming (BR-77): a "Tôi đã đọc … dòng có cảnh báo" checkbox,
    and the server refuses a file with unacknowledged warnings (`WarningsAcknowledged`).
  - A new Teacher is not marked as a homeroom Teacher until a class is assigned (`IsHomeroomTeacher`).
  - Assigning a homeroom Teacher checks on the server that the profile belongs to an enabled Teacher account (BR-16),
    as the class import does.

## OVR-55

**The "other request" is a fourth type of parent request** (decided 10/12/2026).

- Context: BR-33 allowed three parent request types (leave, class transfer, school document) and required a formal
  scope decision for any other. The app has a fourth, "Loại đơn khác" (built 25/11/2026, commits `7d42b1a`,
  `e7e9b6f`), and the SRS already described it in UC-41 A1, UC-42, UC-43 A1, UC-39 A1 and UC-53.
- Decision: the Other Request (đơn khác / kiến nghị) is the fourth type: a free-text request or proposal from a Parent
  to the school about a linked child. It follows the school document request workflow (review, School Board when
  needed, a written answer to complete it). This decision is the scope decision BR-33 asks for. Any further type needs a
  new one.
- Why: it is already built and described, and it reuses the document workflow with no new screen, role or data.
  Parents need a private way to write to the school office about anything that is not a leave, a transfer or a document.
- Code: built; do not remove the tab. One fix: `RequestWorkflowEngine.SubmitOtherRequestAsync` passes the title and
  content through `NormalizeWhitespace`, which changes what the Parent typed. Check the lengths on the text as typed,
  with only leading and trailing spaces ignored, and store it unchanged. Do the same for the document request's
  purpose.

## OVR-56

**Class import: one mode, in which the file replaces the Draft school year's classes** (decided 10/12/2026; confirms
the all-or-nothing rule of OVR-13 for the class import).

- Context: importing into a Draft school year that already has classes offered two modes. Replace made the Draft
  exactly the file. Merge (preselected) applied only the differences and never removed anything.
- Decision:
  - There is one mode, today's Replace. The file replaces the Draft's classes and class assignments.
  - Before saving, the preview lists the differences: classes added or removed, students added, moved or left without
    a class, and homeroom teacher changes.
  - A class the file does not name is removed with its assignments. A student the file does not name loses their class
    in that school year. A class row without a teacher code leaves the class without a homeroom Teacher.
  - A class the file names that already exists keeps its capacity. Only classes that change go back to Not reviewed.
  - Each file must list every class and student of the year. Small corrections are made on Classes & Placement
    (UC-16, UC-18). A completely new start is done by discarding the Draft school year (UC-15 A2).
  - All or nothing is confirmed: if any row is refused, nothing is saved.
- Why: one rule that is easy to explain, with the file as the single source. The Draft is seen by no other role until
  it is activated (BR-72), so replacing it breaks nothing. Keeping same-named classes, instead of deleting and
  re-creating them, keeps the capacities and review marks that the file cannot carry.
- Code: built (15/12/2026). `ClassImportModes` and the mode radio buttons are removed; a re-import shows a panel that
  says the file replaces the Draft, above the list of differences.

## OVR-57

**Saving an unlocked attendance sheet is an exception to the past-day rules** (decided 10/12/2026; settles the open
conflict of OVR-32).

- Context: OVR-32 kept the team's unlock flow: Office Staff unlock the sheet of a past day and the homeroom Teacher
  saves it once. Two rules of the SRS did not fit that save. A change to a past day needs a reason for each record
  (BR-22, UC-23), and a past unexcused absence may become excused only when a contact note exists (OVR-20, BR-23).
  The app asks for neither when the Teacher saves an unlocked sheet.
- Decision:
  - The Teacher's single save of a sheet that Office Staff unlocked asks for no reason per record and is not bound by
    the contact-note condition.
  - The unlock, with its request or note, is the authorisation. The save writes the old and new values to the audit
    log.
  - An excused absence without an approved leave request still needs its remark of at least 5 characters (BR-23).
  - Office Staff corrections of single records (UC-23) keep their reason and the contact-note condition.
- Why: the unlock is itself a decision of Office Staff, taken for that one sheet, so asking again record by record adds
  nothing. The record-by-record checks belong to the corrections that Office Staff make without an unlock. This is how
  the app works.
- Code: built. No change.

## OVR-58

**Service Staff own the lunch cutoff, and Manage System Settings (former UC-59) is removed** (decided 10/12/2026).

- Context: two roles could set the lunch cutoff (the parents' deadline to register or cancel a meal). Service Staff
  set it in [Cấu hình ngày] on the kitchen page. The System Administrator also had a "Giờ chốt bán trú" tab in System
  Configuration, for one day or a range of up to 90 days (former UC-59). The Administrator runs no school operations
  (OVR-19), and the other parts of the former UC-59 already had owners.
- Decision:
  - Service Staff alone set a day's cutoff, for the selected day or for every school day of its week (UC-33). The
    default (08:15) stays a deployment setting.
  - The former UC-59 is removed. Its calendar tab is UC-20 (Office Staff), the cutoff is UC-33, and the deployment settings
    (password policy BR-03, attachment limits BR-50) have no screen: the deployment operator sets them.
  - The Administrator's System Configuration keeps the role permissions only (former UC-54).
  - MSG285 (cutoff saved for a date range) is retired.
- Why: one owner for the parents' daily deadline. The kitchen already opens and closes the lunch days, so it owns the
  deadline too. A use case with nothing of its own left would mislead readers.
- Code: built (10/12/2026). Service Staff's [Cấu hình ngày] (day or week) stays as it is. Removed: the "Giờ chốt bán
  trú" tab of `SystemConfigPage.tsx`, the endpoints `GET/PUT lunch-cutoff` and `PUT lunch-cutoff/range` of
  `AdminController` with `AdminService.UpsertLunchCutoffAsync`, `UpsertLunchCutoffRangeAsync` and
  `GetLunchServiceDaysAsync`, and the audit action `LunchServiceDayConfigureCutoff`. The calendar tab moved to Office
  Staff (OVR-19).

## OVR-59

**Parents are notified when a day's lunch cutoff moves earlier** (decided 10/12/2026; settles the open point of
OVR-58).

- Context: the cutoff is the deadline for parents to register for or cancel a meal (BR-28). When Service Staff moved a
  day's cutoff earlier, nobody was told, so a family that planned to cancel before the old time could miss the new
  one. A team member raised this and is building it.
- Decision:
  - When Service Staff move the cutoff of a day earlier, while that day's current cutoff has not passed yet, every
    Parent account that manages an active student receives an in-app notification with the day, the old time and the
    new time.
  - The message is MSG339. Title: "Giờ chốt đăng ký bán trú thay đổi". Content: "Hạn đăng ký và hủy suất ăn bán trú
    ngày {ngày} đổi từ {giờ cũ} thành {giờ mới}. Vui lòng đăng ký hoặc hủy suất ăn trước {giờ mới}."
  - A later cutoff gives parents more time and sends nothing.
- Why: moving the deadline earlier without notice could cost a family a meal or a cancellation it planned in time.
- Code: not built. `LunchService.UpsertServiceDaysAsync` sends no notification when the cutoff changes. When it is
  built, check the recipients and the text against UC-33 step 4.

## OVR-60

**Office Staff take no part in the leave review** (decided 10/12/2026).

- Context: the SRS listed Office Staff in the review of leave requests (UC-27, UC-28). In the app the homeroom Teacher
  decides and the School Board decides escalated requests; Office Staff have no review screen.
- Decision:
  - The homeroom Teacher decides routine leave requests (UC-27). The School Board decides escalated requests, those
    longer than the threshold of school days (UC-28).
  - Office Staff are not an actor of UC-27 or UC-28. They follow attendance on their own screens.
- Why: this is how the app works, and leave decisions belong to the people who know the child (the Teacher) and to the
  school's management (the School Board).
- Code: built. The branches of `LeaveRequestService` that treated the System Administrator like the School Board are
  removed (10/12/2026); the Administrator neither sees nor decides leave requests (OVR-19).

## OVR-61

**Accounts are linked to their guardian record or staff profile when they are created, and the manual link tool
(former UC-55) is removed** (decided 10/12/2026).

- Context: Parent accounts are created from their guardian record (UC-14), and staff accounts with their staff profile
  (UC-54, also by the staff import), so every account is linked when it is created. The app still has a manual tool:
  [Hồ sơ] in User Account Management opens "Liên kết hồ sơ thủ công", where the System Administrator can link a
  Parent account to any guardian record, move a staff profile to another account, or unlink a Parent account.
- Decision:
  - An account is linked to its guardian record or staff profile when it is created, and the link never changes.
  - A Parent account made for the wrong person is disabled and created again from the right guardian record (UC-14). A
    wrong email address is corrected by Office Staff (UC-12). A child missing from a parent's view is linked to that
    parent's guardian record (UC-11).
  - The former UC-55 is removed. The [Hồ sơ] window stays as a read-only view, because the account list does not show the linked
    record.
- Why: the tool is never needed. It would also let the System Administrator decide which children a Parent account
  sees, without the check against the enrolment forms that Office Staff make (OVR-25), and the Administrator runs no
  school operations (OVR-19).
- Code: built (10/12/2026). The [Hồ sơ] window ("Hồ sơ liên kết") only shows the linked guardian record or staff
  profile; `PUT users/{id}/profile-link`, `AdminService.UpdateUserProfileLinkAsync` and the audit action
  `UserProfileLinkUpdate` are removed. `GET users/{id}/profile-links` returns the account's own link only (no lists of
  other profiles to choose from).

## OVR-62

**Use case ids are never renumbered or reused** (decided 10/12/2026).

> Replaced by [OVR-69](#ovr-69) on 14/12/2026: the use cases now have new ids.

- Context: several use cases were removed (their ids before 14/12/2026: UC-18, UC-19, UC-55, UC-56, UC-57, UC-59, UC-60, UC-65, UC-68). Closing the
  gaps would change the number of most of the others.
- Decision:
  - Ids are permanent labels: a use case keeps its id, and a removed id is never given to anything else.
  - Each removed id keeps a row in the use case table of the SRS (1.3.3) with its former name and "Not used. Retired:
    …", as removed business rules and messages already do.
- Why: test cases (Reports 5.1 to 5.3), Jira issues, the design document, this page and code comments all cite the
  ids. Renumbering would silently break every one of those references.
- Code: none. Keep citing the ids as they are, and never reuse a removed id in a test name or a comment.

## OVR-63

**The old email address is told when the school changes an account's email** (decided 10/12/2026). When the new
address of an email change is confirmed and replaces the old one, SAWP emails the old address MSG340: the school changed
the sign-in email of the SAWP account at a given time, the holder now signs in with the new email, and should contact the
school if they did not ask for the change. It applies to Parent accounts changed by Office Staff (UC-12 A2) and to other
accounts changed by the System Administrator (UC-54 A2).

- Why: one person confirms the identity and makes the change, so a wrong or misused change would hand the account, and a
  Parent account's view of the children, to the holder of the new address without the real holder knowing. The notice
  is the one check that reaches the real holder; it costs one email and needs no second approver.
- The email has no link, so it cannot be used for phishing, and it does not show the new address, so a mistyped address
  is not disclosed. If it cannot be sent (the old mailbox is often the one that was lost), the change still stands.
- Code: built (10/12/2026). `AuthService.ConfirmEmailChangeAsync` calls `AccountLinkService.SendEmailChangedNoticeAsync`
  (template `EmailChangedNotice.html`, the time in school time) after the change is saved, and writes the audit entry
  `USER_EMAIL_CHANGE_NOTICE` with whether the email was sent.

## OVR-64

**Known limitation: no identity check when an emailed link is opened** (decided 10/12/2026). An activation link (UC-14,
BR-63) or an email-change confirmation link (BR-69) proves only that the person who opens it controls the mailbox; SAWP
does not ask that person for a detail from the school's enrolment form. If an email address is entered wrongly and
belongs to someone else, that person could set a password and see the student's data.

- Why it is accepted for this release: the check (an extra step on the activation and confirmation pages, a detail that
  families know, limits on wrong answers) cannot be specified, built and tested before the end of the project. The risk
  is reduced by Office Staff checking each email against the enrolment form before creating accounts (MSG325), by the
  notice to the old address on an email change (OVR-63) and by the audit log; a wrong account is disabled and created
  again from the right guardian record. The SRS lists it as a known limitation (section 4.3).
- Code: none in this release.

## OVR-65

**Unlinking a guardian who has a Parent account shows a warning** (decided 10/12/2026). In UC-11 A2 the confirmation
(MSG118) also shows MSG341 when the guardian has a Parent account: "Người giám hộ {họ tên người giám hộ} có tài khoản
phụ huynh. Sau khi gỡ liên kết, tài khoản này sẽ không còn xem được thông tin của học sinh {họ tên học sinh}." Office
Staff can still go on.

- Why: the account holder is a real parent who loses access to the student without being told. Unlinking first was
  also the way around BR-81's check when deleting a student created by mistake, which then leaves an account with no
  child. A warning keeps legitimate cases possible (a guardian who no longer looks after the child).
- To correct a student created twice: link the guardian to the right student first, then delete the wrong record.
- Code: built (10/12/2026). `StudentGuardiansSection` asks through the shared confirmation dialog (it used the
  browser's `window.confirm`), with MSG118 and, when the guardian has an account, MSG341.

## OVR-66

**A Teacher account has a staff code in a fixed format; the System Administrator can correct it** (decided
11/12/2026, revises OVR-54 for Teachers).

- Context: OVR-54 made the staff code optional. The class import (UC-21) names a homeroom Teacher only by staff code,
  and nothing let anyone add a code later. A Teacher created without one could only be assigned by hand, and every
  re-import of the class file cleared that assignment again. Staff codes had no format check.
- Decision:
  - A Teacher account needs a staff code: in the account form (UC-54 step 3), the staff import (A6), and when a role
    change makes an account a Teacher (A5). Otherwise MSG343: "Tài khoản Giáo viên cần có mã nhân viên." For the other
    staff roles the code stays optional, and SAWP never makes one up.
  - The code is checked as typed, like the student code: 3 to 30 characters, an upper-case letter A–Z first, then
    upper-case letters A–Z, digits, "-" or "_" (MSG342). It stays unique.
  - UC-54 A8: the System Administrator adds or corrects the staff code, position and department of a staff account
    ([Sửa hồ sơ nhân sự]), with the same checks; the audit entry `STAFF_PROFILE_UPDATE` holds the old and new values.
  - BR-83 states the rule. Known limitation (SRS 4.3): the student and staff code formats are fixed; a school cannot
    configure its own. Out of scope for this release because of the project schedule.
- Why: the class import needs a code for every Teacher, and a code the school gives is not invented data. The edit
  fixes typing mistakes and lets existing accounts get a code.
- Code: built (11/12/2026). `StaffCodeValidation` (format and the Teacher rule) is used by `AdminService` (account
  form, role change, new `UpdateStaffProfileAsync` behind `PUT api/admin/users/{id}/staff-profile`) and
  `StaffImporter`; the import template's help sheet states the rule. Frontend: `validateStaffCode`, the code field of
  the account form (required for a Teacher) and the [Sửa hồ sơ nhân sự] dialog on User Account Management. Codes stored
  before are not checked again until edited.

## OVR-67

**Guardian data that differs from the stored record with the same email is refused, in the forms and in the new-students
import** (decided 13/12/2026; adds to OVR-11, replaces the warning MSG111 of UC-10 A2).

- Context: guardian records are matched by email only. When the typed or imported data differed, the stored record was used
  and the difference was dropped: without a word in the forms, with a warning nobody had to acknowledge (and for the
  name only) in the import. A copied or mistyped email showed the child to another parent's account. Two parents may even
  have the same name.
- Decision: the email is on a guardian record, and a given value differs from the stored one: it is an error, never a
  warning. Another name: MSG347. Another phone number, address or (forms) occupation: MSG348. Both name the stored guardian.
  In the import the error refuses the whole file (OVR-13).
- No difference: letter case, outer spaces and the Unicode form of a letter; an empty phone cell or field; a value the
  record does not have yet, which is filled in; the relationship, which belongs to each child.
- Where: new student (UC-08), new guardian on the student page (UC-11), solving a duplicate student code, and the
  new-students import (UC-10). The template has one address column for the student and the guardian, so a child who lives
  at another address than the stored guardian is added in the form.
- Why: SAWP cannot tell a new value from an old one or from another person, and nobody reads many warnings in an import.
  Staff correct the cell, or the guardian record first. Correcting a wrong link takes several steps (set the student to
  Inactive, unlink, link the right guardian, activate again).
- Code: built (13/12/2026). `GuardianDifferences`, used by `StudentService.MatchGuardianAsync` and
  `StudentImporter.DifferencesFromStoredGuardian` (preview and confirm).

## OVR-68

**No role permissions: access is decided by the role of the account** (decided 14/12/2026). The use case "Manage Roles and
Permissions" (UC-54 in the numbering before 14/12/2026) is removed from the SRS.

- Context: the System Administrator could tick permissions per role on `/admin/config`. They were saved and audited, but nothing
  read them: the API checks fixed roles (`[Authorize(Roles = "…")]`) and so does the web client. Clearing a permission changed
  nothing for anybody.
- Decision: every account has one role (BR-73) and the role decides what it may do (BR-05). There are no permissions per role, no
  System Configuration page, and no tables for them.
- Why: a setting without effect misleads the administrator and the reviewers.
- Code: built (14/12/2026). Migration `RemoveRolePermissionsAndWaitingList` drops `Permissions` and `RolePermissions`; the page
  `/admin/config`, its menu entries and dashboard card, `GET api/admin/permissions` and `PUT api/admin/roles/{id}/permissions` are
  gone. Old audit entries `ROLE_PERMISSIONS_UPDATE` stay and the audit log page still names them.

## OVR-69

**Use cases are numbered UC-01 to UC-59 without gaps** (decided 14/12/2026; replaces OVR-62).

- Context: after the removals the ids ran to UC-69 with gaps and out of order, and the SRS kept "Not used" rows for the
  removed ones. Readers of Report 3 found that confusing.
- Decision: the ids follow the order of the SRS, section 2.1.1 = UC-01 to section 2.10.4 = UC-59. The removed use cases
  leave the use case table and get no new id. Names, texts, business rules (BR) and messages (MSG) do not change.
- Warning: most numbers now mean another use case (UC-53 was Manage User Accounts, now UC-54). Check an id against its
  name. The map of every old and new id, and a script that converts a file in one pass, are in
  [use-case-ids/](use-case-ids/README.md).
- Code: comments, region names, message contexts and this page are converted (15/12/2026). A removed use case is written
  as "former UC-xx" with its name. Kept as they were:
  - unit test method names such as `UC67_Create_…`, because Report 5.1 lists the tests by name;
  - change notes and migrations, which are records of their day.

## OVR-71

**No monthly meal quota and no waiting list for lunch** (decided 14/12/2026). Both were out of scope since the lunch changes of
November 2026; only their data structures were left.

- Context: the table `LunchMonthlyQuotas` had no screen and no code, and `LunchRegistrations.IsWaitlisted` was only ever written as
  false, but every lunch query still had to leave waiting rows out.
- Code: built (14/12/2026), in the same migration. Rows that still wait (written by an old version) are deleted first: they were
  never counted as meals and would otherwise become registrations.

## OVR-73

**The sheets of an import template have ASCII names** (decided 15/12/2026; revises the sheet names of OVR-53).

- Context: UC-21 step 1 of the SRS and OVR-53 name the class import sheets "Lớp" and "Học sinh". The other templates
  already use Vietnamese words in ASCII letters ("DanhSachHocSinh", "NhanSu", "HuongDan").
- Decision: the class import template has the sheets "Lop", "HocSinh" and "HuongDan", and the import reads only "Lop"
  and "HocSinh" (compared without letter case and accent marks). A file with other sheet names, such as the old
  "Classes" / "Students", is refused with MSG41 naming the missing sheet; the user starts again from the template. Column headers
  and the texts inside the sheets do not change.
- Why: a sheet name is data the import looks up, not text for a reader. ASCII names have one Unicode form only (a
  Vietnamese letter can be stored in two, NFC and NFD), and every program and keyboard can type them.
- Code: built (15/12/2026). `ClassImporter.ClassesSheet`, `StudentsSheet` and `InstructionsSheet`; the import dialog
  names the sheets from `CLASSES_SHEET` / `STUDENTS_SHEET`. The SRS text of UC-21 step 1 is changed in its next update.

## OVR-74

**A leave request takes effect when it is sent** (decided by the supervisor, 15/12/2026; replaces "at approval" in UC-26
to UC-28).

- Context: the meal was cancelled and the days marked Vắng có phép only when the homeroom Teacher or the School Board
  approved the request. A request still waiting at 08:15 left the meal in the kitchen's count, although the Parent had
  said the child stays at home.
- Decision:
  - When a Parent sends a leave request, each school day it covers is marked Vắng không phép for its session(s), and the
    meal of each day is cancelled before that day's cutoff unless [Vẫn giữ suất ăn bán trú] is ticked.
  - Approval turns those days into Vắng có phép. A rejection leaves them Vắng không phép, and the meal stays cancelled.
  - Cancelling or withdrawing the request before a day's cutoff undoes that day: the absence is removed and the meal
    restored. After the cutoff nothing changes.
  - The status is a default: on the day the homeroom Teacher can still change it to Có mặt.
  - The attendance sheet has a quick link from each student's leave badge to the request. Opening it keeps the statuses
    the Teacher has chosen but not saved, also when the page is left and opened again on the same phone.
- Why: the Parent's notice is the school's best information before the cutoff; the kitchen count must not wait for a
  review.
- Code: built (15/12/2026).
  - `LeaveRequestService` cancels the meals at submission and on an edit, and gives them back when a waiting request is
    cancelled or edited (before the cutoff).
  - The attendance sheet suggests the status from the request (`AttendanceService.SuggestedStatusForLeave`): the
    repository query now includes waiting and rejected requests. No record is written before the Teacher saves (BR-26).
  - The leave badge opens the request (`LeaveRequestQuickView`), and `useAttendanceSheet` keeps unsaved choices in the
    browser.
  - The SRS text changes in its next update.

## OVR-75

**One guardian record is never the Father (Bố) of one student and the Mother (Mẹ) of another** (18/12/2026; adds a
rule to BR-12, which lists the three relationship types).

- Context: a guardian record is one person, found by its email (BR-66). Each link to a student has its own relationship,
  so the same record could be "Bố" of An and "Mẹ" of Bình. At least one of the two is a mistake: a wrong cell in an
  import, the form's default "Bố" left unchanged, or two parents sharing one email.
- Decision:
  - A link is refused when the guardian record is already "Bố" of another student and the link says "Mẹ", or the
    other way round. "Người giám hộ" goes with either: a mother may be the legal guardian of a niece.
  - Checked in the student forms (new student, duplicate code, add or pick a guardian, change a relationship), the
    new-students import (against the stored links and between rows of the file) and the update import (against the
    relationships the guardian will have after the file, so a file that corrects every link at once is accepted).
  - The message is MSG349: it names the guardian, the other student (or its row) and both relationships, and says that
    two different people each need their own email.
- Why: the school contacts a family through these links; a record that is both Bố and Mẹ shows a wrong relationship to
  the teachers and may join two parents into one account.
- Code: built (18/12/2026). `GuardianRelationshipRule` (Services), used by `StudentService`, `StudentImporter` and
  `StudentImporter.Updates`. Unit tests `GuardianRelationshipRuleTests` and the OVR75 tests of the importer tests.
  The SRS text changes in its next update.
