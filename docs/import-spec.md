# Batch import – rules specification (draft)

Status: **draft for team review** (revised 06/12/2026). Owner: the batch import owner ([system-parts.md](system-parts.md),
part 7). Background and the planned workflow: [import-workflow-redesign.md](import-workflow-redesign.md). How the code
works today, layer by layer: [import-code-walkthrough.md](import-code-walkthrough.md). Every warning of each import, and what to do about it: [import-warnings.md](import-warnings.md). Guardian data that disagrees with a stored record or with other rows: [guardian-data-conflicts.md](guardian-data-conflicts.md).

Contents: [How to use](#how-to-use-this-document) · [Terms](#terms) · [1 General](#1-general-rules-every-import) ·
[2 File](#2-file-rules-every-import) · [3 Preview and result](#3-preview-review-confirm-and-result-every-import) ·
[4 Student import today](#4-student-import-today-uc-10) · [5 Age](#5-student-age-proposed) ·
[6 Split student import](#6-split-student-import-proposed) · [7 Guardian import](#7-guardian-import-proposed) ·
[8 Removing a student](#8-removing-a-student-created-by-mistake-proposed) · [9 Class import](#9-class-import-uc-21) ·
[10 Staff import](#10-staff-account-import) · [11 Messages](#11-new-messages-draft-texts) · [12 Audit](#12-audit-entries) ·
[Open decisions](#open-decisions) · [SRS changes](#srs-changes-needed) · [Findings](#findings-code-vs-rules) ·
[Tests](#tests) · [References](#references)

## How to use this document

**Rules first, then code.** Every import behaviour is a numbered rule here. A change to an import starts with a change
to a rule:

1. Add or change the rule in this file (status *Proposed*), with its source.
2. The team agrees on it (status *Agreed*); questions are listed in [Open decisions](#open-decisions). A rule that
   adds or changes a function also needs its SRS change ([SRS changes needed](#srs-changes-needed)) – it is a scope
   change, not a detail.
3. Only then implement it, with a unit test whose name carries the rule id (e.g. `Rule_IMP_S02_…`), and set the
   status to *Built*.

A rule that the code does not follow is a defect of the code, not a reason to change the rule. A rule that seems
wrong is raised with the team, never changed in passing. Rule ids are never reused: a dropped rule stays listed as
*Withdrawn* with the rule that replaces it.

**Status values:** *Built* – the code follows it and a test checks it · *Built, no test* · *Partly built* ·
*Not built* (agreed, not implemented) · *Proposed* (needs agreement) · *Open* (depends on an open decision) ·
*Withdrawn*.

**Sources:** SRS use cases and business rules (UC-09 Update Student Record, UC-10 Import Student Records, UC-54
Manage User Accounts, UC-21 Import Class Assignments, BR-xx), the decided overrides OVR-xx
([srs-overrides.md](srs-overrides.md)), the team decisions of 05–06/12/2026 (the redesign document's "Rules that
already apply"), and the Ministry of Education's school charter for the age rules ([References](#references)).

## Terms

- **Row:** one non-empty data row of a sheet; its number is the Excel row number (the header is row 1).
- **Sheet, Column, Row in the import texts:** every text of the imports, written by the server or the web client, names
  the parts of a file with the English words Sheet, Column and Row ("Column G", "Row 12", "15 rows", "Sheet Lop"),
  inside the Vietnamese sentence (decided 17–18/12/2026), so one screen uses one set of words. SRS messages (MSG…) keep
  their SRS text.
- **Value as typed:** the cell text with leading and trailing spaces removed, nothing else changed.
- **Message:** one finding about a row – severity (Error, Warning, Info), column, value as typed, SRS message id if
  any, text.
- **Outcome:** what happens to a row – Create, Reuse, Update, No change, Warning, Duplicate, Error.
- **Refused row:** a row with the outcome Error or Duplicate; it is not imported.
- **Mode:** what an import may do with existing records – *new only* or *update only* (section 6).
- **History of a student:** any record that refers to the student – a class assignment, attendance, leave request,
  lunch registration, administrative request, a Parent account linked through a guardian, or an account request.
- **Archive:** an `.xlsx` file is a zip archive. Renamed to `.zip` and opened, it shows the files it is made of.
- **Part:** one file inside the archive, e.g. `xl/workbook.xml`, `xl/sharedStrings.xml` (the text of the cells) or
  `xl/worksheets/sheet1.xml` (one file per sheet). Our templates have about 10–15 parts; a file saved by Excel has a few
  dozen at most. An archive made of thousands of tiny parts costs memory and time before any data is read, so an
  import refuses more than 1,000 parts (IMP-F11).
- **Unpacked size:** the total size of the parts once unpacked. Repeated text packs very well, so a small file can be
  large unpacked. An import refuses more than 30 MB (IMP-F11); a full 5,000-row template is about 10 MB.
- **Zip bomb:** an archive made so that a small file unpacks to a huge size (hundreds of megabytes or more) to exhaust
  the server's memory. The unpacked size is counted while unpacking, not taken from the sizes the archive states,
  because those can be false.
- **Overlong cell:** a cell with more than 250 characters (IMP-F11; 1,000 until 17/12/2026). Excel itself stops at 32,767 characters, but a
  file written by a script can hold far more. The longest template column holds 200 characters (the address).
- **Key (of a message):** a value of the file inside a message text, shown framed on screen. The server marks it where
  the message is written (`ImportText.Key`) and sends its place in the text (`keys`, start and length); the quote marks
  around it stay in the plain text (for the marked file and toasts) and are left out on screen.
- **Stored result of a formula:** a cell that holds a formula also keeps the result Excel calculated when the file was
  saved. The imports read that stored result and never calculate the formula; a file written without stored results
  reads such cells as empty (IMP-F11, user decision 17/12/2026).

## 1. General rules (every import)

| ID | Rule | Source | Status |
|---|---|---|---|
| IMP-G01 | Values are checked as typed: only leading and trailing spaces are removed. No value is changed so that it passes a check (no upper-casing codes, no re-capitalising names, no collapsing spaces, no mapping "nam" to "Nam"). The one exception: the name and address cells are read in the composed Unicode form (NFC), which does not change how they look (OVR-16); every other cell is read exactly as typed. | Team decision 05/12 | Built (student, staff); class: Not built – upper-cases class names and codes (see Findings) |
| IMP-G02 | Every failing check of a row is reported, not only the first. | Team decision 05/12 | Built (student, staff); class: Partly built |
| IMP-G03 | No row is left out silently: every row that is not imported is listed with its reason, in the preview and in the result. | Team decision 05/12; UC-10 step 3; UC-21 step 3 | Built |
| IMP-G04 | Every message names the column and the value as typed; a whole-row message has no column. | Design A | Partly built: the value is sent but not shown in the page (student, staff); class: Not built Since 17/12/2026 a message also says where its values are in its text (`keys`: start and length), set where the message is written (`ImportText.Key`); the web client shows them as keys without searching, and searches only in messages without keys (texts shared with the forms). |
| IMP-G05 | A message that matches an SRS message carries its id (e.g. MSG122) and uses its exact text. A new message gets an id in SRS section 4.2 before it is built (section 11). | SRS 4.2 | Partly built: MSG12, MSG114–MSG117 texts are sent under MSG41 / MSG49 or as free text |
| IMP-G06 | UI texts, column headers, sheet names and messages are Vietnamese. | Project rule | Built (student, staff); class: Not built (IMP-C12) |
| IMP-G07 | The preview writes nothing. Closing the dialog before confirming creates and changes nothing. | UC-10 A1 | Built |
| IMP-G08 | The confirm step checks every row again on the server, against the data as it is at that moment; the preview rows sent by the client are never trusted. A row whose result changed since the preview (e.g. someone created the same code meanwhile) is refused with its new reason. | Design C; security | Built (08/12: the student confirm checks every row sent, whatever its flags, and never takes the special-needs fields from the client) |
| IMP-G09 | An import is saved in one transaction: either everything it accepted is saved or nothing. | UC-21 step 5 | Built |
| IMP-G10 | Each confirmed import writes one audit entry (section 12). | BR-11; BR-72; UC-10 step 5 | Built |
| IMP-G11 | Only the owning role may run an import: Office Staff for students, guardians and classes; System Administrator for staff accounts. The server checks the role on every import endpoint. | BR-05 | Built, no test |
| IMP-G12 | No binary Excel file is stored in the repository; test files are generated from YAML. | Team decision 06/12 | Built |
| IMP-G13 | The same rule is checked by the same code in the import and in the form that edits the same field (e.g. the phone rule in the import and in the guardian form), so an import never accepts what a form refuses, or the reverse. | Consistency | Partly built |

## 2. File rules (every import)

| ID | Rule | Source | Status |
|---|---|---|---|
| IMP-F01 | Only `.xlsx` files are accepted; any other file is refused with MSG116 / MSG41. | UC-10 E1 | Partly built: MSG116 never used by the server; class and staff skip the file-content check |
| IMP-F02 | A file larger than 5 MB is refused with MSG41. | UC-10 E1 | Built (student, class); staff: see Findings |
| IMP-F03 | A file with no worksheet is refused with MSG114; a file with no data row with MSG115. | UC-10 E1 | Partly built: the texts are sent under MSG41 / MSG49 |
| IMP-F04 | The header row must be the template's. A missing, renamed or reordered column refuses the file with the reason (which column is missing or unexpected). Files made from an earlier template (e.g. with the guardian ID number or the username column) are not recognised: the same check refuses them by the columns that differ (decided 18/12/2026; the earlier template headers accepted for the student import are no longer accepted). | Team decision; OVR-11 | Built (student and staff 08/12: `ImportTemplateHeader`; the header matches the template text or the short column name, ignoring case; the "Kết quả" column of a downloaded file is allowed; class: its own check) |
| IMP-F05 | Row limits: 5,000 rows per sheet for students, guardians and classes, 1,000 rows for staff accounts. A larger file is refused as a whole with the limit in the message. | Code | Built, no test – the student import also counts blank rows; limits to confirm (D6) |
| IMP-F06 | Empty rows are ignored and not counted. | Code | Built |
| IMP-F07 | The template download has the columns in the order the import reads them, text-formatted cells for codes and phone numbers, required columns marked "(*)", and a help sheet listing every column's rule and accepted values. | UC-10 step 1; MSG105 | Partly built: the student template has no help sheet and no text date column; the staff help sheet lists only the roles; both templates carry sample rows |
| IMP-F08 | A column after the template's last column is ignored (e.g. "Kết quả" from the invalid-rows file). | Design B | Built (student, staff) |
| IMP-F09 | A file for one import uploaded to another (e.g. the guardian file in the student import) is refused by its header with the name of the import it belongs to. | IMP-F04 | Proposed |
| IMP-F10 | Each mode has its own template (section 6): the new-only template marks every required column "(*)"; the update-only template marks only the key column. | IMP-M01 | Proposed |
| IMP-F11 | A file made to exhaust the server's memory is refused as a whole: before loading, the archive may unpack to at most 30 MB (counted while unpacking, not taken from the sizes the archive states) and hold at most 1,000 parts; right after loading, no cell may hold more than 250 characters (1,000 until 17/12; the longest column holds 200), and the refusal names the cells without copying their text. A value over 100 characters is quoted shortened in the preview's messages (its start, "…", its end; `ImportEcho`), while the row keeps it whole for the marked file. A file over 5 MB gets the same reason in every import ("Chỉ hỗ trợ Excel file (.xlsx) không quá 5 MB."), from the web client before uploading and from the server. A formula is never calculated: the stored result is read, and a formula cell is not refused (user decision 17/12). | Security (17/12) | Built 17/12 (`ImportFileGuard`, class, student, staff) |

## 3. Preview, review, confirm and result (every import)

| ID | Rule | Source | Status |
|---|---|---|---|
| IMP-R01 | Each row has exactly one outcome. Priority when several apply: Error > Duplicate > Warning > Update > Reuse > Create > No change. | Design A | Built (student, staff) without Update / No change |
| IMP-R02 | The preview shows one counter per outcome; each counter filters the table. Every message of the shown rows is visible on the page, not only in a tooltip. | Design A | Built (student, staff). Since 17/12 the messages of every row are in grouped boxes under the counters (errors, warnings, notes), one group per sheet and column (OVR-53), as in the class import; the counters filter the table only |
| IMP-R03 | The confirm button states how many rows will be imported (MSG107 for students). | MSG107 | Built |
| IMP-R04 | When rows are refused, the user can download them as the import template with the values as typed (dates as dd/MM/yyyy, all cells text), a last "Kết quả" column listing every message, and each named cell highlighted (red for an error, yellow for a warning). Nothing is stored on the server. | Design B | Not offered since 17/12 (class, student, staff): every import is all or nothing (IMP-R09), so the refused rows alone, fixed and imported again, would leave the valid rows out (and a class import would replace the Draft with only those rows). Each import offers the whole file with its errors marked instead (IMP-R15) |
| IMP-R05 | The downloaded file can be fixed and imported again without changing its layout. | Design B | Built (student, staff; class 08/12 – its messages name no column, so no cell is highlighted) |
| IMP-R06 | The result lists the totals (MSG48 / MSG49 / MSG108) and every row that was not imported with its reason. | UC-10 step 5; UC-21 step 6 | Partly built: after confirming, the student dialog hides the reasons of rows refused in the preview on screen; they are in the result file (IMP-R14) |
| IMP-R07 | Import record: the result is kept after the dialog closes (who, when, file name, mode, counts, rows with outcomes and messages) and can be opened again by the role that ran it. | Redesign step 5; D3 | Open |
| IMP-R08 | Fix in the preview: the user edits a refused cell in the table and checks the row again. | Redesign option (b); D2 | Not planned (D2: fix the file and import it again) |
| IMP-R09 | **All or nothing** (every import, no way to turn it off): the import is saved only when no row is refused; otherwise nothing is saved, the preview lists every reason (new message N10), and the user fixes the file with that feedback (error list, check-result and refused-rows downloads) and imports the whole file again. There is no partial import. | Team decision 08/12 | **Built** 08/12 (student, staff, class: the confirm saves nothing when a row is refused; the dialogs disable confirming) |
| IMP-R10 | Every Warning is acknowledged before confirming: one tick box per kind of warning ("Tôi đã kiểm tra n cảnh báo về …"), listed above the confirm button. The confirm button stays disabled until all are ticked. The acknowledged warnings are written to the audit entry. | Team proposal 06/12 | Proposed (replaces the over-age confirmation) |
| IMP-R11 | Expected count: the user may type how many rows they expect to import; if the accepted rows differ, the preview shows a Warning with both numbers (N3). | Review aid | Proposed |
| IMP-R12 | Group totals the school can check against its own lists: per birth year and per gender (students, new only); per changed column (update only); per class and grade (class import). | Review aid | Proposed |
| IMP-R13 | Update rows show each changed field as the value in SAWP → the value in the file. Unchanged fields are not shown; a row with no change has the outcome No change and saves nothing. | Design A | Built 08/12 (update only: each change as 'old' → 'new', outcome Không đổi for an unchanged row) |
| IMP-R14 | After confirming, the user can download the result: every row of the file in the import template, with a "Kết quả" column saying what was done (imported, with the guardian record created or reused; or not imported, with every reason). Rows refused in the preview keep their preview messages. Nothing is stored (the stored import record is IMP-R07). | Team request 08/12; design B | Built 08/12 (student, staff, class) |
| IMP-R15 | Before confirming, the user can download the check result: every row of the file in the import template, with a "Kết quả" column holding its errors and warnings and what the import will do if confirmed now (imported, with the guardian record created or reused; not imported; over-age rows only with the exception confirmed). The refused-rows file (IMP-R04) stays for fixing and importing again. | Team request 08/12; design B | Changed 17/12 (class, student, staff): one download before confirming, "Tải Excel file đã đánh dấu lỗi", shown only when rows are refused: every row of the file, the "Kết quả" column holding only the errors (no note on what the import would do), each error cell marked; it is the file to fix and import again. The check-result file with every row's planned outcome is no longer offered |

## 4. Student import today (UC-10)

One file with the student and one guardian per row. Columns, in order: Mã học sinh, Họ và tên, Ngày sinh, Giới tính,
Họ tên phụ huynh, SĐT phụ huynh, Quan hệ, Email phụ huynh, Địa chỉ thường trú. All required except that SĐT and Email
need only one of the two (OVR-15, decides D4); the address is stored as the guardian's address too. Section 6
proposes to replace it with two imports; the column rules below carry over.

| ID | Rule | Source | Status |
|---|---|---|---|
| IMP-S01 | Mã học sinh is required, starts with "HS", 3–30 characters, only upper-case letters without accents, digits, "-" or "_". | BR-09; team rule | Built |
| IMP-S02 | Mã học sinh is unique in the file: the second and later rows with the same code are Duplicate, and the message names the first row. | BR-09 | Partly built: an earlier row counts only if it had no error, so a code repeated after a refused row is created; the message does not name the first row |
| IMP-S03 | A Mã học sinh already in the system is Duplicate; it never updates the existing student. | BR-09 | Built – replaced by IMP-M02 (new only refuses the row and, all or nothing, the file; existing students are changed only in update only). No duplicate resolution in the import |
| IMP-S04 | Họ và tên is required: at least 2 words (family and given name) of Vietnamese letters separated by single spaces, at most 100 characters; checked on the composed form (NFC); the error names a refused character. Apostrophes, hyphens, foreign letters and one-word names are out of scope. | Team rule; OVR-16 | Built 08/12 (OVR-16) |
| IMP-S05 | Ngày sinh is a date cell or text in dd/MM/yyyy; any other form (dd-MM-yyyy, words) is an error. Not in the future. | Team rule | Built, no test for date cells; also accepts d/M/yyyy |
| IMP-S06 | *Withdrawn* – age 5–15 with an over-age exception above 15. The band and the exception had no source. Replaced by section 5 (IMP-Y01…IMP-Y09). | – | Withdrawn (removed from the code 12/12) |
| IMP-S07 | Giới tính is exactly "Nam" or "Nữ". | Team rule | Built |
| IMP-S08 | Họ tên phụ huynh follows IMP-S04. | UC-10 step 2 | Built |
| IMP-S09 | Quan hệ is exactly "Bố", "Mẹ" or "Người giám hộ". | BR-12 | Built |
| IMP-S10 | SĐT phụ huynh, when given, is 10 digits starting with 0 (MSG122). If Excel stored the cell as a number, the message says that the leading zero was probably lost and how to fix the column. SĐT and Email may not both be empty (OVR-15). | UC-10 step 2; OVR-15 | Built 08/12 (phone or email) |
| IMP-S11 | Email phụ huynh, when given, is a valid email address (MSG123). Optional when SĐT is given (UC-10 A3, OVR-15); a guardian without email gets no account offer. | UC-10 A3; OVR-15 | Built 08/12 |
| IMP-S12 | Địa chỉ thường trú: required, at most 200 characters (the column length), no HTML. Stored on the student and as the guardian's address (OVR-15). | Team change 06/12; OVR-15 | Built 08/12 with **200** characters, the database column length (`StudentValidationHelper.ResidentialAreaMaxLength`), in the import and the student forms; 250 needs a column change (D4) |
| IMP-S13 | The import has no guardian ID number; guardian records are matched by email only, never by phone, name or user-account fields. | OVR-11; BR-66 | Built |
| IMP-S14 | Guardian matching per row: no record with the email → Create; one record → Reuse; the same email on more than one record → Error MSG112. Rows earlier in the same file count as records (siblings share one record). | OVR-11; UC-10 A2 | Built |
| IMP-S15 | The email is on a guardian record already in SAWP and Họ tên phụ huynh, SĐT phụ huynh or Địa chỉ thường trú differs from that record → Error (MSG347 for the name, MSG348 for the others), so the whole file is refused. Letter case and outer spaces are no difference; an empty phone cell says nothing; a value the record does not have is filled in; Quan hệ may differ. | OVR-67 | Built |
| IMP-S16 | The import creates student and guardian records only, never user accounts. Guardians with an email and no account are offered for Create Parent Accounts (UC-14) after the import. | OVR-04; OVR-25; BR-66; UC-10 A4 | Built; the offer skips the creation's own checks (e.g. an email of a staff account), so some offered guardians are refused there |
| IMP-S17 | Each imported student is linked to the row's guardian as the primary guardian. | BR-13; UC-10 step 5 | Built |
| IMP-S18 | The import places no student in a class; placement is UC-21. | BR-70 | Built |
| IMP-S19 | *Withdrawn* – students are not tied to a school year; the check only applies to a year id the dialog never sends. | – | Withdrawn |
| IMP-S20 | Name capitalisation: each word starts with a capital letter, the rest lower case; a row that breaks it is an error whose message gives the suggested form ("Nguyễn Văn An"). Never capitalised silently (IMP-G01). | OVR-17 (D7) | Built |
| IMP-S21 | Name capitalisation option ("Tự động chuẩn hóa viết hoa họ tên", off by default): when the user ticks it before choosing the file, SAWP re-cases every student and guardian name that breaks only the capital-letter rule, checks the file as usual and returns the **whole file** for review instead of a preview. Each re-cased cell is light blue (`#DBEAFE`, red wins when the cell still has an error) and its row's "Kết quả" says "from 'old' to 'new'". Names with another error are left as typed. Nothing is stored; the user reviews the file, fixes any other error and imports it again with the option off. This is the one case where SAWP writes a changed value, and only into a file the user reviews (IMP-G01 still holds for the import itself). `POST /api/students/import/normalize-names`. | OVR-17 option, user 08/12/2026 | Built |
| IMP-S22 | Rows with the same guardian email must give the same Họ tên phụ huynh, SĐT phụ huynh and Địa chỉ thường trú (the guardian's address); an empty cell says nothing, and Quan hệ may differ per student. Otherwise each of those rows is an Error naming the other row, so the whole file is refused (OVR-13). The preview of a file without refused rows says how many guardian records will be created and how many existing ones are reused. | User, 13/12/2026 | Built |

## 5. Student age (decided, built)

Proposal P6 of 06/12/2026, decided 08/12/2026 as OVR-23 (BR-79) and built 12/12/2026 (`Core/Common/StudentAgeRule.cs`).
Replaces IMP-S06 and IMP-C08 and the "over-age exception" (the former `AllowAgeException` flag and its confirmation).

**Basis.**

- *The law allows almost any age.* The Ministry's school charter (Circular 15/2026/TT-BGDĐT, in force from
  10/05/2026; before it Circular 28/2020/TT-BGDĐT) sets Grade 1 at **6 years, counted by year of birth**. It also
  allows:
  - Late entry to Grade 1, at most **3 years** late, for children with disabilities or delayed development, children
    in very disadvantaged areas, ethnic-minority children, orphans, children returning from abroad and children of
    foreigners working in Vietnam.
  - Later entry still, decided by the **chairman of the commune People's Committee** on the school's proposal
    (before 10/05/2026: the head of the district education office).
  - **Repeating** a grade, up to 3 times in primary school.
  - **Skipping** a grade within primary school, decided by the **principal** after an assessment.
  - The charter sets no maximum age for primary school.
- *SAWP does not decide enrolment.* SAWP does no admissions (BR-10): a student is recorded only after the school has
  enrolled them, with the documents behind any exception kept by the school. SAWP can neither check those documents
  nor refuse a pupil the school has already accepted.

So an age outside the standard is never an error. It is a Warning that asks Office Staff to confirm that the school
has the reason on file.

| ID | Rule | Source | Status |
|---|---|---|---|
| IMP-Y01 | A student's age for a school year is the school year's start year minus the year of birth. | Charter (age counted by year) | **Built** 12/12 |
| IMP-Y02 | The standard age of Grade *g* is *g* + 5 (Grade 1: 6, Grade 5: 10). | Charter | **Built** 12/12 |
| IMP-Y03 | The only age-related errors are a date of birth that is not a valid date in the required form, or in the future. No age refuses a row. | BR-10 | **Built** 12/12 |
| IMP-Y04 | Without a grade (student import, student forms): an age below 6 or above 10 – outside the standard ages of Grades 1–5 – is a Warning (N4) that names the age and the standard range. | Charter; BR-10 | **Built** 12/12 |
| IMP-Y05 | With a grade (class import, class assignment): an age above *g* + 5 is a Warning naming the gap in years and the possible reasons (late entry, commune decision, repeating) (N5). | Charter | **Built** 12/12 |
| IMP-Y06 | With a grade: an age below *g* + 5 is a Warning naming the gap and the only possible reason, skipping a grade by the principal's decision (N6). | Charter | **Built** 12/12 |
| IMP-Y07 | Age warnings are acknowledged like every warning (IMP-R10); the audit entry records each acknowledged row (student code, age, grade if any, gap). | IMP-R10; BR-11 | **Built** 12/12 |
| IMP-Y08 | SAWP does not record which exception applies and stores no exception documents (they stay with the school). | BR-10 | **Built** 12/12 (nothing is recorded; D11 still open) |
| IMP-Y09 | One shared function computes the age and the warning for the imports, the student forms (UC-08, UC-09) and the class assignment (UC-18); the frontend shows the same warning text. | IMP-G13 | **Built** 12/12 |

## 6. Split student import (modes agreed, split proposed)

Proposal P5 of 06/12/2026 (D5). **Team decision 08/12/2026:** every student import runs in one explicit mode, new only
or update only, and all or nothing (IMP-R09); the rules marked *Agreed* below are decided, the others are still
proposals. The split into two files is still proposed (D5). The single file of section 4 becomes two imports, each with
explicit modes:

1. **Student file** – the student data only: Mã học sinh, Họ và tên, Ngày sinh, Giới tính, Địa chỉ thường trú.
2. **Guardian file** (section 7) – Mã học sinh plus the guardian data, most of it optional, so that it can be sent
   again later to complete or correct the data.

Updates through an import are not in the SRS (UC-10 only creates): this section needs the SRS change listed in
[SRS changes needed](#srs-changes-needed).

| ID | Rule | Source | Status |
|---|---|---|---|
| IMP-M01 | The user picks the mode before uploading: **Chỉ thêm mới** (new only) or **Chỉ cập nhật** (update only), as two radio buttons with no default. There is no combined "add and update" mode and no Replace mode for student or guardian records. | Team proposal 06/12; BR-52 | **Built** 08/12 (student import; the split guardian file is not built) |
| IMP-M02 | New only: a student code already in SAWP refuses the row (Duplicate); the row never updates the student. | BR-09 | **Built** 08/12 (student import; the split guardian file is not built) |
| IMP-M03 | Update only: a student code not in SAWP refuses the row (N1); the row never creates a student. | Team proposal 06/12 | **Built** 08/12 (student import; the split guardian file is not built) |
| IMP-M04 | Update only: the student code is the key and never changes through an import. A wrong code is fixed by deleting a student without history (section 8) or by the duplicate resolution. | BR-09 | **Built** 08/12 (student import; the split guardian file is not built) |
| IMP-M05 | Update only: an empty cell means "no change", never "clear the field". Clearing a field is done in the form. | Team proposal 06/12 | **Built** 08/12 (student import; the split guardian file is not built) |
| IMP-M06 | A student missing from a file is never changed, deactivated or removed. | BR-52 | **Built** 08/12 (student import; the split guardian file is not built) |
| IMP-M07 | *Moved* to IMP-R09 (all or nothing, every import). | – | Withdrawn |
| IMP-M08 | *Moved* to IMP-R10 (acknowledge every warning). | – | Withdrawn |
| IMP-M09 | New only: a row with the same full name and date of birth as a student already in SAWP, or earlier in the file, is a Warning (N2), so the same child is not created twice under two codes. | BR-09 | Proposed |
| IMP-M10 | *Moved* to IMP-R11 (expected count). | – | Withdrawn |
| IMP-M11 | *Moved* to IMP-R12 (group totals). | – | Withdrawn |
| IMP-M12 | A student created without a guardian starts as **Draft** (a status the code already has) and becomes Active when a primary guardian is linked, by the guardian import or by hand; a Draft student cannot be placed in a class and is listed under "Học sinh chưa có người giám hộ chính". | BR-13 | Not needed – OVR-15 makes the guardian required, so no student is created without one |
| IMP-M13 | *Moved* to section 8 (IMP-D01…IMP-D06). | – | Withdrawn |
| IMP-M14 | *Moved* to IMP-D05 (undo an import). | – | Withdrawn |
| IMP-M15 | Update only: a row may change Họ và tên, Ngày sinh, Giới tính and Địa chỉ thường trú, each checked by the rules of section 4 and section 5. The status is never changed by an import. | UC-09 | **Built** 08/12 (student import; the split guardian file is not built) |
| IMP-M16 | Update only: changing Ngày sinh of a student with a class assignment re-checks the age against that class's grade (IMP-Y05, IMP-Y06). | Section 5 | **Built** |
| IMP-M17 | Update only: a row also changes the student's primary guardian (name, relationship, phone, email, address), with the refusals and warnings of OVR-39 and OVR-52. | OVR-39, OVR-52 | **Built** |

## 7. Guardian import (proposed)

Proposal P5 of 06/12/2026. Columns: **Mã học sinh (*)**, **Họ tên phụ huynh (*)**, **Quan hệ (*)**, Email, SĐT, Nghề
nghiệp, Địa chỉ, Người liên hệ chính (Có / Không). Same modes as section 6. The guardian record is shared by every
student it is linked to (siblings).

**Which record a row means:**

- A row **with an email**: the guardian record with that email (OVR-11).
- A row **without an email**:
  - *New only:* creates a new record.
  - *Update only:* the guardian linked to that student with the same Quan hệ and the same Họ tên (as typed, letter
    case ignored). If there is none, or more than one, the row is an Error.

**Contact history.** The audit log already keeps the old and new contact values of every guardian change
(`GuardianContactUpdate`), so it is the history the rules below read; no separate history table is needed unless an
import becomes slow (D12).

| ID | Rule | Source | Status |
|---|---|---|---|
| IMP-P01 | Mã học sinh must be a student in SAWP that is not archived (N1). | BR-10 | Proposed |
| IMP-P02 | Họ tên phụ huynh, Quan hệ, Email and SĐT follow IMP-S08, IMP-S09, IMP-S11 and IMP-S10 (SĐT or Email, OVR-15). Nghề nghiệp ≤ 100 characters; Địa chỉ required, ≤ 250 characters, no HTML. Người liên hệ chính is exactly "Có" or "Không"; empty means "Không" in new only and "no change" in update only. | UC-10; IMP-G13 | Proposed |
| IMP-P03 | Matching by email follows IMP-S13–IMP-S15 (email only; several records with one email → MSG112; another name → MSG347). | OVR-11; UC-10 A2 | Proposed |
| IMP-P04 | New only: a row whose student is already linked to the same guardian record is Duplicate. | BR-12 | Proposed |
| IMP-P05 | After the import each student has exactly one primary guardian (BR-13): if a student would end with none or with several, every row of that student is an Error naming the conflict. A student with no guardian yet and one row in the file gets that guardian as primary. A Draft student that gets a primary guardian becomes Active (IMP-M12). | BR-13 | Proposed |
| IMP-P06 | Two rows that change the same guardian record (e.g. siblings) to different values are both an Error naming each other's rows. Rows with the same values are accepted, and the preview notes the record is shared ("Dùng chung cho n học sinh"). | Consistency | Proposed |
| IMP-P07 | **Email of a guardian who has a Parent account is never changed by an import.** The row is an Error (N9); the school changes it after an identity check (BR-69). | BR-69 | Proposed |
| IMP-P08 | Update only: a row that changes a field changed in SAWP **after** the last import that set it (by a form, by Office Staff, or by the parent) is a Warning naming who changed it and when (N7): the file may be older than SAWP. | Team proposal 06/12; BR-11 audit log | Proposed |
| IMP-P09 | Update only: a value equal to an **earlier** value of that field in the history is a Warning naming when it was changed (N8): the import would bring back old data. | Team proposal 06/12 | Proposed |
| IMP-P10 | A row without an email in update only, or whose email matches no record, never changes another guardian's email: a different email means a different guardian. When the student already has a guardian with the same Quan hệ and Họ tên but another email, the row is a Warning ("có thể là cùng một người"). | OVR-11 | Proposed |
| IMP-P11 | The import never unlinks a guardian and never deletes a guardian record. | BR-52 | Proposed |
| IMP-P12 | Every changed guardian field is written to the audit log with the old and the new value, per record, as the form does (`GuardianContactUpdate`), plus the import's own entry (section 12). | BR-11 | Proposed |
| IMP-P13 | The import creates no user account. After it, guardians with an email and no account are offered for Create Parent Accounts (as IMP-S16). | OVR-04; BR-66; UC-10 A4 | Proposed |

## 8. Removing a student created by mistake (proposed)

Proposal P5 of 06/12/2026. Today a student record can never be removed: the only change is the status, and a wrong
student code stays reserved (BR-09). BR-52 forbids deleting records that history already refers to; it says nothing
against deleting a record nothing refers to yet. This is a new function (an alternative flow of UC-09).

| ID | Rule | Source | Status |
|---|---|---|---|
| IMP-D01 | Office Staff may delete a student only while the student has no history (see [Terms](#terms)). | BR-52 | Proposed |
| IMP-D02 | A student with history cannot be deleted; the message lists what refers to the student (N11) and offers the status change instead (UC-09 A1). | BR-52; UC-09 A1 | Proposed |
| IMP-D03 | Deleting asks for a reason (required, ≤ 250 characters) and a confirmation naming the student code and name. | BR-11 | Proposed |
| IMP-D04 | The delete writes an audit entry with the reason and every deleted value (the student, the guardian links); a guardian record left with no student and no account is deleted with it, and one still linked to another student or to an account is kept. | BR-11; BR-66 | Proposed |
| IMP-D05 | After an import, Office Staff can list the students that import created and delete, in one step, those that still have no history (the others are listed with their history). Needs the import record (IMP-R07). | IMP-D01; D3 | Proposed |
| IMP-D06 | The history check runs again inside the delete's transaction, so a record added meanwhile (e.g. attendance) stops the delete. | IMP-G08 | Proposed |

## 9. Class import (UC-21)

Two sheets: "Lop" (class name, grade, homeroom teacher code – optional) and "HocSinh" (student code, class name,
full name – optional, for cross-check only); ASCII names since OVR-73, and only these are read (compared without letter
case and accent marks). A file with other sheet names is refused with MSG41.
One mode since 15/12/2026 (OVR-56): the file replaces the Draft's classes and class assignments. This is safe because
it only works on a Draft school year, which nothing refers to yet (BR-72).

| ID | Rule | Source | Status |
|---|---|---|---|
| IMP-C01 | The school year is in Draft state; otherwise the import is refused. | UC-21; BR-72 | Built |
| IMP-C02 | A class name appears once on the classes sheet; the grade is one digit 1–5 as typed ("03" and "+3" are errors); the class name is the grade digit plus one upper-case letter (e.g. 3A; "3a" is an error that shows "3A"). | BR-15; OVR-53 | Built |
| IMP-C03 | A class already in the year keeps its grade; a row giving another grade is an error. | BR-15 | Built |
| IMP-C04 | A homeroom teacher code, when given, belongs to an enabled Teacher account, appears once on the sheet, and the teacher is homeroom teacher of no other class of the year after the import. | BR-16; UC-17 A2 | Built |
| IMP-C05 | A student code appears once on the students sheet; the student exists and is active. | BR-17; BR-10 | Built |
| IMP-C06 | The full name, when given, matches the student record ignoring letter case and extra spaces but not accents; it is never written to the record. | UC-21 step 1 | Built |
| IMP-C07 | A student's class is on the classes sheet, written as it is there. | UC-21 A2; OVR-56 | Built |
| IMP-C08 | *Withdrawn* – age band per grade as an error, over 15 as an over-age warning. Replaced by IMP-Y05 and IMP-Y06. | – | Withdrawn (removed from the code 12/12) |
| IMP-C09 | A class over its capacity, or with no student, is a Warning, not an error. Office Staff tick one box for all warnings of the file (these and the age warnings) before confirming; a confirm without it is refused. | UC-21 steps 2, 4; OVR-53 | Built |
| IMP-C10 | The file removes the classes and assignments it does not name, and a class row without a teacher code leaves the class without one. With any refused row nothing is imported (BR-77). There is no Merge mode. | UC-21 A2; OVR-56 | Built |
| IMP-C11 | The import changes no student's current class until the year is activated; new and changed classes are Not reviewed. | BR-72 | Built |
| IMP-C12 | Column headers and sheet names are Vietnamese, like the other templates; sheet names in ASCII letters ("Lop", "HocSinh", "HuongDan"). | IMP-G06; OVR-53; OVR-73 | Sheet names built; headers still English |
| IMP-C15 | Codes and names are checked as typed (only leading and trailing spaces removed): a student or teacher code in another letter case than the record is an error that shows the stored code. Every error names its column and value, so the result file marks the cell. | BR-77; OVR-53 | Built |
| IMP-C13 | The class import uses the shared result model (outcome and messages per row) and the invalid-rows download. | Design A, B | Proposed |
| IMP-C14 | A Draft student (IMP-M12) cannot be placed; the row is an Error naming the missing primary guardian. | BR-13 | Proposed |

## 10. Staff account import

The SRS has the staff import as UC-54 A6 (OVR-22); OVR-54 decided its email rules and that empty optional columns stay
empty. Every row follows the rules of the single account form of UC-54, which checks the same fields the same way.

Template columns: Họ và tên, Email, SĐT, Vai trò, Mã nhân viên, Chức vụ, Tổ / Bộ phận.

> **Note:** there is no username (OVR-09): the Tên đăng nhập column and IMP-A01 were removed (D9), and the email
> address is the only sign-in name. A file in the old layout (with a Tên đăng nhập column) is refused by the header
> check (IMP-F04), which names column A; earlier templates are not recognised and get no reason of their own (decided
> 18/12/2026). Do not add rules or checks that depend on a username.

| ID | Rule | Source | Status |
|---|---|---|---|
| IMP-A01 | *Withdrawn* (OVR-09, D9): there is no username column; a file that still has one is refused with the reason. | OVR-09 | Withdrawn (removed 08/12) |
| IMP-A02 | Họ và tên follows IMP-S04. Email is required, valid and unique among enabled accounts (a Disabled account does not reserve it) and in the file. SĐT is optional; when given it follows IMP-S10. | UC-54; BR-64 | Built (OVR-54); the account form follows the same email rule (11/12) |
| IMP-A03 | Vai trò is exactly one of the labels the app shows: "Giáo viên", "Giáo vụ / Văn phòng", "Nhân viên Bếp / Bán trú", "Ban Giám hiệu". Any other value is an error; there is no default role. | UC-54 | Built |
| IMP-A04 | Parent accounts are never imported (Office Staff create them from guardian records, UC-14); System Administrator accounts are created one at a time. | OVR-04; BR-66; BR-68 | Built |
| IMP-A05 | Mã nhân viên is required for Giáo viên and optional for the other roles; when given it is unique and has the fixed format of BR-83 (3–30 characters, an upper-case letter first, then upper-case letters, digits, "-" or "_"; MSG342; a Teacher without one: MSG343). Chức vụ (≤ 100) and Tổ / Bộ phận (≤ 100) are optional, without HTML. | UC-54; OVR-66 | Built (11/12) |
| IMP-A06 | Imported accounts are Disabled and send no email. With "Kích hoạt tài khoản ngay" ticked they are Pending Activation and each gets an activation link; a link that could not be sent is listed. Ticking it asks for the same confirmation naming the roles as enabling one account (MSG65). | OVR-07; BR-73; BR-63 | Built 08/12 (MSG65 confirmation names the roles; a failed link adds MSG59 to its row, unit-tested) |
| IMP-A07 | No password is ever read from or written to an import file. | BR-63 | Built |
| IMP-A08 | *Withdrawn* (team decision 08/12, IMP-R09): no row is ever left out, so there is no "leave the refused rows out" confirmation. | IMP-R09 | Withdrawn (removed 08/12) |
| IMP-A09 | The staff import is new only; it never changes an existing account (role changes need the confirmation of BR-73). | BR-73 | Built |
| IMP-A10 | An email that belongs to a guardian record is a Warning naming the guardian (MSG338); the row is still imported. The file is confirmed only after the "Tôi đã đọc … dòng có cảnh báo" box is ticked (IMP-R10); the server refuses a file with unacknowledged warnings. | OVR-54; BR-68; BR-77 | Built (11/12) |

## 11. New messages (draft texts)

Texts for the proposed rules, as the user would read them. Each needs an id in SRS section 4.2 before it is built
(IMP-G05); "N1"… are only working names in this document. Values in braces are filled in.

| Name | Severity | Draft text | Rules |
|---|---|---|---|
| N1 | Error | Không tìm thấy học sinh có mã {mã}. | IMP-M03, IMP-P01 |
| N2 | Warning | Có thể trùng với học sinh {mã} ({họ tên}, sinh {ngày sinh}) đã có trong hệ thống hoặc ở dòng {dòng}. | IMP-M09 |
| N3 | Warning | Số dòng hợp lệ ({n}) khác số học sinh dự kiến ({m}). | IMP-R11 |
| N4 | Warning | Học sinh {tuổi} tuổi, ngoài độ tuổi chuẩn của học sinh tiểu học (6–10 tuổi). Kiểm tra hồ sơ của trường trước khi nhập. | IMP-Y04 |
| N5 | Warning | Học sinh lớn hơn độ tuổi chuẩn của Khối {k} {n} tuổi. Kiểm tra hồ sơ của trường (vào lớp 1 muộn, quyết định của Chủ tịch UBND cấp xã hoặc lưu ban). | IMP-Y05 |
| N6 | Warning | Học sinh nhỏ hơn độ tuổi chuẩn của Khối {k} {n} tuổi; chỉ có thể do học vượt lớp theo quyết định của Hiệu trưởng. | IMP-Y06 |
| N7 | Warning | {Cột} trong hệ thống đã được {người sửa} sửa ngày {ngày}, sau lần nhập trước; tệp có thể là dữ liệu cũ. | IMP-P08 |
| N8 | Warning | {Cột} '{giá trị}' là giá trị cũ, đã được đổi ngày {ngày}. | IMP-P09 |
| N9 | Error | Không thể đổi email của phụ huynh đã có tài khoản bằng nhập tệp. Liên hệ để xác minh và đổi email trong hồ sơ. | IMP-P07 |
| N10 | Error (summary) | Excel file có {n} rows lỗi nên không có row nào được nhập. Sửa các row lỗi rồi nhập lại toàn bộ Excel file. | IMP-R09 |
| N11 | Error | Không thể xóa học sinh {mã}: đã có {dữ liệu liên quan}. Hãy chuyển trạng thái học sinh thay vì xóa. | IMP-D02 |

## 12. Audit entries

| Event | Audit action | Recorded | Status |
|---|---|---|---|
| Student import (today) | `StudentBulkImport` | Actor, time, counts | Built |
| Class import | `ClassImportAssignments` | Actor, time, mode, counts | Built |
| Staff import | `StaffBulkImport` | Actor, time, counts, enable now | Built |
| Student import, new only / update only | `StudentBulkImport` (new only), new `StudentBulkUpdate` (update only) | Actor, time, file name, mode, all-or-nothing on/off, counts per outcome, acknowledged warnings; per updated student the old and new values (as `StudentUpdate`) | Proposed |
| Guardian import | new `GuardianBulkImport` | As above; per changed guardian the old and new values (`GuardianContactUpdate`); per link created (`StudentGuardianLink`) | Proposed |
| Delete a student | new `StudentDelete` | Actor, time, reason, every deleted value | Proposed |

## Open decisions

| ID | Question | Rules waiting |
|---|---|---|
| D1 | **Decided 08/12:** updates through an import only in the explicit update-only mode (section 6), all or nothing. | IMP-M01…IMP-M16, IMP-R09 |
| D2 | **Decided 08/12:** fix the file with the feedback (error list and downloads) and import it again; no partial import. Editing in the preview (IMP-R08) is not planned. | IMP-R08, IMP-R09 |
| D3 | Keep import records? For how long, who may open them? | IMP-R07, IMP-D05 |
| D4 | *Decided 08/12 (OVR-15):* the guardian is required; name, relationship and address required, and a phone number or an email (at least one). | IMP-S10, IMP-S11, IMP-S12, IMP-P02 |
| D5 | *Proposed answer:* split into a student file and a guardian file (sections 6–7). | Sections 6, 7 |
| D6 | Row and size limits: keep 5,000 / 1,000 rows and 5 MB, or one limit for all imports? | IMP-F02, IMP-F05 |
| D7 | *Decided 08/12 (OVR-17):* each word starts with a capital letter; refused with the suggested form, which a form saves only when the user accepts it; never capitalised silently. | IMP-S20 |
| D8 | Keep the staff import (and add it to the SRS under UC-54), or remove it? | Section 10 |
| D9 | *Decided 08/12:* the SRS has no username (OVR-09, BR-01); the Tên đăng nhập column was dropped with OVR-09. | IMP-A01 |
| D10 | Add to the SRS: updates by import (UC-10) and deleting a student with no history (UC-09)? | Sections 6–8 |
| D11 | Age exceptions: record which exception applies (late entry, commune decision, repeating, skipping) on the student, or only acknowledge the warning (IMP-Y08)? | IMP-Y07, IMP-Y08 |
| D12 | Contact history: read the audit log (proposed), or keep a separate history table if the import becomes slow? | IMP-P08, IMP-P09 |

## SRS changes needed

What each group of proposed rules would change in the SRS, for the team to decide (D10):

| Rules | SRS change |
|---|---|
| Section 5 (age) | New business rule: the standard age of Grade *g* is *g* + 5 counted by year; an age outside it is a warning acknowledged by Office Staff, never a refusal (school charter; BR-10). Referenced by UC-08, UC-09, UC-10, UC-18, UC-21. |
| Section 6 (split, modes) | UC-10: the student file without guardian data, the two modes, all or nothing; Draft students until a primary guardian is linked (BR-13). |
| Section 7 (guardian import) | A new use case or a UC-10 alternative flow "Import guardians", with the stale-data and old-value warnings and the BR-69 limit. |
| Section 8 (delete) | UC-09: a new alternative flow "Delete a student created by mistake" (no history only), next to A1. |
| Section 3 (IMP-R09…R13) | UC-10, UC-21: preview counters, warning acknowledgement, all or nothing. |
| Section 10 (staff) | UC-54: an alternative flow "Import staff accounts", or remove the import (D8). |
| Section 11 | New messages N1…N11 in section 4.2. |

## Findings (code vs rules)

Differences between the code and the rules above, to fix after the team agrees:

- **Limits tested 17/12/2026** (unit tests `ImportLimitTests`; a separate API with a 2 GB memory cap). Each limit
  accepts its maximum and refuses one more: 30 MB unpacked, 1,000 parts, the cell length, and the rows (5,000
  students, 1,000 staff, 5,000 per class sheet). Two findings, both fixed the same day:
  - **The answer to the largest allowed file was 118 MB** (5,000 rows of 490-character cells). The preview sent every
    value back several times, and a browser would freeze on that. Now the cell limit is 250, and messages quote a long
    value shortened (`ImportEcho`), and the rows' older `errors` list is no longer sent (its texts are in the messages).
    The worst case is 27.4 MB before compression (0.68 MB on the wire), with the server under 400 MB of memory.
  - **An upload over 5 MB to the student or staff import** got the meaningless "Giá trị của trường 'Dữ liệu' không
    hợp lệ.", because `[RequestSizeLimit]` stopped it before the controller's own check. The requests now take up to
    6 MB, so each import's 5 MB check answers "Chỉ hỗ trợ Excel file (.xlsx) không quá 5 MB.". The web client says
    the same before uploading.
- **Age rule:** the code refuses ages under 5, accepts 5 without a warning (the standard is 6), refuses ages outside
  *g* + 4…*g* + 9 per grade, and has an over-15 exception with its own confirmation. None of it has a source; see
  section 5. A code comment in `StudentImporter.ValidateRowFields` calls the exception "BR-01 exception", but BR-01 is
  the sign-in rule.
- **Staff file size:** the staff preview accepts 10 MB; the other imports 5 MB (IMP-F02).
- **Duplicate message:** the student import's in-file duplicate message does not name the first row; the staff
  import's does (IMP-S02).
- **Class import:** English headers and sheet names, matched ignoring case and accents; messages without column or
  value; no invalid-rows download (IMP-C12, IMP-C13, IMP-G04).
- **Class import changes values:** it upper-cases class names, student codes and teacher codes before checking them, so
  "3a" is stored as "3A" (IMP-G01).
- **Fixed 08/12:** the student and staff imports read columns by position without checking the header row, so
  swapping "Họ và tên" and "Họ tên phụ huynh" imported children under their parents' names (IMP-F04); the address was
  validated to 250 characters but stored in a 200-character column, so one long address failed the whole confirm
  (IMP-S12); the student confirm wrote the special-needs fields from the client and skipped rows by the client's flags
  without a reason (IMP-G08); exception texts reached the user.
- The full list, with tests and a fix plan, is kept by the import owner.

## Tests

Every rule that becomes *Agreed* gets its tests before or with the code:

| Rules | Unit tests (`SAWP.UnitTests`) | Test data | Browser tests |
|---|---|---|---|
| G, F | One test per rule in the importer's test class | Generated files (`docs/CAPSTONE_TEST_DOCS/`) | Wrong file type, old template |
| R | `ImportResultWorkbook`, outcome priority, acknowledgement required | – | Counters and filters, invalid-rows download and re-import, all or nothing, acknowledgement boxes |
| S, M | `StudentImporterTests`, one `Rule_IMP_…` test per rule | `import_test_cases.yaml`: one case per rule, with the expected outcome and message | New only and update only, old → new display |
| Y | The shared age function: Grade 1–5 standard ages, older, younger, future date, ages counted by year across 31/12 | YAML cases per grade | Age warning text and acknowledgement |
| P | Guardian importer: email match, no-email match, primary guardian, siblings, BR-69 refusal, stale and old-value warnings from audit entries | YAML cases | Guardian update with a warning |
| D | Delete allowed / refused per kind of history, reason required, audit values, history check inside the transaction | – | Delete from the student detail and undo an import |
| C, A | `ClassImporterTests`, `StaffImporterTests` | – | Class and staff preview |

Test names carry the rule id, e.g. `Rule_IMP_S02_DuplicateInFile_NamesFirstRow`, so a rule can be traced to its tests
with a search.

## Code covered

| Section | Code | Unit tests |
|---|---|---|
| 1–3 | `Core/DTOs/Import/ImportResultDtos.cs`, `Services/Implementations/ImportResultWorkbook.cs`; frontend `components/import/ImportResultParts.tsx`, `utils/importResult.ts` | `StudentImporterTests` (`Rule_*`), `StaffImporterTests` |
| 4–6 | `StudentImporter.cs`, `GuardianMatcher.cs`, `Core/Common/StudentValidationHelper.cs`; `ExcelImportModal.tsx` | `StudentImporterTests`; `ImportTestCasesYaml_*` with `docs/CAPSTONE_TEST_DOCS/import_test_cases.yaml` |
| 7, 8 | Not built | – |
| 9 | `ClassImporter.cs`; `ImportClassAssignmentsModal.tsx` | `ClassImporterTests` |
| 10 | `StaffImporter.cs`; `components/admin/StaffImportModal.tsx` | `StaffImporterTests` |

## References

Age of primary school students (section 5):

- Circular 15/2026/TT-BGDĐT of 24/03/2026, school charter for primary, lower and upper secondary schools, in force
  from 10/05/2026 – text:
  <https://thuvienphapluat.vn/van-ban/Giao-duc/Thong-tu-15-2026-TT-BGDDT-Dieu-le-truong-tieu-hoc-truong-trung-hoc-co-so-700514.aspx>;
  summary of its age rules (Hải Phòng legal-education page, 29/04/2026):
  <https://pbgdpl.haiphong.gov.vn/Phap-luat-va-Cuoc-song/Quy-dinh-ve-tuoi-cua-hoc-sinh-pho-thong-185268.html>;
  notice of the Hà Nội education department:
  <https://hanoi.edu.vn/pho-bien-giao-duc-phap-luat/bo-giao-duc-va-dao-tao-ban-hanh-thong-tu-so-152026tt-bgddt-quy-dinh-dieu-le-tru/ctmb/1117/16894>.
- Circular 28/2020/TT-BGDĐT, the earlier primary school charter (Article 33, age of students), in force until the new
  charter: <https://thuvienphapluat.vn/van-ban/giao-duc/thong-tu-28-2020-tt-bgddt-ve-dieu-le-truong-tieu-hoc-282401.aspx>.
- To check before the SRS cites it: the article number of the age rule in the new charter (only a summary was read,
  not the circular itself).
