# Cleanup backlog: code that can be removed

A list of leftovers found in the app on 15/12/2026 that can be removed: endpoints and API client functions that nothing
calls, code kept for old Excel templates, unused service and repository methods, duplicate DTO fields, unused constants
and messages, and dead frontend files. Each item was checked before it was listed (see "How the items were checked").

## How to work on an item

- **One item per change** (one branch, one pull request), unless an item says it goes with another. Add a change note in
  [change_notes/](change_notes/README.md) as for any change to the app.
- **Check again before removing.** The list describes the code of 15/12/2026; line numbers move. Search the name or URL
  once more in the backend, the frontend and the unit tests (`SAWP.Backend/Tests`). If something new uses it, leave it and
  say so in this file.
- **Update the tests** that use the removed code in the same change: delete the unit tests of a removed method (the item
  says which).
- **Items marked "Decision needed"** are not removed until the team agrees; write the decision here.
- **Reports:** a few items are named in a final report (Report 4 back-end package diagram, Report 5.1 unit tests). The
  item says so. Ask the owner of that report ([documents-status.md](documents-status.md)) before removing it.
- When an item is done, set its status to "Done (dd/MM/yyyy)" and name the change note. Do not delete the row.

Size: **S** = under about 50 lines in one or two files; **M** = a few files or up to about 300 lines, with tests to
update; **L** = a pattern across many files.

Paths are relative to `SAWP.Backend/` (backend) or `sawp-frontend/src/` (frontend).

## 1. Backend API

| # | Where | What it is | Why it can go | Action | Size | Status |
|---|---|---|---|---|---|---|
| B1 | `API/Controllers/ReportsController.cs` (whole file) | `ReportsController`: 6 GET endpoints under `/api/reports` | No frontend client or demo seed calls `/api/reports`. Each endpoint only re-wraps a service method that another endpoint already serves to the UI (`attendance/classes/{id}/summary` and `…/matrix`, `lunch/report`, `lunch/headcount`, `requests/statistics`). [system-parts.md](system-parts.md) (part 16) already notes that no screen calls it. Named in the Report 4 back-end package diagram and in [DEVELOPER_GUIDE.md](DEVELOPER_GUIDE.md). | Remove; update `system-parts.md` and `DEVELOPER_GUIDE.md`. Ask the Report 4 owner first. | M | Open |
| B2 | `RequestsController.GetOfficeRequests` (`GET requests/office`); `RequestWorkflowEngine.GetOfficeStaffRequestsAsync` | The unpaged Office Staff request list | The UI uses `requests/office/paged`. The only client is `getOfficeRequests` (F3), which nothing calls. Unit tests in `RequestWorkflowEngineTests` (listed in Report 5.1). | Remove the endpoint, the method, its interface entry and its unit tests. | M | Open |
| B3 | `RequestsController.GetBoardRequests` (`GET requests/board`); `RequestWorkflowEngine.GetSchoolBoardRequestsAsync` | The unpaged School Board request list | As B2: the UI uses `requests/board/paged`; the client `getBoardRequests` is unused (F3). Unit tests listed in Report 5.1. | Remove with its tests. | M | Open |
| B4 | `RequestsController.GetStatistics` (`GET requests/statistics`); `RequestWorkflowEngine.GetRequestStatisticsAsync` | Request statistics | The client `getStatistics` is unused (F3); the only other caller is `ReportsController` (B1). The office page takes its counts from the `stats` of the paged list. No tests. | Remove with or after B1. | S | Open |
| B5 | `RequestsController.GetMyRequests` (`GET requests/my-requests`); `RequestWorkflowEngine.GetMyRequestsAsync` | The unpaged Parent request list | The Parent page uses `my-requests/paged`; the client `getMyRequests` is unused (F3). No screen uses it. Unit tests listed in Report 5.1. | Move the two system-test uses to `my-requests/paged`, then remove the endpoint, the method and its tests. | S | Open |
| B6 | `GuardiansController.GetChildDashboard` (`GET guardians/my-children/{id}/dashboard`); `GuardianService.GetChildDashboardAsync`; `ChildDashboardDto` | A Parent "child dashboard" endpoint | The client `getChildDashboard` (F4) is called nowhere; no seed either. Unit tests in `GuardianServiceTests` (listed in Report 5.1). | Remove the endpoint, the method, the DTO, the client function and the tests. | M | Open |
| B7 | `LunchController.GetMealHeadcount` (`GET lunch/headcount`); `LunchService.GetMealHeadcountAsync`; `MealHeadcountDto` | Daily meal headcount | No frontend client: the meal board uses `lunch/live-board`. No screen reads it. Also used by `ReportsController` (B1). Unit tests listed in Report 5.1. | Remove the endpoint, the method, the DTO (and its row in the lunch DTO test `OVR14_LunchDtos_…`) and the tests. | M | Open |
| B8 | `StudentsController.ActivateStudent` (`POST students/{id}/activate`); `StudentService.ActivateStudentAsync`; `AuditActions.StudentActivate`; the button "Kích hoạt hồ sơ (Active)" in `components/students/StudentDetailModal.tsx`; `"Draft"` in the status filter of `StudentService` | Activating a student record | **Decision needed.** This is not dead code: the student detail popup shows the button for every student whose status is not `Active`. But the SRS retires MSG94 because a student record is created with its primary guardian, so there is no Draft record to activate (UC-08 Create Student Record). Nothing creates a `Draft` student. As built, the button also sets an `Inactive` or `Archived` student back to `Active`, which no rule allows. | Remove the button, the endpoint, the method, the audit action and `"Draft"`, unless the team names a use case that needs them. | M | Open |

