# A leave request takes effect when it is sent (OVR-74) (15/12/2026)

## Problem

Until now a leave request did nothing until the homeroom Teacher or the School Board approved it.

Example: a Parent sends a request at 07:00 because the child has a fever. Nobody reviews it before 08:15, so the meal
stays in the kitchen's count. On the attendance sheet the child shows no status, only an amber badge "Đơn chờ duyệt"
that cannot be opened. To read the request, the Teacher has to leave the sheet. Back on it, every status chosen but not
saved is gone.

## Decision

OVR-74, decided by the supervisor on 15/12/2026; see [requirements-gaps.md](../requirements-gaps.md) GAP-10.

- **When a Parent sends a request:**
  - the meal of each day is cancelled before that day's cutoff, unless [Vẫn giữ suất ăn bán trú] is ticked;
  - the days count as **Vắng không phép**.
- **Approval** turns the days into **Vắng có phép**.
- **Rejection** leaves them Vắng không phép, and the meal stays cancelled.
- **Cancelling** a waiting request (or withdrawing an approved one) before a day's cutoff gives that day back.
- **On the day**, the Teacher can still mark the child Có mặt.
- **On the sheet**, the request opens on the same page, and choices not yet saved are kept.

## What changed

- **Meals: `LeaveRequestService`**
  - `SubmitLeaveRequestAsync` cancels the meals at once (`CancelMealsForLeaveAsync`, which uses
    `LunchService.CancelMealForLeaveAsync` and its cutoff check) and sets `IsLunchCancelled`.
  - `UpdateLeaveRequestAsync` gives back the meals of the old days and cancels those of the new days.
  - `CancelLeaveRequestAsync` gives back the meals of days whose cutoff has not passed
    (`RestoreMealsCancelledByLeaveAsync`, without roles, so after the cutoff only Service Staff can restore; OVR-45).
  - Approval still runs its meal loop, which now only catches requests sent before this change. Its message says the
    meal was cancelled when the request was sent.
  - The rejection message says the days stay unexcused.
- **Attendance: the sheet's suggested status.** No attendance record is written before the Teacher saves, as before
  (BR-26).
  - `AttendanceRepository.GetActiveLeavesCoveringDateAsync` now also returns waiting (`NeedMoreInfo`) and rejected
    requests, and the request id (`LeaveIndicatorDto.AdministrativeRequestId`).
  - `AttendanceService` suggests **Vắng không phép** for a waiting or rejected request and **Vắng có phép** for an
    approved one, with a remark that names the request (`SuggestedStatusForLeave`, `SuggestedRemarksForLeave`).
  - Only an approved request is linked to an excused record.
- **Attendance sheet (phone):**
  - The leave badge (`LeaveBadge`) is a button, "Đơn chờ duyệt", "Đơn đã duyệt" or "Đơn không duyệt". It opens
    `LeaveRequestQuickView`, a dialog on the same page with the dates, session, reason, lunch, sender, review notes and
    attachments.
  - `useAttendanceSheet` keeps the rows the Teacher changed in `localStorage`, per class, date and session (key
    `sawp.attendanceDraft:…`, dropped after 12 hours). A reload or a return to the page restores them, with the notice
    "Đã khôi phục điểm danh chưa lưu của N học sinh". A row is restored only while the server still has the value it had
    when the Teacher changed it, so a save made since is never overwritten. The draft is removed when the sheet is saved.
  - The save state reads "Chưa lưu điểm danh" until the sheet has been saved once. It used to read "Đã lưu khớp sổ" on a
    sheet nobody had saved, which is misleading now that absences come pre-filled.
- **Parent's leave page:**
  - The rules card shows five short points, each in its own block (`LEAVE_RULES`). It has a small icon beside the
    title instead of a large one taking up the side.
  - The lunch column describes the new timing; its nested conditions became a function.
