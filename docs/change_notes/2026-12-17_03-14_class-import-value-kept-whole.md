# Class import errors: a value is marked whole, exactly as typed

## Problem

A test file had a whole pasted paragraph as the class name of one student row (sheet HocSinh, row 49). The paragraph
contained two spaces in a row, a space before punctuation, and the words "HocSinh" and "Lop". On the preview, the
error "Lớp <paragraph> không có ở trang Lop." showed the paragraph as plain text, with "HocSinh" and "Lop" inside it
marked as keys, and the paragraph was not shortened.

Cause: every error text went through `stripSpecCodes` (`utils/apiError.ts`) before `TextWithKeys` looked for the
values. Besides removing requirement ids, `stripSpecCodes` tidies spaces: it turns two spaces into one and removes a
space before ".,;!?". The copy of the value in the text then no longer matched the value the API sent with the error,
so the whole value was not found and the shorter values inside it (the sheet names) were marked instead. The text also
showed the value changed from what was typed.

## What changed (web client only)

- `components/import/TextWithKeys.tsx`: takes the text as the API sent it. It first finds the values (longest first,
  whole words), puts a private-use mark in place of each, removes the requirement ids with `stripSpecCodes`, and puts
  the values back. The values are never tidied, and nothing inside a value is marked on its own.
- `ClassImportErrors.tsx` and `ClassImportWarnings.tsx` pass the texts unchanged to `TextWithKeys`.

## Tests

- In the browser: a student row with the class name "x  Lop HocSinh ." (two
  spaces, a space before the full stop, both sheet names inside); the error text has exactly two keys, the whole value
  as typed and the sheet name "Lop" after it.
- Found while testing: deleting a Draft year that has classes needs `force=true` in the API call; test years left in
  the development database (2028-2029, 2029-2030, 2030-2031) were deleted.
- The class import and the file drop checked in the browser. Type check, lint (no new warnings) and build pass.

## Row and size limits (no change)

The class import refuses a sheet with more than 5,000 data rows ("Mỗi trang tính được phép có tối đa 5000 dòng dữ
liệu.") and a file over 5 MB. A cell has no length limit: a pasted paragraph is read as a class name and refused
because no class has that name.