## 2. Services, repositories and code for old templates

| # | Where | What it is | Why it can go | Action | Size | Status |
|---|---|---|---|---|---|---|
| B9 | `StudentImporter.FormerHeaders`; the `formerHeaders` parameter of `ImportTemplateHeader.Check` | Column headers of the student template from before OVR-15 that are still accepted | Code kept only so that files made from an old template still import. This is the kind of compatibility code already removed from the class import. Only `StudentImporter` passes it. Only the unit test `OVR15_ParseExcel_FileFromTheFormerTemplate_StillAccepted` relies on it. | Remove the array, the parameter and the test, or change the test to "a former header is refused". | S | Open |
| B10 | `StudentImporter.ParseExcelAsync`, the check for a "CCCD" / "CMND" column | Special refusal of an old student template that still has the guardian ID card column (OVR-11) | The header check that follows it (`ImportTemplateHeader.Check`) refuses such a file anyway, with "Cột G … không có trong mẫu". Test: `Rule_ParseExcel_OldTemplateWithIdNumberColumn_RefusedWithReason`. | **Decision needed** (with B11): remove it and change the test to expect the header message, unless the team wants to keep the "old template" wording. | S | Open |
| B11 | `StaffImporter`: `FormerUsernameHeader`, `HasFormerUsernameColumn` and the check that calls it | Special refusal of an old staff template that still has the "Tên đăng nhập" column (OVR-09) | As B10: `ImportTemplateHeader.Check` already refuses any column that is not in the template. Test: `OVR09_Preview_FileWithTheFormerUsernameColumn_RefusedWithTheReason`. | Same decision as B10. | S | Open |
| B12 | `ResolveDuplicateStudentDto` (`ResolutionAction`, `NewStudentData`, `ExistingStudentId`); `StudentService.ResolveDuplicateAsync`; `types/student.types.ts`; `components/students/DuplicateResolveModal.tsx` | Duplicate fields in the request that resolves a duplicate student | The only client sends both fields of each pair with the same value (`action` and `resolutionAction`, `profileData` and `newStudentData`), and always sends `studentCode`. The service reads `Action ?? ResolutionAction ?? "Merge"` and `ProfileData ?? NewStudentData`. The unit tests set only `Action`, `ProfileData` and `StudentCode`. | Remove `ResolutionAction`, `NewStudentData` and the `ExistingStudentId` fallback on both sides. | S | Open |
| B13 | `IRequestWorkflowEngine.ProcessRequestAsync` (commented "Legacy fallback"); `RequestWorkflowEngine.ProcessRequestAsync`; `ProcessRequestDto` | An old way to process a request | No controller or service calls it. Only its unit tests use it (listed in Report 5.1). | Remove it and its tests; rename the region "Legacy & Helper Methods" to "Helper Methods". | S | Done |
| B14 | `IAuditService.GetAuditLogsPagedAsync` and its implementation | Paged audit log read | No caller and no test. The audit log page uses another method through `SystemController`. | Remove. | S | Open |
| B15 | `ISchoolCalendarService.IsSchoolDayAsync` and its implementation | School-day check | No caller and no test. | Remove. | S | Open |
| B16 | `IClassRepository.GetClassRosterDtoAsync`, `ILunchRepository.GetDailyRegistrationsAsync`, `IStudentRepository.GetStudentsByClassIdAsync`, `INotificationRepository.GetExistingKeysAsync`, and their implementations | Repository methods | No service or controller calls them. `GetExistingKeysAsync` appears only in a mock set-up in `AttendanceServiceTests`, which can go with it. | Remove all four. | S | Open |
| B17 | `IClassRepository` (8 members) and `IStudentRepository` (2 members) | Default bodies `=> Task.FromResult<…>(null)` on interface members | A missing implementation would compile and silently return null. The repositories implement every member, and the tests use Moq, which needs no default. | Remove the default bodies and keep the declarations. Low priority. | S | Open |
| B18 | `IStudentImporter.ParseExcelAsync(Stream, CancellationToken)` and its implementation | Overload without an import mode | The controller always passes the mode; only `StudentImporterTests` call the short form. | Remove; pass `ImportModes.New` in the tests. | S | Open |
| B19 | `API/Middlewares/DataScopeFilter.cs` | An action filter whose body only calls `next()` | Never registered or used as an attribute. | Delete the file. | S | Done (20/12/2026, [2026-12-20_03-26_remove-data-scope-filter](change_notes/2026-12-20_03-26_remove-data-scope-filter.md)) |
| B25 | `API/Middlewares/JwtMiddleware.cs` | A middleware that reads the bearer token without checking it and puts the user id into `HttpContext.Items["UserId"]` | Never registered in `Program.cs` (authentication runs in the JwtBearer handler), and nothing reads `Items["UserId"]`. If it were registered, it would trust the user id of any token, signed or not. Drawn in the Report 4 back-end package diagram (Figure 1.2.2); the report is final. | Delete the file and its line in [DEVELOPER_GUIDE.md](DEVELOPER_GUIDE.md). | S | Done (20/12/2026, [2026-12-20_01-44_remove-jwt-middleware](change_notes/2026-12-20_01-44_remove-jwt-middleware.md)) |

