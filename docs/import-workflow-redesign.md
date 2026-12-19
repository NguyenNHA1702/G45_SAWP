# Batch import workflow – planned redesign

Status: **first increment built** (06/12/2026): designs A–C below (per-row result model, export of the invalid rows,
staff import preview and confirm). **Decided 08/12/2026:** one explicit mode (new only or update only) and all or
nothing – no partial import (import spec IMP-R09, section 6); built the same day for the student, staff and class imports. The rest is planned and waits for the open questions. Every import rule, with its source and status, is in
[import-spec.md](import-spec.md) (draft): change a rule there first, then the code. How the imports work today, layer by layer:
[import-code-walkthrough.md](import-code-walkthrough.md). The batch imports have one owner in the team
([system-parts.md](system-parts.md), part 7). Needs a team decision on the open questions below before anyone
implements it.

> **For team members and AI coding agents:** the import code carries a comment pointing here. Do not refactor,
> "fix" or restyle the import workflow (parsing, validation messages, preview, confirm, the result shown to the user,
> the import DTOs and API endpoints) on your own initiative, and do not change it to make a test or a linter pass.
> Change it only for a task the team agreed on – this redesign, or a bug the team asked you to fix – and keep the
> rules in [Rules that already apply](#rules-that-already-apply). If a task seems to need a change here, stop and ask.

## Why

At the demo the supervisor changed a value in the import file and imported it. The row was refused, but the reason
was hidden in a tooltip, the counter was mislabelled, and the rest of the file imported normally – it looked as if
nothing was validated. Since then the student import lists every error of every row, but the workflow still has
gaps, and it is uneven across the three imports:

| Import | Who | Today |
|---|---|---|
| Students and guardians (UC-10) – `StudentImporter` | Office Staff | Preview lists every error per row; confirm skips the rows with errors and returns counts plus a list of skipped rows. Nothing is kept after the dialog closes. |
| Class placement (UC-21) – `ClassImporter` | Office Staff | Preview with a change summary (classes and students added, removed, moved), row errors and warnings; the file replaces the Draft (one mode, OVR-56) and no cell can be edited in the preview. Result: counts and errors. |
| Staff accounts – `StaffImporter` | System Administrator | *Before 06/12:* no preview, rows skipped **silently**, an unknown role became Teacher, the result was only a count. *Now (design C):* preview with every row's result, confirm, Disabled accounts. |

What users and reviewers cannot see today:

- **Per row, what will happen and why** – created, reused, changed, skipped, refused – in one consistent way.
- **Warnings** (imported, but worth checking) separated from **errors** (not imported).
- **Which cell** (column and value) causes an error, and how to fix it.
- **A record of the import** after the dialog closes: who imported which file when, and what happened to each row.
- **An easy way to fix and retry** refused rows without hunting through the Excel file by hand.

Two audiences need this: the school staff who run imports (they must trust that nothing was dropped or changed
silently), and the capstone review board (the teachers who assess the demo must be able to see, on screen, that
every rule is checked and every outcome is reported).

## Proposed workflow

One model for all three imports, so users learn it once.

**The flow as decided by the team on 08/12/2026 (built the same day):** one explicit mode (new only or update only)
and all or nothing – there is no partial import. Rules and their status: [import-spec.md](import-spec.md) (IMP-R09,
section 6).

| # | Who | Step |
|---|---|---|
| 1 | User | Picks the import and, for students, the mode: **Chỉ thêm mới** or **Chỉ cập nhật**. *(The separate guardian file is still a proposal.)* |
| 2 | User | Uploads the Excel file. |
| 3 | SAWP | Checks the header row against the template; a wrong layout refuses the file, and the user fixes it (back to 2). |
| 4 | SAWP | Checks every row as typed and against the data in SAWP for the mode; shows the preview with every row's result and every reason. |
| 5 | User | Reviews; may download the check result or the refused rows. **Any row refused** → fixes the file and uploads it again (back to 2); confirming is not possible. |
| 6 | User | Acknowledges the warnings *(today only the age warnings, OVR-23)* and confirms. |
| 7 | SAWP | Checks every row again. **Any row now refused** → saves nothing and lists every reason (back to 2). Otherwise saves every row in one transaction and writes the audit. |
| 8 | SAWP / user | Shows the result; the user may download the result file. |

1. **Upload → check.** The server reads the file as typed (only leading/trailing spaces trimmed) and checks every row.
   A file in the wrong layout is refused with the reason (as the student import does for the old CCCD template).
2. **Preview: one outcome per row.**

   | Outcome | Meaning | Imported? |
   |---|---|---|
   | Tạo mới (create) | New record | Yes |
   | Dùng hồ sơ có sẵn (reuse) | Links to an existing record (e.g. a guardian matched by email) | Yes |
   | Cập nhật (update) | Changes an existing record – only where the import allows updates (open question 1) | Yes |
   | Cảnh báo (warning) | Imported, but something should be checked (e.g. an age warning, guardian reused under a different name, missing optional data) | Yes, after the user confirms |
   | Lỗi (error) | A rule is broken | **No** |
   | Trùng (duplicate) | Same code in the file or already in the system | No, or handled by the duplicate resolution |

   - Counters per outcome at the top; a filter per outcome; every message of every row visible on the page
     (not only in a tooltip or a summary).
   - Each message names the **column** and the **value as typed**, the rule (with its SRS message id where one
     exists) and what to do, e.g. "Cột SĐT phụ huynh: '912345678' – Excel lưu dạng số nên mất số 0 ở đầu…".
3. **Fix and retry** (open question 2). Options:
   - (a) **Download the checked file**: the same workbook with a "Kết quả" column and the cells in error marked,
     to fix in Excel and upload again.
   - (b) **Correct in the preview**: edit the cell values in the table and check them again (no import has
     editable cells or an endpoint that checks sent rows again; the class import's `import/preview-rows` was removed
     on 15/12/2026, unused after OVR-56).
   - (c) **Keep refused rows**: save them as an open list to finish later.
4. **Confirm.** The user sees what will be imported, warned and left out, and confirms. The server checks every row
   again (the preview sent by the client is never trusted).
5. **Result report** – the same per-row outcomes after the import, plus totals. It is **stored** (open question 3)
   as an import record: who, when, file name, mode, counts and the rows with their outcomes and messages; the user
   can open it again later and download it. The audit log keeps a reference to it.

### Shared result model (sketch)

```text
ImportRowResult  { sheet, rowNumber, key (e.g. student code), outcome, messages[] }
ImportMessage    { severity (error | warning | info), column, value, code (e.g. MSG122), text }
ImportReport     { id, kind (students | classes | staff), fileName, importedBy, importedAt, mode,
                   counts per outcome, rows: ImportRowResult[] }
```

The three importers would map their existing checks onto this model; the frontend would show it with one shared
preview/report component instead of three different modals.

## Detailed design – first increment (06/12/2026, built)

Built by the import owner without waiting for the open questions below, because none of it depends on them:
**(A)** a per-row result model, **(B)** export of the invalid rows, **(C)** a preview and confirm step for the staff
import. The file split, update imports, required fields and name capitalisation stay open.

### (A) Per-row result model

One message shape for every import (`Core/DTOs/Import/ImportResultDtos.cs`):

```text
ImportMessageDto { Severity: Error | Warning | Info,
                   Column   (the template header the message is about, e.g. "SĐT phụ huynh"; empty for a whole-row message),
                   Value    (the cell value as typed),
                   Code     (SRS message id when one exists, e.g. MSG122),
                   Text     (what is wrong and how to fix it) }
```

Every preview row carries `Outcome` and `Messages`:

| Outcome | When (student import) | Imported? |
|---|---|---|
| `Create` | Valid; a new guardian record | Yes |
| `Reuse` | Valid; the guardian record with this email is reused | Yes |
| `Warning` | Valid, needs attention: an age warning (OVR-23, acknowledged with its tick box), guardian reused under another name | Yes (an age warning only after the acknowledgement) |
| `Duplicate` | The student code is already in the system or earlier in the file | No (duplicate resolution) |
| `Error` | At least one error message | No |

Priority when several apply: `Error` > `Duplicate` > `Warning` > `Reuse` > `Create`. The existing `Errors` /
`ErrorMessage` fields stay (the texts of the error messages) so older screens keep working.

UI: one counter per outcome at the top of the preview, each a filter; the list under the table shows each row's
messages as "Column: 'value' – text".

### (B) Export of the invalid rows

- Button **"Tải các dòng lỗi (.xlsx)"** in the preview when rows are refused.
- `POST /api/students/import/invalid-rows` and `POST /api/admin/staff/import/invalid-rows` take the refused preview
  rows and return a workbook: the import template's columns, the values as typed (dates as dd/MM/yyyy, every cell as
  text), a last column **"Kết quả"** with every message of the row, and each cell a message names highlighted.
