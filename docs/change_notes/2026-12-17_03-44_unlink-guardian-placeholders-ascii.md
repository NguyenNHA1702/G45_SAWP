# Unlink guardian messages: ASCII placeholder keys

## Problem

MSG118 (confirm unlinking a guardian) read "{nội dung MSG45} / (Gỡ liên kết {họ tên người giám hộ} khỏi học sinh
{họ tên học sinh})". Its keys were Vietnamese, and one named a message id. AGENTS.md asks for ASCII lowerCamelCase keys:
a Vietnamese letter can be stored in two forms that look the same, so a replace can fail silently and show the raw key.
The id check of `2026-12-17_03-39_report-requirement-ids-instead-of-removing.md` reported MSG118 because of "MSG45"
in its text. MSG341 (the warning shown with it when the guardian has a Parent account) is
filled by the same code and had the same Vietnamese keys.

## What changed

| Message | Keys now | SRS keys |
|---|---|---|
| MSG118 | `{confirmQuestion}`, `{guardianName}`, `{studentName}` | `{nội dung MSG45}`, `{họ tên người giám hộ}`, `{họ tên học sinh}` |
| MSG341 | `{guardianName}`, `{studentName}` | `{họ tên người giám hộ}`, `{họ tên học sinh}` |

- `SystemMessages.cs` and `constants/messages.ts`: the texts with the new keys; every other character is the SRS text. A
  comment next to each names the SRS key of each placeholder.
- `StudentGuardiansSection.tsx` fills the new keys. The dialog text the user sees is unchanged.

## Tests

- Playwright `29_student_delete_and_staff_import.spec.ts` OVR65_01 checks the filled dialog ("Gỡ liên kết <guardian>
  khỏi học sinh <student>" and the MSG341 warning with both names): passed. Specs 29 and 11: 15 passed, 2 skipped in spec
  11 for their own reasons, as before.
- Unit tests 1154/1154; web client type check, lint and build pass.

## Left open

- 79 other texts of `constants/messages.ts` still use Vietnamese keys; each is renamed when its message or the code that
  fills it next changes (AGENTS.md).
