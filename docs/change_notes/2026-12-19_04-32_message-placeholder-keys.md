# Message placeholders: ASCII keys, one constant per message

- **Written:** 19/12/2026, 04:32 UTC. The change was made on 18/12/2026 (notes `2026-12-18_03-25` and
  `2026-12-18_08-58`, together with other changes) and moved to its own branch `refactor/message-placeholder-keys`
  (from `main` after pull request #119).
- This note describes the app on that day. Where it disagrees with the code or with `srs-overrides.md`, they win.

## Problem

Several messages that the code fills had Vietnamese placeholders, e.g. MSG60 "Đã tạo {số lượng} tài khoản phụ huynh…"
and MSG326 "Xóa hồ sơ học sinh {mã học sinh} – {họ tên}?…". A Vietnamese letter can be stored composed or decomposed
(NFC / NFD); both look the same but compare as different strings, so a `.Replace("{họ tên}", …)` written in another
file could silently miss and show the raw key to the user. The keys were also written as string literals in each file
that filled them (`"{số lượng}"`, `"{vai trò}"`, `"{editor}"`), so a renamed key had to be chased through the code.

## Requirement

`AGENTS.md`, "Placeholder keys are ASCII": every placeholder the code fills is named in ASCII lowerCamelCase, written
once per message as a constant named after the message (`MSG60_PLACEHOLDER_COUNT`), and the text is built and filled
with that constant. Two messages with the same key still get one constant each, because one message's keys may change
without the other's (18/12/2026).

## What changed

- **`SystemMessages.cs`:** constants and texts for MSG60, MSG65, MSG98, MSG99, MSG118, MSG139, MSG324–MSG328, MSG336,
  MSG338, MSG341, MSG347 and MSG348 (MSG349 already had them). **`messages.ts`:** the same for the messages the web
  client has (all of them except MSG336, MSG347 and MSG348, which only the server fills). The Vietnamese keys became `{count}`, `{roles}`,
  `{guardianName}`, `{reason}`, `{studentCode}`, `{studentName}` and `{history}`; each message's comment names the SRS
  placeholder of each key, e.g. `{count}` = SRS `{số lượng}`. The words the user sees are unchanged.
- **Where the messages are filled:** `AccountRequestService`, `GuardianDifferences`, `StaffImporter`,
  `StudentImporter.Updates`, `StudentService`, `StudentAgeRule` (server) and `AccountRequestsPage`, `StaffImportModal`,
  `UsersManagementPage`, `StudentDetailModal`, `StudentGuardiansSection` (web client) fill them with the constants; the
  file-local placeholder constants and literals are gone. The email change text of `AccountRequestService` names its
  `{email}` key the same way.
- **New unit test `MessagePlaceholderTests`:** fails when a message text has an ASCII `{key}` without such a constant,
  or a constant names a message whose text does not have its key.
- **`AGENTS.md`:** the rule above, with an example for both sides.
- **`docs/import-warnings.md`:** the open point about MSG338's Vietnamese key is closed.

## How it was checked

- All 1,204 unit tests pass, `MessagePlaceholderTests` among them; type check, web build, lint (same warnings as
  `main`) and `tools/check_user_text_ids.py` pass; no placeholder literal is left in a `.Replace` / `.replace` call.
- In the browser on a copy of the demo database: creating Parent accounts, deleting a student created by mistake,
  unlinking a guardian, the age warnings and the staff import preview show their messages with the values filled in.
  MSG336 (record changed since the last import) is checked with its filled text by a unit test.

## Left open

- None.