- The user fixes the cells in Excel and imports the same file again; the "Kết quả" column is ignored when importing.
- The server only formats what it is sent; nothing is stored. The confirm step still checks every row again.
- One shared writer (`ImportResultWorkbook`) is used by every import.

### (C) Staff import: preview, confirm, no silent skips

Today: no preview, rows skipped without a reason, an unknown role silently becomes Teacher, activation links sent at
once. New flow, following the single-account rules of UC-54 and OVR-07:

| Step | API | What happens |
|---|---|---|
| Template | `GET /api/admin/staff/import/template` | 7 columns: Họ và tên, Email, SĐT, Vai trò, Mã nhân viên, Chức vụ, Tổ / Bộ phận |
| Preview | `POST /api/admin/staff/import/preview` | Reads only; every row checked; outcome `Create` or `Error` / `Duplicate` with messages |
| Confirm | `POST /api/admin/staff/import/confirm` `{ rows, enableNow }` | Rows checked again; accounts created **Disabled** (OVR-07), or Pending Activation with an activation link when "Kích hoạt tài khoản ngay" is ticked; one audit entry for the import; result per row |
| Invalid rows | `POST /api/admin/staff/import/invalid-rows` | As (B) |

> **Note:** there is no username (OVR-09 in [srs-overrides.md](srs-overrides.md)); the Tên đăng nhập column was
> removed (import-spec D9), and a file that still has it is refused with its own reason.

