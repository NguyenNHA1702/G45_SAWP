# Requirements gaps: what the app still has to do for the SRS

What the app does not do yet, compared with the SRS as submitted on 14/12/2026 (Report 3, use cases UC-01 to UC-59). It
was found by checking the code of 15/12/2026 against every use case and against section 4.2 (messages). Each gap is
work to do later, one change at a time.

- Code to remove (unused endpoints, dead files, old fallbacks) is a separate list: [cleanup-backlog.md](cleanup-backlog.md).
- The decisions cited (OVR-xx) are explained in [srs-overrides.md](srs-overrides.md).

## How to work on a gap

1. **Read first:** the use case in the SRS, and the decision it cites in `srs-overrides.md`.
2. **Then check the code again:** another change may have closed the gap or moved the code.
3. **One gap per change:**
   - a branch and a change note (`change_notes/`, see its README);
   - unit tests, and a system spec when the user can see the change;
   - the decision's "Code:" note in `srs-overrides.md` updated.
4. **Update this file:** set the gap's **Status** (`Open`, `In progress`, `Built (branch …)`, `Merged`). Keep the row.
   A gap that turns out to need a decision is marked `Decision needed` and waits for the team.
5. **Leave the reports alone:** the reports are final, so the app changes only toward what they say. Do not change a
   requirement to fit the code. If the code cannot do what the SRS says, raise it with the team.

Size: S = under half a day, M = one or two days, L = more.

## Overview

| # | Gap | Use case / rule | Size | Status |
|---|---|---|---|---|
| GAP-01 | Several guardians per student, with a calling order and one managing guardian | UC-11, UC-07, BR-76; OVR-12, OVR-37 | L | Open |
| GAP-02 | Class import: one mode, ASCII sheet names, values checked as typed | UC-21, BR-77; OVR-53, OVR-56, OVR-73 | M | Built (branch `feature/class-import-one-mode`) |
| GAP-03 | Class import with many warnings: warnings per row, a summary, one tick per kind | UC-21 steps 2–4, BR-79; OVR-23, OVR-53 | M | Open |
| GAP-04 | Parents are not told when a day's lunch cutoff moves earlier (MSG339) | UC-33, BR-28; OVR-59 | M | Open |
| GAP-05 | A school year cannot be edited (name, dates) | UC-15 | S–M | Open |
| GAP-06 | Messages: retired MSG31/MSG32 still shown; some texts only inline | Section 4.2 | S–M | Open |
| GAP-07 | Free text of requests is stored with its spaces changed | OVR-55 | S | Open |
| GAP-08 | Demo data: guardians and students without an address | OVR-15 | S | Open |
| GAP-09 | Screen layout faults found in the user guide review | UI guidelines | S each | Open |
| GAP-10 | A leave request takes effect when it is sent; quick link to it on the attendance sheet | UC-22, UC-26–UC-28; OVR-74 | L | Open |

## GAP-01 Several guardians per student

- **SRS:**
  - UC-11 links several guardians to a student. Each has a relationship and a calling order (order 1 is the primary
    contact), and at most one of them is marked [Quản lý trên ứng dụng].
  - Office Staff can change the calling order ([Đặt làm liên hệ chính]) and move the managing mark to another guardian,
    after a confirmation. The previous managing account stops seeing the student at once (BR-76).
  - The other guardians are contacts for the school: the homeroom Teacher sees them (UC-07, UC-19), but they do not see
    the student in the app.
- **App today:**
  - The data model is ready: `StudentGuardian.ContactOrder` and `ManagesInApp` exist, and every "is this the Parent's
    child" check goes through `Core/Common/ParentScope.cs` (OVR-12 step 1).
  - But `StudentService` refuses a second guardian with "Mỗi học sinh chỉ được liên kết tối đa 1 người giám hộ.", so
    the guardian section shows one guardian only.
