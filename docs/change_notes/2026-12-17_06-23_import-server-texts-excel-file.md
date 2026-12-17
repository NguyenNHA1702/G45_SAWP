# Import texts of the server say "Excel file"

## Problem

The import screens of the web client said "Excel file" since 2026-12-17_05-01, but the texts the server sends to
the same screens still said "tệp", e.g. "Tệp có 4 dòng lỗi nên không có dòng nào được nhập…" next to "Kiểm tra Excel
file". The screens mixed both words.

## Decision

The user asked for the server texts too (17/12/2026), with the same rule: "tệp Excel" and "tệp" become "Excel file".

## What changed

28 texts of the class, student and staff imports:

- `ClassImporter.cs`: unreadable file, missing sheet, the notes of the downloaded file.
- `StudentImporter.cs`, `StudentImporter.Updates.cs`: row limit, old template, code repeated in the file, unreadable
  file, update notes.
- `StaffImporter.cs`: unconfirmed warnings, old template, unreadable or empty file, row limit, value repeated.
- `ImportTemplateHeader.cs`: the wrong-template text.
- `ImportResultDtos.cs`: "Excel file có {n} dòng lỗi nên không có dòng nào được nhập…" and the "valid but not
  imported" row text.
- `ClassesController.cs`, `StudentsController.cs`: file type and size checks.

Unchanged on purpose:

- SRS messages keep their SRS wording (MSG41, MSG105, MSG114, MSG115, MSG116, MSG336), also where the same text is
  written out in the code (`StaffImporter.cs` MSG114, `StudentsController.cs` MSG115).
- Attachment texts (leave requests, contact book posts, document requests): these files are not Excel files.

## Tests

- Unit tests `StudentImporterTests` and `StaffImporterTests` check the new texts; 1154/1154 pass.
- Specs 14, 15, 16, 29 and 40 pass (32) against the rebuilt API.
- `tools/check_user_text_ids.py`: no findings.

## Left open

- The recorded demo videos show the old wording until they are recorded again.