## 3. Constants and messages

| # | Where | What it is | Why it can go | Action | Size | Status |
|---|---|---|---|---|---|---|
| B20 | `Core/Constants/SystemMessages.cs` | 62 alias names such as `MSG01_RequiredOrInvalidInput = MSG01` | None of the 62 names is used in the backend, the frontend or any test; the code always writes `SystemMessages.MSGxx`. | Delete the alias lines. | S | Open |
| B21 | `SystemMessages.cs` (the constants and their entries in `All`); `constants/messages.ts` | Messages MSG17, MSG33, MSG88, MSG94, MSG117, MSG285 and MSG286 | Section 4.2 of the SRS marks them "Not used / Retired" (e.g. MSG17: no class timetables; MSG286: no administrator password reset). No code uses them. MSG94 goes with B8. | Remove from both catalogues and from `All`; update the ranges in the header comments of both files. | S | Open |
| B22 | `RequestWorkflowEngine` (uses of `MSG31` and `MSG32`) | Retired messages that are still returned | Not a removal but a related gap: section 4.2 of the SRS retires MSG31 and MSG32, because each request use case (UC-38 to UC-43) names its own messages. | Replace them with the messages of those use cases in a separate change. | M | Open |
| B23 | `SystemMessages.cs` and `constants/messages.ts` compared with the places that show the messages | About 150 messages whose text is typed out again where it is used, while the constant is not used | A rough text search found a copy of the message text in the code for about 150 of the 316 messages (e.g. MSG68-MSG78, MSG140-MSG318). Two copies of a text can drift apart, and the text must match the SRS exactly. | Keep the catalogues. Replace the copies with the constants, one area per change. Not urgent. | L | Open |
| B24 | `SAWP.Backend/package-lock.json` | An empty npm lock file (`"packages": {}`) | There is no `package.json` and no npm use in the backend. | Delete. | S | Open |

