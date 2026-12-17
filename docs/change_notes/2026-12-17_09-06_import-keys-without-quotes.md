# Import previews: values shown as keys lose their quote marks; both sides of a change are keys

## Problem

The grouped boxes of the import previews (2026-12-17_08-03) show the values of the file as keys (a framed, coloured
word). The server's texts also put quote marks around them, so the screen showed both: "Vai trò '[Teacher]' không hợp
lệ". In the notes of an update only the new value was a key: "'0912345680' → [0919596118]". A row with two notes about
the same column (the student's and the guardian's address) was counted twice: "Địa chỉ thường trú (30 rows)" for 15 rows.

## Decision

The user (17/12/2026): keys and values that are already highlighted do not need quote marks around them.

## What changed

- `components/import/TextWithKeys.tsx`: when a marked value stands between a matching pair of quote marks (' ', " ",
  ‘ ’, “ ”), the pair is left out of the screen text. Every other character is shown as the server sent it. The server
  texts, the downloaded files and the audit log keep their quote marks.
- `components/import/ImportMessageGroups.tsx`: a change "'old' → 'new'" marks both values (`QUOTED_CHANGE`); a group's
  count is its number of rows, not of messages.
- Used by the class, student and staff import previews.

## Tests

- Specs 14, 15, 16, 35 check the texts without quote marks; spec 16 checks that "Teacher" is a key and that
  "'Teacher'" is not on the screen. Specs 14-17, 24, 29, 34, 35, 40 pass (54, 1 known skip).
