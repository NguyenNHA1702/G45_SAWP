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
| [OVR-04](#ovr-04) | Parent accounts from guardian records through account requests; staff accounts are never Parent accounts | 22/11/2026 | Built (matching revised by OVR-11) |
| [OVR-05](#ovr-05) | Only the school changes an email address | 22/11/2026 | Built |
| [OVR-06](#ovr-06) | Class setup by file import into a Draft school year | 26/11/2026 | Built |
| [OVR-07](#ovr-07) | Accounts are Disabled until the System Administrator enables them | 26/11/2026 | Partly built |
| [OVR-08](#ovr-08) | Email address unique among enabled accounts only | 26/11/2026 | Built |
| [OVR-09](#ovr-09) | Sign in with the email address, no username | 26/11/2026 | Partly built |
| [OVR-10](#ovr-10) | Contact note instead of the absence notice | 28/11/2026 | Built |
| [OVR-11](#ovr-11) | No guardian ID number; guardian records matched by email only | 06/12/2026 | Built |

---

## OVR-01

**Never notify a parent of an absence automatically.** Recording or correcting attendance creates no notification
to the Parent / Guardian. The original version let Office Staff send one in-app absence notice per unexcused absence
after checking it.

- Why: a Teacher can misclick when taking attendance; a wrong "absent" alert must not reach the family.
- **Revised by OVR-10:** the Office Staff absence notice was removed; the rule "never notify automatically" stays.

## OVR-02

**No parent link request – the school links every guardian.** Parents cannot request to be linked to a child. Office
Staff link guardian records to students (UC-10); a Parent account is linked to its guardian record by the school.
A Parent with no linked child is told to contact the school office.

- Why: the school enrolls the child and records the family, so the parent has nothing to do; a request path let
  guessed student codes or wrong details reach another family's child (SSAWP-116).
- Code: the link-request screens, endpoints and the `GuardianLinkDetails` table were removed
  (migration `DropGuardianLinkDetails`).

## OVR-03

**Password recovery and account activation by emailed link.** Every account starts in Pending Activation with no
usable password and becomes Active when its holder sets a password through a single-use, time-limited link sent to
the account's email. Users other than the System Administrator recover a forgotten password the same way (UC-66).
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
- Office Staff send an account request for guardians with an email and no account (UC-67); the System Administrator
  approves or rejects each row with a reason (UC-68); an approved account is created already linked to its guardian
  record and is activated by email (OVR-03).
- A staff account (any role other than Parent) is never a Parent account; a staff member who is also a guardian gets
  a separate Parent account with another email (BR-68).
- Why: Office Staff own the facts (who the guardian is, which child, the enrolment email) and the
  System Administrator owns access; linking never relies on a phone number or email the user can change (SSAWP-120).
- **Revised by OVR-11:** an existing guardian record is reused only on an exact guardian-record email match (the ID
  card number key is gone).

## OVR-05

**Only the school changes an email address.** Users cannot change the email of their own account. Office Staff
change it for a Parent account (UC-11), the System Administrator for any other account (UC-53), after confirming the
person's identity outside SAWP. The new address replaces the old one only when the confirmation link sent to it is
opened (no sign-in needed); until then the account keeps working. The change is audit logged (BR-69).

- Why: with OVR-03 the verified email carries activation and recovery; a self-service change would weaken it.
- Code: `EmailChangeRequest`, Confirm Email Change page.

## OVR-06

**Class setup by file import into a Draft school year; no automatic placement.** Placement is decided by the school
outside SAWP (BR-70); each year's classes are independent, with no automatic promotion (BR-71). A new school year
starts as a Draft; classes and class assignments are imported from a school-provided file (UC-69, with Replace or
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

- Code: partly built – sign-in accepts the email address, but the `Username` column and username lookups still exist.

## OVR-10

**Contact note instead of the absence notice** (revises OVR-01). SAWP never notifies a Parent / Guardian of an
absence. The homeroom Teacher contacts the family outside SAWP (phone, Zalo, in person) and records a **contact note**
on the unexcused absence: when, channel, outcome (reached / not reached) and a short note (UC-23 A1, BR-62).

- Office Staff see the unexcused absences of a date range that have no contact note, follow them up and may record a
  note themselves (UC-23 A2). There is no deadline.
- A saved note is never edited or deleted; a later contact is a new note. A wrong note is marked superseded by its
  author or by Office Staff, with a reason of 5–500 characters (MSG319); it stays visible as superseded.
- Notes are visible to school staff with access to the class, never to Parents.
- Editing an attendance record (UC-22) is for Office Staff only: the Teacher asks through a re-attendance request,
  and the System Administrator is not an actor.
- Why: the homeroom Teacher is the one who contacts the family first; an Office Staff notice repeated what parents
  already see in View Child Attendance (UC-24).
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