## 4. Frontend

| # | Where | What it is | Why it can go | Action | Size | Status |
|---|---|---|---|---|---|---|
| F1 | `components/common/NotificationBell.tsx` | `NotificationBell` component | No file imports it. | Delete. | S | Open |
| F2 | `App.css` | The Vite starter stylesheet (`.counter`, logo styles) | No file imports it, and `index.html` does not link it. | Delete. | S | Open |
| F3 | `services/implementations/administrativeRequestApi.ts` and `services/contracts/IAdministrativeRequestApi.ts`: `getMyRequests`, `getRequestDetail`, `getOfficeRequests`, `getBoardRequests`, `getStatistics` | API client functions | Nothing outside `services/` calls them; the pages use the paged functions. | Delete them. Their endpoints go with B2-B5. `GET requests/{id}` stays: it is part of the API. | S | Open |
| F4 | `services/implementations/guardianApi.ts`: `getChildDashboard` | API client function | Never called. | Delete with B6. | S | Open |
| F5 | `services/implementations/authApi.ts` and `services/contracts/IAuthApi.ts`: `getMe` | API client function | Never called. The endpoint `auth/me` stays: it is part of the API and checks a token. | Delete the client function only. | S | Open |
| F6 | `services/implementations/classApi.ts`: `getClassDetails` | API client function | Never called. `GET classes/{id}` stays: it is part of the API. | Delete the client function only. | S | Open |
| F7 | `services/implementations/leaveRequestApi.ts`: `getDetails` | API client function | Never called. `GET leaverequests/{id}` stays: it is part of the API. | Delete the client function only. | S | Open |
| F8 | `services/implementations/adminApi.ts` and `services/contracts/IAdminApi.ts`: `upsertCalendarDay` | API client function | Never called; the school calendar page saves through `upsertCalendarRange`. `PUT admin/calendar/day` stays: the demo seed uses it. | Delete the client function only. | S | Open |
| F9 | `ToggleReactionDto` (`types/contactBook.types.ts`), `UnlockMealDayPayload` (`types/lunch.types.ts`), `StaffRejectRequest` (`types/request.types.ts`), `SystemMessageCode` (`constants/messages.ts`), `isMeaningfulText` (`utils/textValidation.ts`) | Exported types and one function | Each name appears only where it is declared. | Delete. | S | Open |
| F10 | `utils/date.ts`: `formatViDate`, `formatDateDDMMYYYY` (gives `19-10-2026`), `formatDDMMYYYY`; `constants/lunch.ts`: `formatDateDDMMYYYY` (gives `19/10/2026`); local copies `formatViDate` in `components/attendance/StudentAttendanceDetailView.tsx` and `formatDashDate` in `pages/TeacherPortal/AttendancePage.tsx` and `components/attendance/AbsenceFollowUpPanel.tsx` | Seven helpers that turn `yyyy-MM-dd` into a day/month/year text | They do the same job with different separators and null handling. Two of them share the name `formatDateDDMMYYYY` but give different output: 3 files import the one in `utils/date.ts`, 7 the one in `constants/lunch.ts`. | Merge them into one helper per date format in `utils/date.ts`, and move the lunch one out of `constants/`. | M | Open |
| F11 | `services/contracts/` (6 files) | Interfaces `IAdminApi`, `IAdministrativeRequestApi`, `IAttendanceApi`, `IAuthApi`, `INotificationApi`, `ISystemApi` | Each has exactly one implementation and no other user, and the other 8 API clients have none, so every signature is written twice. | Optional: delete the contracts. Low priority. | M | Open |
| F12 | `apiErrorText` in `components/admin/StaffImportModal.tsx`; `showApiError` in `pages/AdminPortal/UsersManagementPage.tsx` | Local helpers that pick the first error of an API response | `utils/apiError.ts` (`asApiError`) and `utils/errorToast.tsx` (`toastErrors`) already do this. | Use the shared helpers. Low priority. | S | Open |

