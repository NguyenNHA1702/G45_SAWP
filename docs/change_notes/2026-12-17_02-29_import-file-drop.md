# Excel imports take a dragged file

## Problem

The three Excel imports could only open the file picker:

- class import (Office Staff, popup "Nhập xếp lớp từ tệp"): a plain file input;
- student import (Office Staff, "Nhập Excel"): a box that looked like a drop area ("Bấm vào đây để chọn tệp Excel")
  but did nothing when a file was dragged onto it; the browser opened the dropped file instead;
- staff import (Administrator, "Nhập Nhân sự"): a button.

Example: Office Staff fix the marked file in Excel, then drag it from the folder onto the dialog. Nothing was taken.
The request attachments (`DirectFileUploader`) already took dragged files.

## What changed (web client only)

- **`components/common/FileDropZone.tsx`** (new): a box to choose one file. Drag the file onto it, or click the box or
  its button "Chọn tệp (.xlsx)" to open the picker.
  - While a file is over it, the box is highlighted and says "Thả tệp vào đây" (the drag events of its children are
    counted, so the highlight does not flicker).
  - A dropped file is checked as a chosen one: one file only ("Vui lòng kéo thả một tệp."), an accepted extension
    (each import's own message), and a reason why the box is not usable yet (`blockedMessage`; the student import
    still asks for the import mode first, OVR-13).
  - The chosen file's name is shown ("Đã chọn: …"). The hidden file input keeps its label, so screen readers and the
    tests still reach it, and it is reset after each choice, so the same fixed file can be chosen again.
- Used by `ImportClassAssignmentsModal.tsx`, `students/ExcelImportModal.tsx` and `admin/StaffImportModal.tsx`; their
  file handlers now take a `File`, and the old inputs, refs and buttons are removed.
- Styles: `.file-drop*` in `components.css` (role tokens for text, helper size, wraps long file names).

## Tests

- Playwright `tests/system/specs/40_file_drop.spec.ts` (drops a file the way a browser does: dragenter, dragover, drop):
  - FD_01 class import: a .txt file and two files are refused, one .xlsx file is taken and checked;
  - FD_02 student import: a drop without a mode only asks for the mode; with the mode the file is previewed;
  - FD_03 staff import: a dropped file is previewed.
- The specs that choose files with the picker still pass: 14, 16 and 29 (23 tests), and 11, 34 and 35 (18 passed; 2
  tests of spec 11 skip for their own reasons).
- Web client type check, lint (no new warnings) and build pass.

## Left open

- The leave request attachments (Parent) and the contact book attachments (Teacher) still use their own inputs without
  drag and drop.
