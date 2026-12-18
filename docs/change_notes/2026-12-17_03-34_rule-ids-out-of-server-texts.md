# Three server texts no longer carry rule ids

## Problem

`AGENTS.md` forbids use case, rule, decision and message ids in text the user sees. Three server texts still had one:

| Where | Text before |
|---|---|
| `EContactBookService.cs`, second evaluation in a week | "Mỗi học sinh chỉ có tối đa 01 phiếu nhận xét cho mỗi tuần học (BR-61). Bản ghi hiện tại không thay đổi." |
| `EContactBookService.cs`, unlocking a confirmed evaluation | "Phiếu nhận xét đã được phụ huynh xác nhận (BR-59), không thể mở khóa chỉnh sửa." |
| `AccountRequestService.cs`, `NoManagedStudentReason` (shown in MSG139) | "Người giám hộ không quản lý học sinh nào trên ứng dụng (BR-76)." |

Users did not see the ids only because the web client's `stripSpecCodes` (`utils/apiError.ts`) removes them from every
API message. That function hides such defects instead of reporting them, and it also tidies spaces in values typed by
the user (see `2026-12-17_03-14_class-import-value-kept-whole.md`).

## What changed

- The three texts without the id; the rule is named in a code comment next to each. The Vietnamese comment next to the
  first one is translated to English.
- Unit test `TC_CTB_17_SubmitSecondEvaluation_ForSameStudentAndWeek_ShouldReject_BR61` checked that the message
  contains "BR-61". It now checks the exact text and that it contains no "BR-".

## Tests

- Unit tests 1154/1154.

## Left open (17/12/2026: only the three texts were fixed in this change)

- `stripSpecCodes` stays, with its 25 calls in the web client. Proposed, not decided: a unit test that fails on any
  user-facing text with an id, and a check in place of `stripSpecCodes` that shows the text unchanged and reports it in
  development.
- A running API shows the new texts only after a restart on this build.
