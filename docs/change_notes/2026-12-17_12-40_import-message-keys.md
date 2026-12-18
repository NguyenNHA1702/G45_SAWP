# Import messages say where their values are; the web client no longer searches for them

## Problem

The import previews show the values of the file as keys (a framed word, without the quote marks around it). The web
client found them by searching each message text for the message's value, the row's code and the sheet names. That
fails silently and marks too much:

- **Silent failure:** a value written into the text in another form than the value field is not found. The text then
  shows plain, with its quotes.
- **False marks:** a sheet name or a code that happens to appear elsewhere in a text is marked too.
- **Shortening:** a shortened value (ImportEcho) only matched while the text and the value field were shortened alike.

## Decision

Send structured message parts (decided 17/12/2026, after weighing the cost against text matching).

## What changed

- `Core/DTOs/Import/ImportResultDtos.cs`:
  - `ImportText.Key(value)` wraps a value in two private-use characters (U+E000, U+E001) where the message is written.
  - Setting `ImportMessageDto.Text` takes the marks out and records each value's place in `Keys` (start and length,
    in UTF-16 units, as JavaScript counts). The plain `Text` keeps the template's quote marks, for the marked file and
    toasts.
  - `Keys` is left out of the JSON when there is none. A message sent back without marks keeps the keys it came with.
- 47 values are marked in the student (new and update), staff and class importers:
  - every quoted value;
  - in the class import, the unquoted codes, class names and sheet names.
  Texts shared with the forms (`StudentValidationHelper`) and file-level errors are not marked, and keep the search.
- `ClassImporter.AddError` gives the row's internal error list the plain text from the message (it got the marked text
  at first, caught by the unit tests).
- `ImportEcho` shortens a long marked value in place and moves the keys after it. Unmarked texts keep the replace.
- `ImportFileGuard`: the 250-character cell check skips the "Kết quả" column. It holds SAWP's own notes and the imports
  ignore it (IMP-F08). Found by spec 24: the name-review file has notes of 268 characters, so it could not be imported
  again. This was a regression of 2026-12-17_12-16.
- Web client: `ImportMessageDto.keys` (type `ImportTextKey`). `TextWithKeys` splits the text at the keys and drops a
  quote pair right around a key. Only without keys does it search the values as before.
  `ImportMessageGroups` passes each message's keys.
- `docs/import-spec.md`: IMP-G04 and the term "Key".

## Tests

- `ImportTextTests` (5): one and several marked values, a text without marks (no `keys` in the JSON), a message sent
  back keeps its keys, a long marked value shortened with the keys moved. `ImportFileGuardTests`: the result column may
  hold long notes. Unit tests 1180/1180.
- Specs 14, 15, 16, 17, 24, 29, 34, 35, 40, 41, run against an API on a copy of the demo database (`SAWP_DB_TEST`,
  dropped after), so the demo data stays clean. The first run found the regression above. After the fix, specs 14, 16
  and 24 pass, 19/19; the other specs passed in the first run.
- Worst-case preview answer (5,000 rows, 245-character cells, all wrong): 28.2 MB (27.4 MB before the keys); 25,000 of
  the 40,000 messages carry keys.
