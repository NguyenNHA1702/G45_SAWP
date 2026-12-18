# Import previews: smaller answers for long values; the right message for files over 5 MB

## Problem

The limit test of 17/12/2026 (`import-spec.md`, Findings) found two problems.

- **A 118 MB answer.** The largest file the limits allowed (5,000 rows, 490-character cells, every cell wrong) got a
  preview answer of 118 MB. Each value went back in the row, then twice in each message about it (its value and its
  text), and the older `errors` list repeated the texts. A browser would freeze on that.
- **A meaningless message for files over 5 MB.** For the student and staff imports, `[RequestSizeLimit(5 MB)]` covered
  the whole upload request. It stopped the request before the controller's own size check, so the answer was
  "Giá trị của trường 'Dữ liệu' không hợp lệ.".

## Decision

Fix both problems (17/12/2026): keep the preview answer small, and give a file over 5 MB the import's own message.

## What changed

- `Services/Implementations/ImportEcho.cs` (new). After each preview (student, staff, class), a value over 100
  characters is quoted shortened in the messages, the `errors` list and the error text: its first 40 characters, "…",
  and its last 20. The row's own fields keep the value whole, because the student and staff marked files are built
  from them and keep every value as typed (IMP-R04). Valid rows never hold such long values anyway, since the name is
  at most 100 characters and the address at most 200.
- `ImportFileGuard.MaxCellLength`: 1,000 → **250** (the longest column holds 200).
- **Upload size:**
  - `ImportTexts.MaxImportFileBytes` (5 MB), `MaxImportRequestBytes` (6 MB) and `FileTooLarge` ("Chỉ hỗ trợ Excel
    file (.xlsx) không quá 5 MB.") are shared by the three imports.
  - The student import's parse and name-review uploads and the staff preview now take requests of up to 6 MB, so each
    controller's own 5 MB check answers with `FileTooLarge`. The staff preview gets that check; it had none. The
    student import's size message and the class import use the same text.
- **Web client:**
  - `FileDropZone` takes `maxBytes` and `tooLargeMessage`, and refuses a larger file before uploading. All three
    imports pass 5 MB and the same text (`utils/importResult.ts`).
  - `ImportMessageGroups` lists at most 300 rows per group, then "… và N rows khác: xem Excel file đã đánh dấu lỗi".

## Tests

- Unit: `ImportEchoTests` (4). All 1173/1173 pass.
- Spec 41: `IMP_SIZE_01` (the browser refuses a file over 5 MB with nothing sent) and `IMP_SIZE_02` (the server gives
  the same reason through the API, student and staff). Specs 14, 40 and 41: 19/19. The specs that import students or
  create accounts were not run, to keep the freshly reset demo database clean.
- Measured on a separate API capped at 2 GB, as before:
  - the old 490-character file is now refused at once;
  - the largest allowed file now (5,000 rows of 245-character cells, all wrong) gets an answer of 38.6 MB before
    compression and 1.2 MB on the wire, in 1.7 s, with the server at 477 MB of memory at its peak (was 118 MB);
  - 5.09 MB uploads get the right message in both imports.

## Left open

- The older `errors` list still repeats the message texts in every row. The web client reads `messages` first, so
  dropping `errors` would shrink the worst case a little more.
