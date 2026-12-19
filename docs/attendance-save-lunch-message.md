# Where the lunch lines of the attendance save dialog come from

When a homeroom Teacher presses "Lưu" on the daily attendance sheet (`/teacher/attendance`), the confirmation dialog
"Xác nhận lưu điểm danh" shows MSG45 and then what this save does to the day's lunches, for example:

- "Hủy suất ăn hôm nay của 2 học sinh vắng có phép mới (chỉ khi còn trước giờ chốt suất ăn; …)", or
- "Lần lưu này không thay đổi suất ăn nào." when the save changes no lunch.

This page follows that text from the database to the screen, so a reader can check that it tells the truth. The rules
behind it: a lunch is cancelled only by a **new excused absence in the morning**, and only **before the lunch cutoff**
(ATT-10); a leave request cancels its lunches **when the Parent sends it** (OVR-74), so the attendance save does not
cancel them again.

## 1. Loading the sheet: which students have a lunch today

| Step | Code |
|---|---|
| The page asks for the sheet of a class, day and session | `src/pages/TeacherPortal/AttendancePage.tsx` uses `useAttendanceSheet` (`src/hooks/useAttendanceSheet.ts`), which calls `attendanceApi.getSheet` (`src/services/implementations/attendanceApi.ts`) |
| HTTP | `GET /api/attendance/classes/{classId}/sheet?date=…&session=…` (`AttendanceController`) |
| Server | `AttendanceService.GetAttendanceSheetAsync` reads the day's lunch registration of every student with `ILunchRepository.GetRegistrationsForStudentsAsync` (`Infrastructure/Repositories/LunchRepository.cs`) |
| Per student it sends | `hasLunch`: the registration exists and is active. `lunchCancelledBy`: who cancelled an inactive registration (`LunchCancellationSource`: `Parent`, `Leave`, `Attendance`, `Staff`), or empty |

A registration is cancelled with `Leave` when the Parent sends a leave request: `LeaveRequestService` calls
`LunchService.CancelMealForLeaveAsync` for each school day of the request whose lunch cutoff has not passed, unless the
request keeps the lunch (`LeaveCancelsLunch`: a morning leave with "Vẫn giữ suất ăn bán trú").

## 2. Marking: the draft

The Teacher's marks are a draft in the browser (`useAttendanceSheet`, `draft[studentId]`), kept in local storage until
saved. A student with a leave request starts with the status the request suggests (OVR-74).

## 3. Pressing "Lưu": the dialog

| Step | Code |
|---|---|
| The button | `handleSaveClick` in `AttendancePage.tsx` refuses a sheet with unmarked students, then opens the `ConfirmDialog` "Xác nhận lưu điểm danh" |
| The counts | `impact` in `useAttendanceSheet.ts` compares each student's draft status with the saved status (`entry.status`) and reads `hasLunch` and `lunchCancelledBy` |
| The lines | `SaveLunchImpact` in `AttendancePage.tsx` writes one line per count above zero, or "Lần lưu này không thay đổi suất ăn nào." when every count is zero |

The counts (morning session only, except the first):

| Count | A student is counted when | Line in the dialog |
|---|---|---|
| `cancelledByLeave` | the draft says excused absent and the lunch was cancelled by a leave request | "N học sinh nghỉ theo đơn xin nghỉ: suất ăn đã được hủy khi phụ huynh gửi đơn." |
| `lunchToCancel` | the save changes the status to excused absent and the lunch is active | "Hủy suất ăn hôm nay của N học sinh vắng có phép mới …" |
| `lunchToRestore` | the save changes excused absent to present or late, and this sheet had cancelled the lunch | "Trả lại suất ăn của N học sinh không còn vắng có phép …" |
| `attendingDespiteLeave` | the save changes the status to present or late and the lunch was cancelled by a leave request | "N học sinh có đơn xin nghỉ nhưng đi học: suất ăn đã hủy theo đơn không tự được trả lại." |

So "Lần lưu này không thay đổi suất ăn nào." is shown when no student falls into any of these rows, for example a save
that only changes remarks, an afternoon save, or a morning save where every absent student already had no lunch.

## 4. Confirming: what the server actually does

| Step | Code |
|---|---|
| HTTP | `PUT /api/attendance/classes/{classId}/sheet` (`attendanceApi.submitSheet`) |
| Server | `AttendanceService.RecordDailyAttendanceAsync`, the part commented "LunchAdjust" |
| Cancel | For each student newly excused in the morning with an active lunch: before the cutoff (`LunchServiceDay.CutoffTime`, else `LunchCutoff` in the settings) and while the kitchen's day is not locked, the registration becomes inactive with source `Attendance` (`LunchDeductedCount`); otherwise a warning says the kitchen has closed the count |
| Restore | For each student changed to present or late: a lunch this sheet cancelled is given back before the cutoff (`LunchRestoredCount`); a lunch cancelled by a leave request is not given back, and a warning names the student |
| Result | `lunchDeductedCount`, `lunchRestoredCount` and `warnings` are shown in the result panel under the sheet and as toasts (`AttendancePage.tsx`, `handleConfirm`) |

The dialog is a forecast; the result panel is what happened. They differ only when the cutoff passes or the kitchen locks
the day between opening the dialog and confirming it, which the dialog's wording ("chỉ khi còn trước giờ chốt suất ăn")
already says.

## Kept in step

The counts of step 3 mirror the rules of step 4. Whoever changes "LunchAdjust" in `AttendanceService` changes `impact` in
`useAttendanceSheet.ts` and the lines of `SaveLunchImpact` in the same change, and updates this page.
