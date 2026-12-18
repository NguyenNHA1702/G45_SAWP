# Imports no longer recognise earlier templates

## Problem

The student and staff imports had code for files made from earlier templates:

- **Student import:** a file with the former guardian ID number column ("CCCD phụ huynh") was refused with its own
  reason ("Excel file theo mẫu cũ (có cột CCCD phụ huynh) …"), and files whose headers were those of the template
  before OVR-15 ("SĐT phụ huynh (10 số) (*)", "Email phụ huynh (*)", "Địa chỉ thường trú (*)") were still accepted.
- **Staff import:** a file with the former "Tên đăng nhập" column was refused with its own reason ("Excel file theo mẫu
  cũ (có cột Tên đăng nhập) …").

The app has not been released, so no school holds files of those templates. The special cases only added code, tests
and demo steps.

## Requirement

Remove the support for earlier templates (decided 18/12/2026). A file must match the current template; the header check
(IMP-F04) already names each column that differs.

## What changed

- `StudentImporter.cs`: the guardian ID number check and the former headers (`FormerHeaders`) are removed.
- `StaffImporter.cs`: the "Tên đăng nhập" check (`HasFormerUsernameColumn`) is removed.
- `ImportTemplateHeader.Check`: no list of former headers any more.
- A file of an earlier template is refused like any file with wrong columns, e.g. "Cột A có tiêu đề 'Tên đăng nhập (*)'
  không có trong mẫu: cần cột 'Họ và tên (*)'." followed by "Excel file không đúng Mẫu Excel: …".
- `docs/import-spec.md`: IMP-F04 and the note of section 10 say so.

## How it was tested

- Unit tests: the three tests of the earlier templates now expect the header check's messages (columns F, H, I for the
  former student headers, G for the ID number column, A for the username column) and no "mẫu cũ" text. All 108
  importer tests pass.
- System tests 15 (P4_03) and 20 (OVR09_03) expect the header check's message. Every spec and demo recording that
  still wrote the former student headers was moved to the current template.
- The demo videos `import_case_student_file_checks` and `import_case_staff_04_file_checks` no longer show an old
  template.

## Left open

None.
