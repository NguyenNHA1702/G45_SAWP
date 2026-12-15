# The update-students import changes the primary guardian (OVR-39, OVR-52)

- **Written:** 12/12/2026, 23:25 UTC.
- **Branch:** `feature/update-import-guardian`, started from `main` after PR #94, then moved onto `main` after PR #95. Built and tested; not committed or
  merged when this note was written.
- **Decisions:** OVR-39 and OVR-52 in [srs-overrides.md](../srs-overrides.md): UC-09 A6; BR-13, BR-68, BR-69, BR-77,
  BR-79; MSG99, MSG324 and the new MSG336, MSG337. Rules: [import-spec.md](../import-spec.md) section 6 (IMP-M16,
  IMP-M17).
- This note describes the app on that day. Where it disagrees with the code or with `srs-overrides.md`, they win.

## In short

The update mode of the student import now also changes the student's primary guardian from the same row. It refuses
changes that would break an account or a shared record, and asks Office Staff to acknowledge a warning before an older
file overwrites a later correction or renames a guardian. Every changed record is audited with its old and new values.

## 1. The problem, with an example

Office Staff import 30 new students, then find that one guardian's email was typed wrong. They correct the file and
upload it in the update mode. Before this change the update mode changed only the student's name, date of birth, gender
and address, and ignored the guardian columns. The wrong email had to be fixed one student at a time, and it blocks the
family's Parent account.

## 2. What a row does now

An empty cell still means "no change". The guardian columns change the student's primary guardian: name, relationship,
phone, email, and the guardian's address from the same address column as the student's. The import never adds, removes
or replaces a guardian and never changes which guardian manages the student.

**A row is refused** (and so the whole file) when:

- it changes the email of a guardian who has a Parent account (BR-69);
- the new email belongs to another guardian record or to an enabled staff account (BR-68), or two rows give it to
  different guardians;
- two rows of siblings give the shared guardian record different values, also when one of them only repeats the stored
  value (that second case was added on 13/12, before the change was committed; 1120 unit tests and spec 35 passed);
- it fills guardian cells for a student without a primary guardian.

**Warnings**, each acknowledged before confirming:

| Id | When | Text |
| --- | --- | --- |
| MSG336 | A record the row changes was changed in SAWP, not by an import, after its last import | Hồ sơ đã được {người sửa} sửa ngày {ngày}, sau lần nhập trước; tệp có thể là dữ liệu cũ. |
| MSG337 | The primary guardian's name changes | Đổi họ tên người giám hộ chỉ để sửa lỗi gõ; người giám hộ khác thì liên kết ở mục Người giám hộ. |

The age warning of a changed date of birth against the class grade (MSG99, MSG324) was already built
([age warning note](2026-12-12_00-51_age-warning.md)).

The preview shows each change as old value → new value and says when the guardian record is shared with other students.

On the same dialog, the preview table and the list of row messages can now be focused and scrolled with the
keyboard (UI guideline, scrolling boxes).

## 3. Why it is built this way

- **One check for preview and confirm.** `Services/Implementations/StudentImporter.Updates.cs` checks all rows
  together in both steps, because sibling rows must be compared with each other. The confirm step does not trust the
  preview.
- **Which guardian is primary:** the link marked primary, else calling order 1. The app can change the primary mark
  without changing the calling order.
- **How "last imported" is known.** There is no new database column: it is read from the audit log. An update import
  writes an entry for each record it changes, marked "Excel import (update only)". The new-students import now lists in
  its entry the students and guardian records it created.
- **A Parent's own profile change is now audited** (`GuardianContactUpdate` in `AuthService.UpdateProfileAsync`,
  BR-11). Without it, MSG336 would miss the Parent's corrections.
- **The request** carries `RecordWarningsAcknowledged` for MSG336 and MSG337, beside `AgeWarningsAcknowledged`. The
  preview rows carry `HasRecordWarning`; the result carries `GuardiansUpdated`.

### Audit entries

`STUDENT_UPDATE` per changed student, `GUARDIAN_CONTACT_UPDATE` once per changed guardian record,
`STUDENT_GUARDIAN_UPDATE` for a changed relationship, and the import's `STUDENT_BULK_IMPORT` entry with the counts and
the acknowledged record warnings.

### Screens

The import dialog has a second tick box, "Tôi đã kiểm tra {n} cảnh báo về hồ sơ sẽ được sửa.", a result count of
updated guardian records, and a mode description that names the primary guardian.

## 4. How it was tested

- **Unit tests:** 1115 of 1115 pass. New `StudentUpdateImportTests`; one older case of `StudentImporterTests` changed,
  because guardian cells are no longer ignored.
- **System tests (Playwright):** new spec `35_student_update_import` (sibling contradiction and staff email refused;
  MSG336 and MSG337 acknowledged, both siblings updated, audit entry; the same file again changes nothing). Specs 15,
  16, 17, 24, 34 and 35 pass.

## 5. Left open

- **The two dialogs of OVR-39** ("Nhập học sinh mới", "Cập nhật học sinh") and the separate update template are not
  built.
- **Records imported before this change** have no per-record import entry, so they get no MSG336 until an update import
  writes them.