- **To build:**
  - Remove the one-guardian limit.
  - The guardian section of the student page: a list with the calling order, [Đặt làm liên hệ chính] and the move of
    [Quản lý trên ứng dụng] with its confirmation and audit entry.
  - The contacts on the Teacher's roster and student view.
  - Checks when creating Parent accounts (UC-14): only the managing guardian is eligible.
  - The student import's guardian columns stay "primary guardian" only, unless the team decides otherwise.
- **Tests:**
  - Unit tests for the order, the unique manager and the move of the mark.
  - System specs: Office Staff link two guardians and move the mark; the old Parent account loses the student; the
    Teacher sees both contacts.

## GAP-02 Class import: one mode, ASCII sheet names, values checked as typed

Built on branch `feature/class-import-one-mode`; see change note `2026-12-15_07-08_class-import-one-mode.md`. Set to
`Merged` when the branch is merged.

## GAP-03 Class import with many warnings

- **SRS:**
  - UC-21 step 2 shows as warnings:
    - a student whose age differs from the standard age of the class's grade (MSG99, MSG324, BR-79);
    - a class larger than its capacity;
    - a class without students.
  - Step 4: "Office Staff acknowledge any warnings and confirm the import".
- **Where the age comes from:**
  - The file has no date of birth. The age is computed from the stored date of birth of the student record:
    `StudentAgeRule.AgeInSchoolYear`, the start year of the Draft school year minus the year of birth.
  - So every age warning means that a stored date of birth does not fit the grade the file puts the student in. It is
    fixed in the file (wrong class) or in the student record (wrong date of birth), never by the tick box.
- **Problem:** measured with 500 age warnings, the preview takes about 0.1 s and the import works. The server is fine.
  What does not work for Office Staff:
  - The dialog lists every warning in one list without a height limit, so 500 sentences push the tick box and the
    confirm button far down.
  - The "check result" file does not say which row has which warning. A row only gets the note "Kiểm tra: chỉ nhập khi
    đã đánh dấu kiểm tra các cảnh báo.", and no cell is marked. The student import, by contrast, adds each age warning
    to its row and marks the date-of-birth cell.
  - One tick box covers two different checks: ages against the school's records, and class sizes.
- **To build:**
  1. Add each warning to its row as a Warning message, so the check file lists and marks it:
     - an age warning on the student row, column "Student code";
     - a capacity or empty-class warning on the class row, column "Class name".
  2. In the dialog, show counts per kind ("500 cảnh báo về độ tuổi, 1 lớp chưa có học sinh"), with the full list in a
     scroll box and a pointer to [Tải kết quả kiểm tra].
  3. One tick box per kind (ages, classes), each naming its count, as the student update import does with its two
     boxes. The API checks each acknowledgement.
  4. `ClassImporter.ValidateStudentRows` passes `DateTime.UtcNow` to `StudentAgeRule.StartYearOf`; take "today" from
     `ISchoolClock` instead (see `dev-clock.md`).
- **Not needed:**
  - A tick per single warning: with many warnings it becomes clicking without reading.
  - A smaller audit entry: for 500 warnings it is about 184 KB in an `nvarchar(max)` column, which is acceptable.
  - Class assignment's warning list: one assignment covers at most one class, so the list stays short.
- **Tests:**
  - Unit tests: a warning on its row with its column; both acknowledgements are required.
  - Spec 14: the check file holds the warning texts; the two boxes.

## GAP-04 Parents are not told when the lunch cutoff moves earlier

