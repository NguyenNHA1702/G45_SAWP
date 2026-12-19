# Guardian data that does not match: how SAWP handles it

What SAWP does when the guardian data being entered (an Excel import or a form) disagrees with a guardian record that
already exists, or with other rows of the same file. Written 18/12/2026 from the code; the code and
[import-spec.md](import-spec.md) win when this page is out of date. Related: [import-warnings.md](import-warnings.md)
(the warnings of each import) and OVR-11, OVR-15 and OVR-67 in [srs-overrides.md](srs-overrides.md).

## 1. The one rule behind everything: a guardian is found by email only

A guardian record is matched by its **email address only** (OVR-11, IMP-S13), compared without letter case and outer
spaces (`GuardianMatcher.NormalizeEmail`). Never by phone, name, address or account.

- An email with no record → a new guardian record is created.
- An email with one record → that record is reused (the student is linked to it).
- An email on more than one record → error MSG112 ("Có nhiều hồ sơ người giám hộ trùng email; cần kiểm tra lại dữ
  liệu."): the data must be cleaned first.
- No email (phone only, allowed by OVR-15) → always a new record. A phone number never finds an existing record.

Why email only: an email belongs to one person and becomes the Parent account's sign-in (OVR-09). A phone number is
often shared (a family phone, a grandparent's phone), and names repeat.

## 2. Adding students: the new-students import and the forms

"Stored record" is a guardian record already in SAWP. "Row" is a row of the Excel file. "Forms" are the Office Staff
forms that add a student with a guardian or link a guardian to a student. MSG347 and MSG348 are errors, so in an import
the whole file is refused (all or nothing, OVR-13) until the file is fixed.

The cases are in the order the code checks them. The lookup comes first: `GuardianMatcher.Match` collects **every**
record with the email, and when there is more than one it stops with MSG112 before any field is compared (it never takes
the first record of several). Only with exactly one record are its name, phone and address compared (cases 3 to 6).

| # | Case | New-students import | Forms |
|---|---|---|---|
| 1 | Email of no stored record | A new guardian record is created | A new record |
| 2 | Email on **several** stored records | Error MSG112 ("Có nhiều hồ sơ người giám hộ trùng email; cần kiểm tra lại dữ liệu.") | Error MSG112 |
| 3 | Email of one stored record, same name, phone and address | Reused, student linked | Reused |
| 4 | Email of one stored record, **different name** | Error MSG347 ("Email này thuộc về hồ sơ người giám hộ "…". Nếu là cùng một người, hãy nhập đúng họ tên này…") | Error MSG347 |
| 5 | Email of one stored record, **different phone or address** | Error MSG348 (names the field and the stored value) | Error MSG348 |
| 6 | Email of one stored record, the row leaves the phone empty | No difference: an empty phone cell says nothing | – |
| 7 | Email of one stored record that has no phone yet, the row gives one | The phone is filled in | Filled in |
| 8 | Email of one stored record, **different relationship** (Bố / Mẹ / Người giám hộ) | Allowed: see the example below, except Bố and Mẹ (case 8a) | Allowed, except case 8a |
| 8a | The record is "Bố" of another student and this row says "Mẹ", or the other way round (OVR-75) | Error MSG349 in the Quan hệ column, naming the other student | Error MSG349 |
| 9 | **Two rows** with the same email but a different name, phone or address | Error on both rows: "… khác với row N" (`FindSiblingConflicts`) | – |
| 9a | **Two rows** with the same email, one "Bố" and the other "Mẹ" (OVR-75) | Error MSG349 on both rows, naming the other row | – |
| 10 | Guardian email that is a **staff account's** email | **Not checked** (open point 1); the record is created, and creating the Parent account refuses it later | Parent account creation refuses it (UC-14) |
| 11 | Same phone as a stored record, different (or no) email | A **new** record: phones are never matched | A new record |

Rows earlier in the same file count as stored records (IMP-S14): two siblings with the same guardian email share one
new record, and the preview shows the second as "Reused".

**Case 8 explained.** SAWP keeps a person and a person's role apart, in two tables:

- `Guardians` holds the person, once: name, phone, email, address.
- `StudentGuardians` holds one link per student and guardian, and the relationship is on the link: "Mẹ" for one
  student, "Người giám hộ" for another.

Example: Nguyễn Thị Lan (lan@gmail.com, 0912345678) is the mother of An and the aunt who looks after Bình.

| Row | Student | Guardian name | Phone | Email | Relationship | Result |
|---|---|---|---|---|---|---|
| 2 | An | Nguyễn Thị Lan | 0912345678 | lan@gmail.com | Mẹ | One guardian record for Lan; An linked as "Mẹ" |
| 3 | Bình | Nguyễn Thị Lan | 0912345678 | lan@gmail.com | Người giám hộ | Same record reused; Bình linked as "Người giám hộ" |

Both rows are accepted: one person, two links, two relationships. Lan gets one Parent account that sees both children.

What is refused is a row that describes the person differently. If row 3 wrote "Nguyễn Thị Lam" or phone 0987654321
with the same email, the two rows no longer describe one person, so the file is refused (case 9; against a stored record,
case 4 or 5). The relationship never takes part in this comparison, with one exception: one person cannot be both a
father and a mother (OVR-75). If row 3 said "Bố", the record would be "Mẹ" of An and "Bố" of Bình, so row 3 is refused
with MSG349 (HS2026001 is An's student code; a student stored in SAWP is named "Nguyễn Văn An (HS2026001)" instead):

> Người giám hộ "Nguyễn Thị Lan" được ghi là Mẹ của học sinh HS2026001 (row 2), nên không thể là Bố của học sinh này: một người
> không thể vừa là Bố vừa là Mẹ. Nếu đây là hai người khác nhau, mỗi người cần một email riêng.

"Người giám hộ" goes with "Bố" and with "Mẹ". The student forms start at "Bố", so a mother found by her email must be
given "Mẹ" or "Người giám hộ" there.

## 3. Changing students: the update import

Each row names its student by the student code, so the guardian is not looked up by email: the row changes the
**primary guardian record of that student**. A record shared by siblings is one record: a change made through one
sibling's row shows for every sibling, and it is saved and audited once.

| # | Case | Update import |
|---|---|---|
| 1 | A guardian cell is empty | No change (IMP-M05) |
| 2 | The row gives a new phone or address | Changed on the record; the name and phone are copied to the Parent account, if there is one (`GuardianAccountContact`) |
| 3 | The row gives a new guardian name | Changed, with warning MSG337 ("Đổi họ tên người giám hộ chỉ để sửa lỗi chính tả hoặc gõ nhầm; người giám hộ khác thì liên kết ở mục Người giám hộ."): a different person is linked in the student record, not renamed |
| 4 | The row gives a new email that is on no other guardian record and no staff account | Changed, when the guardian has no Parent account (BR-68) |
| 5 | The new email is on another guardian record or a staff account | Error (BR-68) |
| 6 | The guardian has a Parent account and the row changes the email | Error: the account's email changes only through its confirmation link (BR-69) |
| 7 | Two sibling rows (one shared record) give different values for the same field | Error on both rows: "… khác với row N (…) trong khi hai học sinh dùng chung hồ sơ phụ huynh: hãy ghi cùng một giá trị." (`CheckSiblingRows`). An empty cell says nothing |
| 8 | Two rows give the same new email to two different records | Error: "Row N đặt cùng email này cho một phụ huynh khác." |
| 9 | The record was changed in SAWP after the file was made | Warning MSG336 ("Hồ sơ đã được … sửa ngày …, sau lần nhập trước; tệp có thể là dữ liệu cũ.") |
| 10 | The row changes the relationship to "Mẹ" while the guardian stays "Bố" of another student, or the other way round (OVR-75) | Error MSG349. The other students' relationships are taken after the file: a file that changes every child of the guardian from "Bố" to "Mẹ" is accepted |

The guardian form of the student record follows the same rules as cases 2 to 6, and changing a relationship there
follows case 10.

## 4. The staff import

The staff import creates staff accounts only (never Parent accounts, never guardian records), so it checks a staff email
against guardian records in one way only.

| # | Case | Staff import |
|---|---|---|
| 1 | A staff email that is also on a guardian record | Warning MSG338: the account is created, and that guardian cannot get a Parent account with the same email (one email, one account) |
| 2 | A staff email that already has an account (staff or Parent) | Error "Email '…' đã có trong hệ thống.": one email, one account |
| 3 | Two rows of the file with the same email | Error on the later row: "Email '…' đã có ở row N của Excel file." |

## 5. A Parent changes their own profile

A Parent account keeps a copy of the name and phone of its guardian record (the roster and the Parent's profile page
read it). The two are kept in step both ways:

- **The Parent saves the profile** (`AuthService.UpdateProfileAsync`): the new name, phone, address and occupation are
  written to the guardian record in the same save, and the change is audited (BR-11). So the student's record, the
  roster and the attendance contact popup show the new phone at once.
- **The school changes the guardian record** (form or update import): `GuardianAccountContact.CopyToAccountAsync` copies
  the name and phone to the account in the same save, so the Parent's next profile save does not undo the school's
  correction.
- **The email** is never copied either way: it changes only through its confirmation link (BR-69).

- **Empty boxes** (18/12/2026): an emptied phone or occupation box clears it, on the account and on the guardian
  record. An emptied address box is refused ("Vui lòng nhập địa chỉ."), because a guardian record always has an address
  (OVR-15). A Parent can always be reached by the sign-in email, so the phone may be empty.

Not built (open point 4): the name a Parent types is not held to the MSG337 rule that the school's update import
follows.

## 6. What is checked where (code)

| Check | Where |
|---|---|
| Match by email, MSG112 | `GuardianMatcher`; used by `StudentImporter` (preview and confirm) and `StudentService` |
| MSG347 / MSG348 against the stored record | `GuardianDifferences.NameError` / `ValueError`, called by `StudentImporter.GuardianDifferencesOf` and by the forms (`StudentService`) |
| Rows that contradict each other (new import) | `StudentImporter.FindSiblingConflicts` |
| Rows that contradict each other (update import) | `StudentImporter.Updates.cs`, `CheckSiblingRows` and the email check around it |
| New email on another record or a staff account (update import, BR-68) | `StudentImporter.Updates.cs`, the BR-68 check |
| Account holder's email not changed by a file or a form (BR-69) | `StudentImporter.Updates.cs`; `StudentService` (guardian edit) |
| Staff email on a guardian record (MSG338) | `StaffImporter` |
| Bố of one student and Mẹ of another (MSG349, OVR-75) | `GuardianRelationshipRule`; used by `StudentService` (forms, link, relationship change), `StudentImporter` (stored links, `AddRelationshipContradiction`) and `StudentImporter.Updates.cs` (`CheckGuardianRelationships`) |

The preview runs every check, and the confirm step runs them all again on the current data (the preview sent back by
the browser is not trusted), so a record created by someone else between preview and confirm is still caught.

## 7. Open points (not built)

1. **New-students import and staff emails.** The new-students import does not refuse a guardian email that belongs to a
   staff account (section 2, case 10). The update import does (BR-68). The record is created and only the Parent account creation
   refuses it later.
2. **Phone-only guardians are never matched (section 2, case 11).** Two siblings imported with the same guardian phone and no email
   get two guardian records for one person. Merging them is manual (unlink and link in the student record). This
   follows OVR-11 (phones are shared); a warning "this phone is already on guardian record X" would help without
   matching.
3. **One guardian on an unusual number of rows.** A file where one guardian's data was copied next to 300 students is
   accepted: with an email, all 300 students are linked to one guardian record (section 2, cases 3 and 9 find nothing wrong); with
   only a phone, 300 separate records with the same phone are created (case 11). Nothing warns about it. A warning when
   one guardian email or phone appears on more rows than a family could have (e.g. more than 5) would catch such a copy
   mistake before it is saved.
4. **A Parent's own name change** (section 5) is not held to the rule the update import warns about with MSG337. SSAWP-154 is to
   decide whether Parents may still edit these details.