Row rules: full name and email required, checked as typed (same rules as the account form); phone
optional; email unique in the system and in the file; **role exactly one of the labels the app shows** –
"Giáo viên", "Giáo vụ / Văn phòng", "Nhân viên Bếp / Bán trú", "Ban Giám hiệu"; Parent accounts are created only by
Office Staff from guardian records (UC-14, OVR-25) and System Administrator accounts are created one by one, so neither is accepted; staff
code, position and department optional (≤ 50 / 100 / 100 characters, no HTML), staff code unique.

The old `POST /api/admin/staff/import` is removed with its silent path.

### Tests

- Unit: the outcome and messages of each student row; the invalid-row workbook (columns, values as typed, "Kết quả",
  highlighted cells); every staff row rule, no silent skip, Disabled accounts, links only with "enable now".
- Browser (Playwright): the outcome counters and filters, the download of invalid rows, the staff preview and confirm.

## Rules that already apply

These are decided and must be kept by any change (team decisions, 05–06/12/2026):

- **Values are checked as typed.** Only leading/trailing spaces are removed. Never change a value so that it passes
  (no upper-casing codes, no re-capitalising names, no collapsing spaces, no mapping "nam" to "Nam").
  Name capitalisation may become an exception – see [Name capitalisation](#name-capitalisation-pending-decision);
  until it is decided, this rule applies.
- **Every validation error is reported** in the page – all failing checks of a row, not only the first.
- **No row is dropped silently.** A row that is not imported is listed with its reason.
- **The student import has no guardian ID number** (OVR-11, [guardian-id-number-removal.md](guardian-id-number-removal.md));
  guardian records are matched by email only.
- **No binary Excel files in the repository**: test files are generated from YAML
  (`docs/CAPSTONE_TEST_DOCS/import_test_cases.yaml`, see README section 6).

## Open questions for the team

1. **Updates through import:** may an import update existing records (e.g. a guardian's phone), or only create?
   Today a duplicate student code goes to the duplicate resolution screen.
2. **Fix and retry:** option (a), (b) or (c) above – or (a) plus (b).
3. **Import history:** keep import reports? For how long, and who may open them (the importing role only, or also
   the School Board)?
4. **Required fields:** *decided 08/12 (OVR-15):* the guardian is required, with name, relationship, address and a
   phone number or an email (at least one).
5. **Scope for the capstone:** all three imports, or the student import first with the others following the model
   later?
6. **Name capitalisation:** keep the automatic capitalisation of names, and how to show it – see the next section.

## Name capitalisation (pending decision)

Raised 06/12/2026 after the tester's checklist ("Tự động viết hoa sau khi import nếu trong file không viết hoa"): the
team is considering keeping the automatic capitalisation of student and guardian names, e.g. "nguyễn văn an" →
"Nguyễn Văn An". Not decided; nothing below is built.

**Today:**

- The team's earlier import (before the input-as-typed change) capitalised names silently with `CapitalizeWords` in the
  preview and again at confirm. The preview showed only the changed value: nothing told the user the file said
  something else, and no row was marked as changed. The create-student form also upper-cased the student code while
  typing, without an explanation.
- The current branch does not capitalise at all: values are stored as typed (only leading/trailing spaces trimmed),
  and nothing is reported because nothing is changed.

**Requirement if it is kept:** a value is never changed silently. The user sees every automatic change before
confirming, and the change is recorded.

**Options:**

1. **Automatic, shown per row** (recommended if capitalisation is kept):
   - In the preview, each changed name gets an information message with the value as typed and the value that will be
     stored, e.g. *Họ tên học sinh: 'nguyễn văn an' → 'Nguyễn Văn An' (tự động viết hoa)*.
   - These rows are counted under their own outcome, e.g. "Đã chỉnh sửa" (changed), with a filter, next to
     valid / warning / error.
   - The result report keeps the value as typed and the stored value of every changed row.
   - The forms apply the same rule and show it before saving, e.g. "Sẽ lưu là: Nguyễn Văn An" under the name field.
2. **On request:** nothing changes automatically; the preview marks names that are not capitalised and offers a
   **"Viết hoa tên"** button. The user clicks it, sees the new values in the table, and then confirms.

**Limits for either option:**

- Only names, and only the letter case of each word. Spacing, letters, digits and every other field (codes, phone
  numbers, emails, dates, gender, relationship) are still checked as typed; a malformed value is an error, never
  "fixed" (so the demo case – an edited value that looked accepted – cannot come back).
- Repeated spaces inside a name stay an error, not collapsed.
- The capitalisation rule is one shared function used by the import, the forms and the frontend preview, with unit
  tests for Vietnamese letters (e.g. "đỗ thị ánh" → "Đỗ Thị Ánh") and for names already capitalised (unchanged, no
  message).

**To update when decided:**

- The rule in [Rules that already apply](#rules-that-already-apply) (allow letter case of names, always shown).
- `StudentImporter` (preview and confirm), `StudentService` (create student, guardian forms), `ExcelImportModal`,
  `CreateStudentModal`, `StudentGuardiansSection`, and the shared validation helpers.
- Tests: the name tests in `StudentImporterTests` and `StudentServiceTests` that expect names stored as typed, and
  the lower-case names of `test_import_hop_le` in `docs/CAPSTONE_TEST_DOCS/import_test_cases.yaml` (they would then
  expect a "changed" message).

## Code covered by this document

Each of these files carries a comment that points here.

- Backend: `Services/Implementations/StudentImporter.cs`, `ClassImporter.cs`, `StaffImporter.cs`; their interfaces
  in `Services/Interfaces/`; import DTOs in `Core/DTOs/Students/StudentDtos.cs` and `Core/DTOs/Classes/ClassImportDtos.cs`;
  import endpoints in `API/Controllers/StudentsController.cs`, `ClassesController.cs`, `AdminController.cs`.
- Frontend: `components/students/ExcelImportModal.tsx`, `components/classes/ImportClassAssignmentsModal.tsx`, the staff
  import in `pages/AdminPortal/UsersManagementPage.tsx`; import calls in `services/implementations/studentApi.ts`,
  `classApi.ts`, `adminApi.ts`; import types in `types/student.types.ts`, `types/classImport.types.ts`.
- Test data: `docs/CAPSTONE_TEST_DOCS/` (YAML source, generator) and `StudentImporterTests.ImportTestCasesYaml_*`.