- **SRS:** UC-33 step 4. When Service Staff move the cutoff of a day earlier, and that day's current cutoff has not
  passed yet, every Parent account that manages an active student is notified with MSG339 ("Giờ chốt đăng ký bán trú
  thay đổi …").
- **App today:** `LunchService.UpsertServiceDaysAsync` saves the new cutoff and sends nothing. MSG339 is missing from
  `SystemMessages.cs` and `messages.ts`.
- **To build:**
  - Compare the old and new cutoff of each day in the saved range. Notify only when the cutoff moves earlier and the old
    cutoff has not passed (school clock).
  - Recipients come from `ParentScope`: the managing guardians of active students. Send one notification per Parent,
    not one per child.
  - Add MSG339 to both message lists with the SRS text (ASCII placeholders).
- **Tests:**
  - Unit tests: earlier, later, already passed, a range of days, no duplicate notification for siblings.
  - System spec with the dev clock.

## GAP-05 A school year cannot be edited

- **SRS:** UC-15 "creates, activates, updates, and archives school-year records"; "System saves changes and records an
  audit entry".
- **App today:**
  - Built: create, activate (which archives the previous year), and discard a Draft year (`ClassService`, audit actions
    `SCHOOL_YEAR_CREATE`, `SCHOOL_YEAR_ACTIVATE`, `SCHOOL_YEAR_DELETE`).
  - Missing: an endpoint or screen to change a year's name or dates.
- **To build:**
  - `PUT classes/school-years/{id}` for Office Staff, with an "edit" action on the year.
  - Rules to agree with the SRS text before building: which fields may change in which state (Draft, Active,
    Archived), and the date checks (start before end, no overlap with another year).
  - Audit action `SCHOOL_YEAR_UPDATE` with old and new values.
- **Tests:** unit tests per state; a small system spec.

## GAP-06 Messages

- **Retired messages still shown:**
  - `RequestWorkflowEngine.StaffRejectRequestAsync` answers with MSG32 and `ProcessBoardDecisionAsync` with MSG31 /
    MSG32. Section 4.2 has retired MSG31 to MSG33.
  - Use the messages the use cases name instead: for example MSG225 "Đã từ chối đơn thành công!" when Office Staff
    reject (UC-38, UC-42), and the Board's decision messages of UC-39 and UC-43 (MSG238 for an approved and issued
    document).
  - Update the tests that check the texts.
- **Texts written inline instead of in the message list:**
  - MSG320 to MSG322 (person names, `StudentValidationHelper`);
  - MSG329 to MSG331 (attendance unlock, `AttendanceService`);
  - MSG333 to MSG335 (weekly evaluation, `EContactBookService`).
  
  The users see the right texts. Move them into `SystemMessages.cs` and `messages.ts` and use them from there.
- **Texts in the list that differ from section 4.2:**
  - MSG67: the app shows the 4.2 text "Đã gửi thông báo tới {n} người nhận.", but the list entry is older.
  - MSG103 and MSG202: same situation.
  
  Correct the list entries.
- **Retired messages still in the lists:** see cleanup-backlog B21.

## GAP-07 Free text of requests stored as typed

- **Decision:** OVR-55: the text of an Other Request is checked as typed and stored unchanged.
- **App today:** `RequestWorkflowEngine` stores the title and content of an Other Request, the purpose of a document
  request and the reason of a class transfer after `TextValidationHelper.NormalizeWhitespace`, which changes the
  spaces inside the text.
- **To build:** trim only (leading and trailing spaces), in the submit and edit paths, then check the length as typed.
  Unit tests for both paths.

## GAP-08 Demo data: addresses

- **Decision:** OVR-15: a student always has a guardian with a name, a relationship, an address and a phone or email.
- **Data today:** on 10/12/2026 the demo database had 22 guardian records and 58 students without an address.
- **To build:** fill the missing addresses in the demo seed (`Infrastructure/Data/SeedData/demo-data.yaml` and the
  seeding code) so a fresh demo database follows OVR-15. Count again first.

## GAP-09 Screen layout faults

Found while taking the screenshots for the user guide. Each one is a small change under [ui-guidelines.md](ui-guidelines.md).

