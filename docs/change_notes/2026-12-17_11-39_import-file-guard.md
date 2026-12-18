# Imports refuse files made to exhaust the server's memory

## Problem

The imports limited an upload to 5 MB, then loaded the whole workbook with ClosedXML (`new XLWorkbook(stream)`) and only
afterwards counted rows and checked lengths. An .xlsx file is a zip archive: repeated text packs so well that a 5 MB
file can unpack to gigabytes (a "zip bomb"), and a file written by a script can put hundreds of megabytes into one cell
(Excel itself stops at 32,767 characters). ClosedXML holds the workbook in memory, several times the size of its text,
so one such upload could stop the API for every user. The preview also sends every value back, so a huge value would
reach the browser too.

## Decision

Refuse such files before they are loaded, so one upload cannot take the API down (17/12/2026). The guard is tested with
small stand-in files only; a real oversized file is never sent to a running API, because a failed guard could stop
the computer it runs on.

## What changed

- `Services/Implementations/ImportFileGuard.cs` (new):
  - `CheckPackage` runs before loading. It refuses an archive with more than 1,000 parts. It also refuses an archive
    whose stated unpacked size, or real unpacked size, is over 30 MB. The real size is counted in 80 KB chunks and
    stops at the limit, so nothing large is held. A file that is not a zip is left to the loader, which shows its usual
    message.
  - `FindOverlongCells` runs right after loading. It refuses the file when any cell holds more than 1,000 characters.
    It names up to 5 cells (sheet and address, e.g. "ô B2 trang DanhSachHocSinh (1500 ký tự)"), never their text. It
    runs before any row check, so no message and no row of the preview ever holds a long value.
  - `Rereadable` copies a stream that cannot be read twice (an upload is at most 5 MB).
- Used by `StudentImporter.ParseExcelAsync`, `StudentImporter.BuildNameCaseReviewWorkbookAsync` (the name re-casing
  option), `ClassImporter.ParseWorkbook` (its preview and confirm) and `StaffImporter` (preview). Each refusal is MSG41
  with the reason.
- Formulas: checked with a file holding `=1+1` and `=REPT("ab",3)` without stored results. ClosedXML reads them as empty
  and calculates nothing, so a heavy formula cannot load the server. A file saved by Excel stores the result, and that
  result is read. Nothing changed here.
- `docs/import-spec.md`: new rule IMP-F11.

## Tests

- `ImportFileGuardTests` (5 tests):
  - a normal workbook passes;
  - an archive that unpacks to 30 MB + 1 byte is refused. It is written as zeros in chunks, about 30 KB packed, and is
    never held in memory;
  - a file that is not a zip is left to the loader;
  - a cell of 1,001 characters is named, and one of exactly 1,000 is not;
  - the student import refuses an overlong cell before reading rows.
- Unit tests: 1159/1159. The existing importer tests go through the guard with normal files.
- Through the API on :5299: a small file with one 1,500-character cell is refused with the message above; the preview
  saves nothing. No crafted large file was sent to any running API (on purpose: such a test could stop the machine).

## Left open

- The confirm step of the student and staff imports takes the rows as JSON, not the file. Kestrel's default body limit
  of 30 MB bounds it, and the row checks (name ≤ 100, address ≤ 200 characters) refuse long values. Those refusals still
  quote the value.
- Formula cells: **decided 17/12/2026: keep reading the stored result**; a formula cell is not refused.
