# Clean URLs across app pages, parent lunch fixes, leave edit attachments, and kitchen lock button

- **Written:** 22/12/2026, 16:01 UTC, branch `Tung` (based on `main` `49f6682`).
- This note describes the app on that day. Where it disagrees with the code or with `srs-overrides.md`, they win.

## Problem

1. Pages exposed IDs, dates, months, tabs and reference codes in the browser address bar (for example `/parent/lunch?studentId=31&month=2026-12`, `/teacher/leave-requests/12`, `/students/1`, `/service/headcount?tab=logs`), and the team agreed to keep URLs clean.
2. On `/parent/lunch`, switching the child in the header pill was reverted by the old `?studentId=` effect, invalid months such as `2026-13` passed the loose regex `/^\d{4}-\d{2}$/` while the backend silently fell back to the current month, and a redundant in-page child dropdown overlapped its borders.
3. On `/parent/leave-requests`, editing an existing leave request showed placeholder names (`Tệp đính kèm 1`), `0.0 KB`, no image thumbnails, no click-to-preview, and the add-more `+` circle used an undefined `--color-primary` token (making the icon invisible except for its shadow).
4. On `/service/headcount`, the manual `Chốt Suất (08h15)` button duplicated the automatic cutoff enforcement (`IsCutoffPassed` at `08:15`).

## Requirement

- Team decision (22/12/2026): keep browser URLs clean without IDs, dates, months, tabs or codes, while keeping legacy notification links and security token links (`/reset-password`, `/activate`, `/confirm-email-change`) working.
- Do not change backend APIs or break existing unit tests (`LunchServiceTests` expects invalid-month fallback in `GetStudentScheduleAsync`).

## What changed

- **Clean URLs (`Read once -> Clear URL` + `location.state`, no backend/DB changes):**
  - Lunch, Attendance & Leave: `ParentLunchPage.tsx`, `ChildDashboardPage.tsx`, `ChildAttendancePage.tsx`, `AttendancePage.tsx`, `LeaveRequestQuickView.tsx`, `LeaveApprovalPage.tsx`, `MainLayout.tsx`, `MealHeadcountPage.tsx`.
  - Shared / team pages: `EContactBookPage.tsx`, `ParentContactList.tsx`, `HomeroomRosterPage.tsx`, `ExcelImportModal.tsx`, `StudentGuardiansSection.tsx`, `AccountRequestsPage.tsx`, `ClassesPage.tsx`, `ClassImportPage.tsx`, `ClassContactBookViewPage.tsx`, `StudentsPage.tsx`, `StudentFormPages.tsx`, `App.tsx` (added `/students/detail`; legacy `/students/:studentId` redirects with `state` and `sessionStorage` backup for reloads; `ClassImportPage` also keeps `schoolYearId` in `sessionStorage` for reloads).
  - Security token URLs remain unchanged.
- **Parent lunch page (`ParentLunchPage.tsx`):**
  - Removed the redundant in-page child selector (and unused `Users` / `CustomSelect` imports).
  - Fixed child switching via `ParentChildContext` (`activeChildId`), clear selected dates on child switch, and tightened month validation to `YYYY-(01..12)` within `currentYear ± 1`.
- **Leave edit attachments (`LeaveRequestPage.tsx`, `fileViewer.ts`):**
  - Added `fetchProtectedFileBlob(url)` using `apiClient` (JWT Authorization header) to load authenticated image thumbnails and real file sizes for existing attachments, revoking Blob URLs on remove/close/unmount.
  - Restored original file names with `extractAttachmentFileName(url)`, show `Đã đính kèm` when size is unavailable, allow clicking thumbnail/icon/name to open `AttachmentPreviewModal`.
  - Fixed the `+` circle background from undefined `var(--color-primary)` to `var(--color-accent)`.
- **Service Staff meal board (`MealHeadcountPage.tsx`):**
  - Removed the manual `Chốt Suất (08h15)` button and unused `isFutureSelectedDate` variable. Kept the `Đã chốt suất` badge, unlock button for historically locked days, and backend lock/unlock API unchanged.

## How it was checked

- `npm run build` (`tsc -b && vite build`) in `sawp-frontend`: passed (`1.15s` after final edit).
- `npm run lint` (`oxlint`) in `sawp-frontend`: `0` errors.
- `python tools/check_user_text_ids.py` from repo root: `0 text(s) with a requirement id in 358 source files.`
- Confirmed zero remaining non-empty `setParams({...})` / `setSearchParams({...})` writes in `sawp-frontend/src/`.

## Left open

- Two backend `LinkUrl` values discovered during the audit have no matching route in `App.tsx` (`ClassService.cs:1393` `/teacher/classes/{cls.Id}`, `LeaveRequestService.cs:1683` `/board/leave-requests`).
- Reloading `/parent/lunch` or `/parent/attendance` resets the viewed month to the current month (the active child is kept via `localStorage`). Reloading a leave request opened from the attendance sheet returns to the leave list.