| # | Screen | Fault |
|---|---|---|
| GAP-09a | Personal profile, list of children (`ProfilePage.tsx`) | Six columns in half the page: names wrap word by word and the last column is cut, on computers and phones. Use cards on narrow widths, or name and code in one column |
| GAP-09b | Parent lunch calendar (`ParentLunchPage.tsx`) | The child selector beside the month has a frame inside a frame and is cut at the bottom |
| GAP-09c | Top bar on phones | The child selector runs under the notification bell |
| GAP-09d | Contact book on phones (`EContactBookPage.tsx`) | The third tab "Tổng quan hôm nay" is cut at the right edge |
| GAP-09e | Administrative requests, Office Staff | The student column is too narrow: code, class and parent wrap over many lines below about 1500 px |
| GAP-09f | Account management (`UsersManagementPage.tsx`) | Up to six buttons per row; keep one or two and move the others to a detail view or a "more" menu |
| GAP-09g | Staff list (`StaffListPage.tsx`) | A row cannot be opened; there is no detail view |
| GAP-09h | Admin parent accounts table | The table scrolls without a focusable wrapper, so it cannot be scrolled with the keyboard (spec 23 fails on larger data) |

## Not gaps

- **MSG347 and MSG348** (guardian data that differs from the stored record, OVR-67) are built but not yet in section 4.2
  of the SRS. This is a document gap; the app needs no change.

## GAP-10 A leave request takes effect when it is sent

- **Decision:** OVR-74, decided by the supervisor on 15/12/2026. The submitted SRS still says "at approval" and is changed
  in its next update; build to OVR-74.
- **Rule:**
  - **When a Parent sends a leave request** (UC-26):
    - each school day it covers is marked **Vắng không phép** for its session(s);
    - the meal of each day is cancelled before that day's cutoff, unless [Vẫn giữ suất ăn bán trú] is ticked.
  - **Approval** (UC-27, UC-28) turns those days into **Vắng có phép**.
  - **Rejection** leaves them Vắng không phép, and the meal stays cancelled.
  - **Cancelling or withdrawing** the request before a day's cutoff undoes that day: the automatic absence is removed and
    the meal restored. After the cutoff nothing changes.
  - **On the day**, the homeroom Teacher can still change the status to Có mặt (the child came) before saving.
- **App today:**
  - `LeaveRequestService.ReviewLeaveRequestAsync` creates Vắng có phép and calls `LunchService.CancelMealForLeaveAsync`
    only on approval.
  - `SubmitLeaveRequestAsync` changes no attendance and no meal.
  - Withdrawal already removes the automatic Vắng có phép and restores a meal cancelled by the leave; see `leave-flow.md`
    4.2.
- **To build (backend):**
  - Move the sync to submission: create the absence records (unexcused, marked as coming from the leave request) and
    cancel the meals.
  - Approval updates the records to excused; rejection keeps them.
  - Cancel and withdraw remove the records the leave created and restore the meals, for days whose cutoff has not passed.
  - A status the Teacher already saved (Có mặt, Đi muộn) is never overwritten; the Teacher is warned instead, as today.
  - Editing a request that is waiting (dates or session changed) moves the records and meals with it.
  - Update the Parent and Teacher messages that say the meal is cancelled "when the request is approved".
- **To build (attendance sheet, used on a phone):**
  - The leave badge of a student becomes a link that opens the request in a sheet or dialog on the same page: dates,
    session, reason, attachments and status.
  - Opening it must not lose the statuses the Teacher has chosen but not saved. Also keep these statuses as a draft in
    the browser, per class, date and session, so that leaving the page (or the phone reloading it) and coming back
    restores them. Clear the draft when the sheet is saved.
  - Check at 360 × 640 (`ui-guidelines.md`, phone tier).
- **Tests:**
  - Unit tests for submit, approve, reject, cancel, withdraw and edit: attendance and meal each time, before and after
    the cutoff (school clock).
  - System specs:
    - a Parent sends a request and the Teacher's sheet shows Vắng không phép with the link;
    - the Teacher opens the request, closes it, and the other students' choices are still there;
    - the Teacher reloads the page and the draft is restored;
    - an approval turns the absence into Vắng có phép.
