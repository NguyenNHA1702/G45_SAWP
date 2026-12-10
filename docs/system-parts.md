# System parts – who knows which path (UI → database)

The system split into parts, so each team member can own some of them and explain them end to end when the review
board asks: **UI → UI code → API call → controller → service → database**. Every part lists where each layer lives.
Owners are to be agreed in the team meeting; until then the column is empty.

What "owning a part" means:

- You can demo it and answer "where is this in the code?" for every layer, from the button to the table.
- You know its use cases, business rules and messages in the SRS, and the `OVR-xx` decisions it follows
  ([srs-overrides.md](srs-overrides.md)).
- Changes to it go through you (review of the pull request), and you keep its tests passing.
- The batch imports have a worked example of this walk-through: [import-code-walkthrough.md](import-code-walkthrough.md).

Paths: UI files under `sawp-frontend/src/`, server files under `SAWP.Backend/`. API clients are in
`services/implementations/`; controllers in `API/Controllers/`; services in `Services/Implementations/`.

## Parts

| # | Part | Screens (route → page) | API client | Controller (`/api/…`) | Services | Main tables | Owner |
|---|---|---|---|---|---|---|---|
| 1 | Sign-in, passwords, activation | `/login`, `/forgot-password`, `/reset-password`, `/activate`, `/change-password`, `/confirm-email-change` → `pages/Auth/*` | `authApi` | `AuthController` (`/api/auth`) | `AuthService`, `AccountLinkService`, `SessionValidator`, `EmailTemplateRenderer` | `Users`, `VerificationTokens` | |
| 2 | Profile | `/profile` → `pages/Auth/ProfilePage` | `profileApi` | `AuthController` | `AuthService` | `Users`, `Guardians`, `StaffProfiles` | |
| 3 | User accounts and staff | `/admin/users` → `UsersManagementPage`, `/staff` → `StaffListPage` | `adminApi` | `AdminController` (`/api/admin`) | `AdminService` | `Users`, `UserRoles`, `Roles`, `StaffProfiles` | |
| 4 | System configuration (role permissions) and the school calendar | `/admin/config` → `SystemConfigPage` (System Administrator), `/office/calendar` → `SchoolCalendarPage` (Office Staff) | `adminApi` | `AdminController` | `AdminService` | `Permissions`, `RolePermissions`, `SchoolCalendarDays` | |
| 5 | Parent accounts (UC-67, OVR-25) | `/office/account-requests` → `AccountRequestsPage` (create), `/admin/account-requests` → `ParentAccountsAdminPage` (read-only list) | `accountRequestApi` | `AccountRequestsController` (`/api/account-requests`) | `AccountRequestService` | `AccountRequests`, `AccountRequestItems`, `Users`, `Guardians` | |
| 6 | Student records and guardians | `/students` → `StudentsPage` (+ `components/students/*`), `/parent/children` → `ChildDashboardPage` | `studentApi`, `guardianApi` | `StudentsController`, `GuardiansController` | `StudentService`, `GuardianService`, `GuardianMatcher` | `Students`, `Guardians`, `StudentGuardians` | |
| 7 | **Batch imports** (students, class placement, staff) | Import dialogs on `/students`, `/classes`, `/admin/users` → `ExcelImportModal`, `ImportClassAssignmentsModal`, `UsersManagementPage` | `studentApi`, `classApi`, `adminApi` | `StudentsController`, `ClassesController`, `AdminController` (import actions) | `StudentImporter`, `ClassImporter`, `StaffImporter` | `Students`, `Guardians`, `StudentGuardians`, `Classes`, `ClassAssignments`, `StaffProfiles`, `Users` | *(batch import owner – fill in)* |
| 8 | School years, classes, rosters | `/classes` → `ClassesPage`, `/teacher/roster` → `HomeroomRosterPage` | `classApi` | `ClassesController` (`/api/classes`) | `ClassService`, `SchoolCalendarService` | `SchoolYears`, `Classes`, `ClassAssignments`, `SchoolCalendarDays` | |
| 9 | Attendance and contact notes | `/teacher/attendance` → `AttendancePage`, `/parent/attendance` → `ChildAttendancePage` (+ `components/attendance/*`) | `attendanceApi` | `AttendanceController` (`/api/attendance`) | `AttendanceService` | `AttendanceRecords`, `AbsenceContactNotes`, `AttendanceReattendanceRequests` | |
| 10 | Leave requests | `/parent/leave-requests` → `LeaveRequestPage`, `/teacher/leave-requests` → `LeaveApprovalPage` | `leaveRequestApi` | `LeaveRequestsController` (`/api/LeaveRequests`) | `LeaveRequestService` | `LeaveRequests`, `AttendanceRecords`, `LunchRegistrations` | |
| 11 | Lunch, menus and boarding (one standard lunch, see [lunch-simplification.md](lunch-simplification.md)) | `/parent/lunch` → `ParentLunchPage`, `/service/headcount` → `MealHeadcountPage`, `/teacher/boarding` → `TeacherBoardingPage` (+ `components/lunch/*`) | `lunchApi` | `LunchController` (`/api/lunch`), `LunchMenuController` (`/api/lunch`) | `LunchService`, `LunchMenuService` | `LunchRegistrations`, `LunchServiceDays`, `LunchMonthlyQuotas`, `Dishes`, `WeeklyMenuTemplates`, `LunchServiceDayDishes` | |
| 12 | Administrative requests (documents, class transfer) | `/parent/requests` → `AdministrativeRequestsPage`, `/office/requests` → `AdminRequestsManagementPage`, `/board/requests` → `AdministrativeApprovalPage` | `administrativeRequestApi` | `RequestsController` (`/api/requests`) | `RequestWorkflowEngine` | `AdministrativeRequests`, `DocumentRequestDetails`, `ClassTransferDetails`, `ClassAssignments` | |
| 13 | E-contact book (posts, evaluations) | `/teacher/contact-book` → `TeacherContactBookPage`, `/parent/contact-book` → `EContactBookPage` (+ `components/contactBook/*`) | `contactBookApi` | `ContactBookController` (`/api/contact-book`) | `EContactBookService`, `FileStorageService` | `ClassPosts`, `PostAttachments`, `PostComments`, `PostReactions`, `StudentEvaluations` | |
| 14 | Notifications | Bell in `layouts/MainLayout`, `/notifications/broadcast` → `BroadcastNotificationsPage` | `notificationApi` | `NotificationsController` (`/api/notifications`) | `NotificationService` | `Notifications` | |
| 15 | Audit log | `/system/audit-logs` → `AuditLogsPage` | `systemApi` | `SystemController` (`/api/system`) | `AuditService` | `AuditLogs` | |
| 16 | Dashboard and reports | `/dashboard` → `DashboardPage` | – | `ReportsController` (`/api/reports`) | `AttendanceService`, `ClassService`, `LunchService`, `StudentService` | (read only) | |
| 17 | Shared foundation | `App.tsx` (routes, role guards), `layouts/MainLayout` (menus), `services/apiClient.ts`, `components/common/*`, `utils/*`, `constants/messages.ts` | `apiClient` | `BaseApiController`, `Program.cs` (DI, auth, CORS), `DevClockController` (demo clock) | `UnitOfWork`, `ApplicationDbContext`, `BackgroundWorkQueue`, email sending | Migrations, seed data (`DbInitializer`, `SeedData/demo-data.yaml`), `SystemMessages` | |

Notes found while mapping (06/12/2026):

- **Part 16:** no screen calls the `ReportsController` endpoints yet, and the dashboard page makes no API call (it
  shows links). Either the dashboard should use them or they are unused.
- **Part 7 vs 6, 8, 3:** the import actions live in the same controllers as the parts they fill; the owner of part 7
  owns only the import actions and the three importers, and agrees changes to shared code with the other owners.
- Tests: unit tests in `Tests/SAWP.UnitTests/` (one test class per service, e.g. `StudentImporterTests`); each owner
  keeps the tests of their part passing.

## How to fill this in

1. In the team meeting, write a name in the Owner column of each part; one person may own several small parts.
2. Each owner adds, under their part, a short walk-through like [import-code-walkthrough.md](import-code-walkthrough.md):
   the main user actions, and for each the UI file → function → API call → controller action → service method →
   tables written.
3. Before a review or a demo, each owner rehearses their parts by following the path in the code.