## Checked and kept

These look unused at first sight but are needed:

- **Leave status history fallback** (`LeaveRequestService`, "Fallback cho dữ liệu seed chưa có AuditLog"): the seed
  data has leave requests without audit entries.
- **Dev clock** (`DevClockController`, including its two reset routes): see [dev-clock.md](dev-clock.md).
- **`ChangeTemporaryPasswordPage` and `MustChangePassword`:** the first System Administrator password, set by the
  deployment operator, must be changed (OVR-24). This is not the removed administrator password reset (OVR-40).
- **Enum values that the C# code never names** (e.g. `ContactChannel.InPerson`, `DishCategory.Dessert`,
  `SmtpSecurity.Auto`): the client or the configuration sends them as values.
- **Attachment download endpoints** (`…/attachment-file` of the contact book, leave requests and requests): no client
  function calls them by name, but the stored attachment URLs point to them.
- **`GET api/clock`:** used by `utils/date.ts`.
- **Messages with no use in the code** (about 55, e.g. MSG13, MSG37, MSG67, MSG84, MSG148, MSG293): most are notification
  or confirmation texts of the SRS that the code writes inline or has not built yet. A requirement that is not built is a
  gap, not something to remove.
- **EF configurations, extension classes, `[VietnameseText]` and `NfcStringJsonConverter`:** used through reflection,
  attributes or extension calls.
- **Removed features:** the code was searched for traces of removed features (room, meal types, quota, waiting list,
  role permissions, temporary passwords, guardian ID number, username, timetable, class schedule, incidents, system
  settings, reference data, notification templates). Apart from B10, B11 and B21, the only hits are the tests that check
  these features stay out, and the mail server login. No blocks of commented-out code were found.

## Found while checking, not cleanup

- `docs/demo/seed_demo_via_api.py` saves holidays and make-up days with `PUT /Admin/calendar/day` signed in as the System
  Administrator. Since OVR-19 only Office Staff may do this (the API refuses the System Administrator), so this step of the demo seed
  probably fails.
- `UI_Prompt.txt` at the root of the repository: check whether it is still needed.

## How the items were checked

- **Endpoints:** every route of every controller (from the `[Route]` and `[Http…]` attributes) was compared with every URL
  in `sawp-frontend/src/services/`, the demo seed and `deploy/`.
- **Methods, classes, constants, enum values:** each name was searched as a whole word in the backend (without `obj/`,
  `bin/` and `Migrations/`), the frontend and the tests. A name used only by unit tests counts as
  unused; the item says which tests.
- **Frontend files and exports:** the import graph of `src/` (files that no other file imports) and a search for every
  exported name outside its own file.
- **Messages:** each constant and alias was searched in the backend, the frontend and the tests, and compared with the
  "Not used" rows of section 4.2 of the SRS.
- **Not checked:** the class import (`ClassImporter`, `ImportClassAssignmentsModal`), which was being cleaned up at the
  same time. Migrations are records and are never cleanup items.
