# Class import: one mode, ASCII sheet names, values checked as typed (15/12/2026)

## Problem

The class import (UC-21) did not do what the SRS says:

- It offered two ways to re-import, "Gộp" (Merge, preselected) and "Thay thế" (Replace). The SRS has one: the file
  replaces the Draft school year's classes and class assignments (UC-21 A2).
- The template's sheets were called "Classes" and "Students", in a Vietnamese app.
- Values were changed to upper case before they were checked. A file with class "3a" and student "hs001" was imported
  as 3A and HS001. BR-77 says every row is checked as typed and never changed to pass a check.
- The errors named no column, so the result file could not mark the wrong cell.
- Only the age warnings needed the tick box. A class over its capacity or without students could be confirmed without
  anyone looking.
- The template's instructions still said that rows with errors are skipped. Since OVR-13, nothing is imported then.

## Decisions

- OVR-56: one mode; the file replaces the Draft.
- OVR-53: values are checked as typed; every message names its column and value; all warnings are acknowledged before
  confirming. OVR-53 also named the sheets "Lớp" and "Học sinh".
- OVR-73 (decided the same day) revises the sheet names: "Lop", "HocSinh" and "HuongDan". They are Vietnamese words
  in ASCII letters, like the other templates. A sheet name is data the import looks up, and an ASCII name has only
  one Unicode form.
- The frozen SRS (UC-21 steps 1, 2, 4 and A2, BR-77) says the same, apart from the accented sheet names of step 1,
  which change in its next update.

## What changed

- **`ClassImporter.cs`**
  - **Sheets:** the template has "Lop", "HocSinh" and "HuongDan", and its instructions are rewritten: one mode, values
    as typed, warnings, all or nothing. The importer reads only "Lop" and "HocSinh" (compared without letter case and accent marks): a
    file made from the old template ("Classes" / "Students") is refused with MSG41 naming the missing sheet, and the
    school downloads the new template.
  - **One mode:** `ClassImportModes` is gone. A class the file does not name is removed; a student the file does not
    name loses their class; a class row without a teacher code leaves the class without one. A student's class must be
    on sheet "Lop", written as it is there.
  - **Values as typed:** only the spaces at the start and end of a cell are removed. Each value is checked as it was
    typed:
    - Class name "3a": refused with "Tên lớp '3a' phải viết hoa chữ cái phân lớp: 3A."
    - Grade: exactly one digit from 1 to 5. "03" and "+3" are refused.
    - Student or teacher code in another letter case than the record: refused with the stored code, e.g. "… khác chữ
      hoa, chữ thường với mã trong hồ sơ: HS001". These codes are looked up with `UPPER` in SQL so that this message
      appears instead of "not found", whatever the database collation.
  - **Column of each error:** every error is also added to the row's new `Messages` list, with its column and value.
- **Warnings:** `ClassImportRowsDto.WarningsAcknowledged` replaces `AgeWarningsAcknowledged` and covers every warning
  of the file. A confirm that has class warnings (over capacity, no students) but no tick is refused. Age warnings
  without the tick still refuse their row, as before.
- **`ImportClassAssignmentsModal.tsx`**
  - The Merge / Replace radio buttons are gone. A re-import shows a panel saying the file replaces the Draft, above the
    list of differences.
  - One tick box covers all warnings ("Tôi đã kiểm tra {n} cảnh báo ở trên với hồ sơ của trường.").
  - The result files mark the cell of each error (they use `messages`).
  - The texts name the sheets "Lop" and "HocSinh".
- **`ClassesController`:** the preview no longer takes a `mode`. `POST school-years/{id}/import/preview-rows` is removed
  with the web client's `classApi.previewClassImportRows`: it only checked the rows again when Office Staff switched
  between Merge and Replace, and nothing else called it.
- **Docs:**
  - `srs-overrides.md`: OVR-53 and OVR-56 are built; new entry OVR-73.
  - `import-spec.md`: IMP-C02, C07, C09, C10 and C12 updated; IMP-C15 added.

## Tests

- **Unit tests:** 1145 pass.
  - The Merge tests are rewritten for one mode: UTCID05 becomes "only changed classes return to Not reviewed", UTCID07
    becomes "the teacher of a removed class takes the new class".
  - New tests: OVR53_02 (values as typed, errors with their column) and OVR53_03
    (class warnings need the tick).
- **System test:** `tests/system/specs/14_class_import.spec.ts` (9 tests) passes on a copy of the demo database.
  - CI69_05 re-imports without a mode choice.
  - New CI69_09 checks the as-typed errors, the marked cell in the refused-rows file and the tick box for a class
    without students.

## Left open

- **Column headers** are still English ("Class name", "Grade", …). OVR-53 named only the sheets (import-spec IMP-C12).
- **Report 5.1 test names:** it lists the old test names UTCID05_Import_Merge_AppliesDifferencesOnly,
  UTCID06_Preview_ExistingClass_SameGradeReused_OtherGradeRejected, UTCID07_Import_Merge_TeacherTakenByKeptClass_RowInvalid
  and UTCID08_Import_Merge_TeacherChange_ResetsReview. These are renamed or rewritten here.
