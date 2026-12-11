# Excuse a past absence the family reported (OVR-20), the contact note dialog after a save, and its MSG09 text

- **Written:** 11/12/2026, 14:20 UTC. **Updated** 14:27 UTC, before the branch was committed: the MSG09 text of the
  contact note (point 3) was added to the same change.
- **Branch:** `fix/past-absence-excused`, started from `main` after PR #89. Built and tested; not merged when this note
  was written.
- **Decision:** OVR-20 in [srs-overrides.md](../srs-overrides.md) (decided 08/12/2026).
- This note describes the app on that day. Where it disagrees with the code or with `srs-overrides.md`, they win.

## In short

1. Office Staff can now change a past day's **unexcused absence** ("Vắng không phép") to an **excused absence**
   ("Vắng có phép") when the family told the school and a contact note records it. Before, the app refused every
   change to "Vắng có phép" for a past day.
2. The contact note dialog no longer asks "discard unsaved changes?" when Esc is pressed after a note was saved.
3. A contact note on a record that is not an unexcused absence is refused with the SRS text of MSG09 ("Không thể thực
   hiện thao tác với trạng thái hiện tại."), as UC-23 E2 says, instead of a text of the app's own.

## 1. The problem, with an example

- **Monday:** Lan is absent. Her parents sent no leave request, so the homeroom Teacher marks her "Vắng không phép".
- **Monday afternoon:** the Teacher calls Lan's mother, who says Lan had a fever. The Teacher records this as a contact
  note on the absence ([Ghi chú liên hệ], UC-23 A1).
- **Tuesday:** Office Staff want to correct Monday's record to "Vắng có phép", because the family did tell the school.

Before this change the correction was refused: a past day could be corrected only to fix a typing mistake, never to
"Vắng có phép". Lan's Monday stayed unexcused for good, and every attendance summary and report counted it as unexcused,
although the family had done what the school asks.

Second problem: the contact note dialog stays open after [Lưu ghi chú], so the saved note can be seen in its list.
Pressing Esc then showed "Bạn đã nhập thông tin chưa lưu. Thoát bây giờ sẽ bỏ các thay đổi này." although nothing was
unsaved. A user could think the note had been lost.

## 2. The decision behind it

OVR-20 (08/12/2026) changes UC-22 (exception E2 and the new alternative flow A3), BR-23 and the text of MSG79:

- Office Staff may correct a past day's Unexcused absence to Excused absence **only when the record has a contact note
  in effect**. The note is the evidence that the family told the school; without it, nothing proves the family's word.
- A note **in effect** is one that is not marked superseded ("Không còn hiệu lực", OVR-10). A superseded note no
  longer counts as a contact with the family.
- The correction keeps the usual reason of 5 to 500 characters (BR-22), which should cite the contact.
- The lunch meal of that day is not changed (BR-74: a past day never changes the meal list).

Related decisions that are not changed here:

- **OVR-57:** the homeroom Teacher's single save of a sheet that Office Staff unlocked is an exception. It asks no
  reason per record and is not bound by the contact-note condition.
- **OVR-10 / BR-62:** correcting attendance never notifies the Parent; the contact notes of a record stay as history
  whatever its new status (UC-22 A2).

## 3. The rule as built

Office Staff correct one record at a time (UC-22). When the new status is "Vắng có phép":

| Day of the record | Status before | Contact note in effect | Result |
| --- | --- | --- | --- |
| Today | any | – | as before: allowed, with the remark rule below |
| Past day | Vắng có phép | – | not a change to excused; other edits (e.g. the remark) as before |
| Past day | Vắng không phép | yes | **allowed (new)** |
| Past day | Vắng không phép | none, or only superseded notes | refused with MSG79 |
| Past day | Có mặt or Đi muộn | any | refused with MSG79: only an absence can be excused afterwards |

Everything else stays as it was:

- **Reason:** 5 to 500 characters, required for every correction (BR-22).
- **Remark:** an excused absence without an approved leave request still needs a remark of at least 5 characters
  (BR-23), e.g. "Gia đình báo qua điện thoại".
- **Audit log:** the usual entry `ATTENDANCE_CORRECT` with the old and new status, the remark and the reason.
- **Lunch:** a past day's meal list is never touched by a correction (BR-74).
- **Notifications:** none (BR-62).

MSG79, old and new text:

- Old (the app's own text): "Điều chỉnh điểm danh ngày quá khứ chỉ dùng để sửa lỗi nhập liệu, không cho phép chuyển
  sang Vắng có phép."
- New (the SRS text): "Chỉ được chuyển buổi vắng của ngày đã qua sang Vắng có phép khi buổi vắng đó có ghi chú liên hệ
  gia đình còn hiệu lực."

The refusal now answers with the code MSG79 and its text. It used to answer with the code MSG01 and the old text as a
detail.

## 4. The dialog fix

- **Cause:** `GeometricModal` remembers that the user typed something (any `input` or `change` event inside it) and
  forgets it only when the modal is opened again. That is right for a form that closes when it saves. The contact note
  dialog stays open after a save and empties its form for the next note, so the modal still believed there was
  unsaved input.
- **Fix:** `GeometricModal` takes an optional prop `hasUnsavedInput`. When a form passes it, the modal asks before
  closing only while that value is true; without it, the modal behaves as before (any typing since it opened counts).
  A pending "discard?" question disappears once the form reports that nothing is unsaved.
- `ContactNotesModal` passes `hasUnsavedInput`: true while a field of the new note is filled in (channel, outcome, note
  text, or a contact time that differs from the one the form started with), or while a reason for marking a note
  superseded is being typed.
- **For other forms:** a form that stays open after saving should pass `hasUnsavedInput` the same way. Forms that close
  when they save need nothing.

## 4b. The MSG09 text of the contact note

- UC-23 E2: "A contact note for a record that is not an unexcused absence -> nothing is saved; display MSG09."
- `AddContactNoteAsync` answered with the code MSG09 but its own text, "Chỉ có thể thêm ghi chú liên hệ khi bản ghi điểm
  danh đang ở trạng thái Vắng không phép." It now answers MSG09 with the SRS text "Không thể thực hiện thao tác với
  trạng thái hiện tại." (HTTP 409 as before; nothing is saved).
- The screens offer [Lưu ghi chú] only on an unexcused absence, so this refusal is mostly reached through the API
  (e.g. when the record was corrected meanwhile).
- The unit test `N04_AddContactNote_NonUnexcusedRecord_ReturnsClearDomainMessage` (29/11/2026) checked the app's own,
  clearer text on purpose. It now checks the MSG09 text and is renamed
  `N04_AddContactNote_NonUnexcusedRecord_ReturnsTheMSG09Text`. If the team prefers the clearer text, that is a change
  of the SRS (a message of its own for UC-23 E2), not of the code alone.

## 5. What changed in the code

| File | Change |
| --- | --- |
| `SAWP.Backend/Services/Implementations/AttendanceService.cs` | `CorrectAttendanceAsync`: the past-day rule above; new helper `HasContactNoteInEffectAsync` (a note of the record with no `SupersededAt`). `AddContactNoteAsync`: plain MSG09 for a record that is not an unexcused absence |
| `SAWP.Backend/Core/Constants/SystemMessages.cs` | MSG79 context and text from the SRS |
| `sawp-frontend/src/constants/messages.ts` | the same MSG79 text for the frontend |
| `sawp-frontend/src/components/common/GeometricModal.tsx` | optional prop `hasUnsavedInput` |
| `sawp-frontend/src/components/attendance/ContactNotesModal.tsx` | passes `hasUnsavedInput` |
| `SAWP.Backend/Tests/SAWP.UnitTests/AttendanceServiceTests.cs` | new tests `OVR20_*`; `UTCID10` now expects MSG79; `OVR10_03` also checks the MSG09 text; `N04_…ReturnsClearDomainMessage` becomes `N04_…ReturnsTheMSG09Text` |
| `docs/srs-overrides.md` | OVR-20 marked built, with a code note |

No database change and no migration.

## 6. How it was tested

- **Unit tests:** all 1084 pass. New ones in `AttendanceServiceTests`:
  - `OVR20_01`: a past unexcused absence with a note in effect becomes excused; the past day's lunch stays; one audit
    entry.
  - `OVR20_02`: only a superseded note: refused with MSG79, nothing changes, no audit entry.
  - `OVR20_03`: a past Present or Late record cannot become excused, even with a note: MSG79.
  - `OVR20_04`: with a note but without a remark, the remark rule still refuses it.
  - `UTCID10` (no note at all) now expects MSG79.
- **In the browser** (the API and the web app of this branch, on a copy of the demo database), as Office Staff on class
  1A, the latest past school day:
  - the correction to "Vắng có phép" without a note shows MSG79 and the record stays unexcused;
  - in the contact note dialog, typed but unsaved text makes Esc ask first, and "Tiếp tục chỉnh sửa" keeps the text;
    after [Lưu ghi chú] (MSG55), Esc closes the dialog at once;
  - with the note in effect, the correction succeeds: the record is "Vắng có phép" with its remark, the note is still
    there, and the audit log has `ATTENDANCE_CORRECT` with the reason.
  - The existing attendance, contact note and modal tests were run again. The contact note test that pressed Esc after
    a save passes now; it failed before this fix.

## 7. How to try it in the app

1. Sign in as Office Staff and open Điểm danh for a class, a past school day and a session with an unexcused absence.
2. Click [Sửa] on that student, choose "Vắng có phép", type a remark and a reason, and save: MSG79 appears.
3. Click the student's contact note button, record a note (channel, outcome, text) and save: MSG55. Press Esc: the
   dialog closes without a question.
4. Repeat step 2: the record becomes "Vắng có phép".

## 8. Found on the way, not fixed here

- **Other messages of the correction:** UC-22 names MSG82 for a saved correction ("Đã điều chỉnh bản ghi điểm danh
  thành công."); the app answers MSG18 ("Đã lưu điểm danh."). The refusals for the reason length, the remark and a
  conflict with an approved leave show the SRS texts of MSG78 and MSG80 but under the code MSG01, and "no change" uses
  the code MSG09 with the text of MSG81. The users see the right refusal texts; the codes and the success text belong
  to a separate clean-up of message ids.
- The correction form does not tell Office Staff beforehand whether an absence has a note in effect; they learn it from
  MSG79 or from the contact note column of the sheet.
