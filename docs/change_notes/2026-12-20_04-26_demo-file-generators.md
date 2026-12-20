# Demo file generators in the repository

- **Written:** 20/12/2026, 04:26 UTC, branch `feature/demo-file-generators` (from `main` after pull request #127).
- This note describes the app on that day. Where it disagrees with the code or with `srs-overrides.md`, they win.

## Problem

A demo of SAWP uploads many files: Excel files for the student, class and staff imports, in normal and refused
variants, and attachments for leave requests, administrative requests and contact book posts. The Excel files must fit
the database they are shown on (free student codes and emails for new rows, stored students for updates, the Draft
school year and its Teachers for the class file), so they cannot be kept as fixed files. The two scripts that make them
lived outside this repository, so team members preparing a demo or a defense could not run them.

## Requirement

Move the tooling that creates the demo files into this repository (20/12/2026).

## What changed

- **New `docs/demo/make_import_xlsx.py`:** signs in as Office Staff and System Administrator, reads the running API and
  writes the import files by type (`--list` shows the types, e.g. `new-ok`, `update-large-abnormal`, `class-invalid`,
  `staff-file-checks`). Each file has a last sheet "Expected" with the result of every row; `--check` sends each file to
  its import preview and compares. It only reads.
- **New `docs/demo/make_demo_files.py`:** makes every file a demo uploads, in one folder per feature group of Report 3
  (02, 03, 04, 06, 09, 10), numbered in demo order, with a `README.md` that lists each file, its screen, what it shows and
  the expected result. The attachments are sample documents marked "TÀI LIỆU MẪU - CHỈ DÙNG ĐỂ DEMO" with made-up names,
  plus each kind of file an upload refuses (wrong type, a type in disguise, code inside, empty, too large, a name over
  150 characters, one file too many), checked against the API's upload rules (`UploadValidationHelper`) without being
  uploaded.
- Default output `docs/demo/output/` (ignored by git). Both scripts reach the API directly over IPv4 and ignore proxy
  settings, as the demo seeder does.
- `README.md` (section "Demo files for the uploads") and `docs/dependencies.md` (new section "Demo scripts": openpyxl,
  Pillow, PyYAML for the seeder, LibreOffice and the DejaVu fonts).

## How it was checked

- Both scripts ran on a copy of the demo database: 98 files; 34 of the 35 Excel files match their "Expected" sheet in the
  import preview. The scripts made the same files, with the same results, as before the move.
- The one difference is described below; it comes from today's demo data, not from the move.

## Left open

- `class-invalid`: its one valid row gives the first Teacher by staff code (GV001) to class 1A. On today's demo data GV001
  is the homeroom teacher of the stored class 4A of the Draft year, and the preview refuses the row with "Giáo viên GV001
  đã là giáo viên chủ nhiệm lớp 4A trong năm học này", although the class import replaces all classes of the Draft year.
  Whether the preview should compare with the classes the file replaces is a question for the class import; the script
  was not changed for it.
