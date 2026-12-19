# Clearer texts: "Kích hoạt tài khoản ngay", MSG337, the marked-file refusal; the guardian conflicts guide

- **Written:** 19/12/2026, 04:43 UTC. The change was made on 18/12/2026 (notes `2026-12-18_03-25` and
  `2026-12-18_05-41`, together with other changes) and moved to its own branch `fix/wording-account-activation` (from
  `main` after pull request #120).
- This note describes the app on that day. Where it disagrees with the code or with `srs-overrides.md`, they win.

## Problem

- **"Bật tài khoản ngay"** ("switch the account on now") on the staff import and the account form did not say what it
  does: it makes the account Pending Activation and sends the activation link. The account form's own box already said
  "Kích hoạt", so the same action had two names.
- **MSG337** told Office Staff that a guardian's name may be changed "chỉ để sửa lỗi gõ", which reads as "only to fix a
  keyboard slip" and leaves out spelling mistakes, the most common reason.
- **The marked-file download** of the student and staff imports refused an empty request with "Không có row lỗi nào để
  tải về." ("no error row to download"). Since the imports save the whole file or nothing (OVR-13), the marked file
  holds every row with its messages, not only the rows with errors.
- Office Staff and developers had no single page on what happens when guardian data disagrees with a stored record or
  with other rows.

## Requirement

Use the clearer wording "chỉ để sửa lỗi chính tả hoặc gõ nhầm" and "Kích hoạt tài khoản ngay" (18/12/2026); texts
describe what the app does.

## What changed

- **"Kích hoạt tài khoản ngay"** replaces "Bật tài khoản ngay" in the staff import box and its confirmation title
  (`StaffImportModal.tsx`), the account form's confirmation title (`UsersManagementPage.tsx`), and the comments and docs
  that name the box (`StaffImporter.cs`, `StaffImportDtos.cs`, `import.types.ts`, `import-spec.md`,
  `import-code-walkthrough.md`, `import-workflow-redesign.md`, `import-warnings.md`, `srs-overrides.md`).
- **MSG337** (`SystemMessages.cs`, `import-warnings.md`): "Đổi họ tên người giám hộ chỉ để sửa lỗi chính tả hoặc gõ
  nhầm; người giám hộ khác thì liên kết ở mục Người giám hộ."
- **Marked-file download** (`AdminController`, `StudentsController`): "Không có row nào để tải về.", and the endpoints'
  comments say the file holds every row with its messages.
- **New `docs/guardian-data-conflicts.md`:** every case of guardian data that disagrees with a stored record, with
  another row of the file or with another student's link, per entry point (new-students import, update import, student
  forms, staff import, the Parent's profile), with the message and the code that decides it, and the open points.
  `import-spec.md` and `import-warnings.md` link to it.

## How it was checked

- All 1,204 unit tests pass; type check, web build, lint (same warnings as `main`) and `tools/check_user_text_ids.py`
  pass; no "Bật tài khoản ngay", "sửa lỗi gõ" or "row lỗi nào" is left in the code or the docs (change notes keep the
  words of their day).
- In the browser on a copy of the demo database: the staff import's "Kích hoạt tài khoản ngay" box asks MSG65 and
  creates Pending Activation accounts; the student update import shows MSG337 with the new words and saves only after
  the warnings are acknowledged; the student delete and staff import flows work as before.

## Left open

- None.