- **After the first review (same day):**
  - The sheet's leave badge became a button that says who asked and where the request stands: "Phụ huynh xin nghỉ – Chưa
    xem xét", or "– Chờ BGH duyệt", "– Chờ bổ sung", "– Đã duyệt", "– Không duyệt". On the phone card it is a row of
    its own.
  - The popup shows the sender's phone with the new shared component `components/common/PhoneContact.tsx` (the number,
    [Chép], [Zalo]). It also has [Xử lý đơn] for the homeroom Teacher and the School Board, and no longer has the note
    about unsaved choices.
  - [Xử lý đơn] opens `/teacher/leave-requests?requestId=…&from=attendance`. The leave page now reads `requestId` (the
    notifications already linked to it this way): it shows that request first and outlined, whatever the status
    filter, and reloads it after an action. With `from=attendance` it has a [Quay lại điểm danh] button.
  - Second review: the leave button sits **in place of the remark** (desktop column "Ghi chú / Đơn nghỉ" and the phone
    card), and the sheet no longer pre-fills a remark such as "Vắng không phép, đơn … đang chờ duyệt"
    (`SuggestedRemarksForLeave` is gone). A waiting request is amber, the colour of "needs attention", not mint green.
    `PhoneContact`: the number itself is a button that calls (`tel:`), with an icon-only copy button and a [Zalo] button.
  - Third review:
    - **Its own page:** a leave request now has a page of its own, `/teacher/leave-requests/:requestId`. It shows that request
      with its actions (approve, reject, ask for more, forward), a [Quay lại] button and the request number as the title,
      without the status filters, pagination or list. It is the same component, `LeaveApprovalPage`, in its one-request
      mode. Old `?requestId=` links (notifications) open it. The earlier "pinned at the top of the list" mode is gone.
    - **Popup:** it closes with its X only ([Quay lại điểm danh] removed); [Xử lý đơn] is a full-width primary button.
    - **Clear buttons:** new classes after IBM Carbon's button guideline, in `styles/components.css`: `btn--filled` (dark
      filled secondary), `btn--icon-only` (44 px square) and `btn--zalo` (Zalo blue).
      - PhoneContact: the number is a filled button, copy is an outlined icon button, Zalo is blue.
      - The leave button has a dark border, a shadow and a colour bar on its left.
      - The attachment buttons are outlined.
  - Two texts still described the old timing and now say the meal is cancelled when the request is sent: the lunch line
    of a request on the Teacher's leave page (`teacherLunchTextOf`; it said "Tự động hủy nếu duyệt trước 08h15") and the
    rule line of the Parent's lunch page.
  - Coming back to the sheet loads it again. Going back inside the app mounts the page again. A page restored from the
    browser's back/forward cache (`pageshow` with `persisted`), or a tab shown again after at least 10 seconds hidden,
    reloads the sheet. The kept draft is put back by the same check as before.
- **Docs:**
  - `leave-flow.md` section 4.3;
  - `srs-overrides.md` OVR-74, now built;
  - `requirements-gaps.md` GAP-10.

## Tests

- **Unit tests:** `LeaveTakesEffectWhenSentTests` (9 cases):
  - submit cancels the meal; a kept lunch or an afternoon leave does not;
  - cancelling gives the meal back;
  - rejection keeps the absence and the meal cancelled;
  - the sheet suggests the right status for each request state.
  
  The leave tests got a default answer for the lunch service mock. All unit tests pass.
- **System spec:** `tests/system/specs/38_leave_takes_effect_when_sent.spec.ts` (phone, school clock moved to 07:30 of
  the next school day, set back at the end):
  - meal cancelled at submission, Vắng không phép and the link on the sheet;
  - the request opened and closed without losing a choice, and the choice restored after a reload;
  - from the sheet [Xử lý đơn], approve on the leave page, browser back: the sheet shows Vắng có phép;
  - the Parent's rules are five points; the popup's phone has [Chép] and a Zalo link.
- **Spec 08 TC_LEV_16:** now checks the meal at submission instead of at approval.

## Left open

- **No status is saved by itself:** the absence is in the records only once the Teacher saves the sheet (BR-26). A day
  nobody takes attendance for keeps no absence.
- **Withdrawal:** it still removes only the excused records that came from an approval and were never edited.
- **Cancelling after the cutoff:** a request cancelled after that day's cutoff no longer covers the day, so the sheet no
  longer suggests the absence; the meal stays cancelled.
- **Lunch re-registration:** registering lunch again for a day with a waiting request is not blocked; MSG183 blocks it
  only for an approved request.
- **Zalo link (known limitation):** `zalo.me/<the number>` only. A user cannot set another Zalo profile link; that was
  left out for lack of time (listed in `requirements-gaps.md`).
- **Child picker on phones:** the Parent's child picker is not phone friendly (GAP-09i).
