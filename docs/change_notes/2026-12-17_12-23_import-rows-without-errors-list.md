# Import previews no longer send the rows' older error list

## Problem

Each row of the student and class import previews carried `errors` (a list of the error texts). The student rows also
carried `errorMessage` (the same texts joined). Both repeat what `messages` already holds, with each message's column
and value. In the worst case of the limit test (2026-12-17_12-16), this repetition was about 11 MB of the 38.6 MB answer.

## Decision

The user asked to drop the legacy errors list too (17/12/2026).

## What changed

- `ImportStudentRowDto.Errors` and `.ErrorMessage`, `ClassImportClassRowDto.Errors` and `ClassImportStudentRowDto.Errors`
  are `[JsonIgnore]`. The server still fills and uses them while it checks the rows (e.g. "a row without errors"), but
  they are no longer sent. Every text in them is also an error message of the row (both are filled together).
  `ClassImportResultDto.Errors` (the result's own list) is unchanged.
- `ImportEcho` no longer shortens them (they are not sent).
- Web client:
  - `classImport.types.ts`: `errors` is optional on the row types;
  - `ClassImportErrors` and `ImportClassAssignmentsModal`: read `errors ?? []`, as fall-backs only, for an answer from
    an older server;
  - the student import already read `messages` first.
- `tests/system/scripts/make_import_xlsx.py` reads the class rows' errors from `messages`.

## Tests

- `ImportEchoTests.IMPF11_PreviewRows_AreSentWithoutTheOlderErrorList`: the JSON of a student row and of a class row
  has no `errors` (and no `errorMessage`), and still has `messages`. Unit tests 1174/1174.
- Specs 14, 40 and 41: 19/19.
- On a separate API capped at 2 GB, the largest allowed student file (5,000 rows of 245-character cells, all wrong) now
  gets an answer of 27.4 MB before compression (was 38.6 MB) and 0.68 MB on the wire (was 1.2 MB).
