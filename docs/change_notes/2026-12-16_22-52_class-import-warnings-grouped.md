# Class import: age warnings grouped by their text

## Problem

The preview of a class import (UC-21 step 4, the page "Nhập xếp lớp từ tệp" of Office Staff) listed every warning as
its own line. An age warning (OVR-23, BR-79) is a long sentence per student, for example "Học sinh HS012 (Nguyễn Đức
An), lớp 1A: Học sinh lớn hơn độ tuổi chuẩn của Khối 1 1 tuổi. Kiểm tra hồ sơ của trường (...)". A file for a whole
school year easily has more than a hundred of them: on the demo data, all 145 students of age 6 to 10 placed in one
Grade 1 class gave 146 lines, which filled the screen and pushed the class table and the confirm button far down.
Most lines repeat the same text with only the student changed.

## Decision

Office Staff still check every warning and tick one box for all of them before the import (OVR-23, OVR-53); the
messages keep their exact texts (MSG99 older, MSG324 younger). Only the way they are shown changes: each warning text
once, with the students it concerns under it.

## What changed

- **API** (`ClassImporter`, `ClassImportDtos.cs`): the preview keeps `warnings` (every warning as one sentence, used for
  the count of the tick box and by older clients) and adds two lists:
  - `classWarnings`: the class warnings only (a class over its capacity, a class without students);
  - `ageWarnings`: one entry per student with the student code, full name, class, message code and the warning text.
- **Web client:** the new `ClassImportWarnings` component replaces the plain list on the preview:
  - the class warnings as a list, as before;
  - "N học sinh có độ tuổi khác độ tuổi chuẩn của khối, theo từng nội dung cảnh báo", then one closable group per
    warning text with its number of students; inside it the students by class ("Lớp 1A (82): HS001 Trần Gia Lan; ...")
    in a box that scrolls at 200 px;
  - with at most 5 age warnings the groups start open, with more they start closed;
  - groups, classes and student codes are sorted, numbers compared as numbers ("Khối 2" before "Khối 10").
  - When the API gives no grouped lists, the plain list is shown as before.
- Styles: `.import-warnings*` in `components.css` (role tokens for text, at least the helper size).

The 146 warnings of the example now take one class warning line and 4 group lines (older by 1, 2, 3 and 4 years).

## Tests

- Playwright `tests/system/specs/14_class_import.spec.ts`, new CI69_10: every active student aged 6 to 10 in one
  Grade 1 class; checks the capacity warning, that the groups are fewer than the students, that their counts add up to
  the age warnings, that they start closed, that the box stays short, that an opened group lists the class, and that
  the tick box still counts every warning. The spec (10 tests) passes.
- Unit tests 1154/1154; web client lint (no new warnings) and build pass.

## Left open

- The student import (Excel import of student records) already shows its row messages in a box that scrolls at
  180 px, so it was not changed. Its age warnings are still one line per row.
