# SAWP UI/UX Improvement Plan (By Workflow & Mobile)

> **Committee Feedback:** *"Test to improve usability for users. Current UI is hard to see/read."* ("Test để nâng cao tính dễ dùng cho người dùng. UI hiện tại khó nhìn.")
> **Team Direction:** Keep the existing **Playful Geometric** theme (no full redesign or rigid new style guide), focus on **visual clarity, contrast, and long-session readability**, **prioritize a truly Mobile-Friendly UI (phones `360px–430px` and tablets)**, and **split the work by Workflow (WF)** so each owner updates their own WF.

---

## Mobile-Friendly UI Mandatory Rules (Applies to Every WF)
1. **No horizontal page overflow & no clipped tabs/buttons:** Every page must fit cleanly down to `360px` width. Use `.responsive-tabs` (and concise tab labels so 2 tabs fit side-by-side without clipping) and `.container` padding.
2. **Cards instead of wide tables on phones (`<= 768px`):** Data tables with `> 4` columns MUST provide `.mobile-only-cards` / `.mobile-card-list` alongside `.desktop-only-table` (or `.table-scroll-cue` + `.mobile-only-hint` for unavoidable wide matrices).
3. **Touch targets `>= 44×44px`:** All buttons, tabs, close icons, and toggles must be comfortable to tap on touchscreens (`@media (pointer: coarse)`).
4. **Responsive modals & grids:** Multi-column button/card grids inside modals (e.g., 3-option rating rows) must stack to `1fr` on `<= 520px`, with `max-height` internal scrolling so action footers stay reachable above mobile bottom bars.

---

## Part 1: Shared Foundations (Theme, Layout & Base CSS)

> Shared changes that improve readability and mobile ergonomics across the whole app.

### 1.1. Visual Clarity & Long-Session Comfort (Desktop)
- [x] **Calm working background** ([MainLayout.css](file:///d:/VS_Studio/G45_SAWP/sawp-frontend/src/layouts/MainLayout.css#L1-L20)): Removed the repeating dot-grid from `.layout-root` (kept on Auth pages via `body`) and used a clean paper surface (`#faf9f5`) behind data tables and forms.
- [x] **Surface hierarchy & thinner borders across controls** ([tokens.css](file:///d:/VS_Studio/G45_SAWP/sawp-frontend/src/styles/tokens.css), [components.css](file:///d:/VS_Studio/G45_SAWP/sawp-frontend/src/styles/components.css)): Added `--border-subtle` (`1.5px solid #cbd5e1`) and `--shadow-soft`; thinned borders from `2px solid #1e293b` to `1px–1.5px` on `.btn--secondary`, `.badge`, `.input`/`.select`, `.banner`, `.chip`, and `.data-table-wrapper`, while keeping `1.5px` dark border + subtle `2px` shadow on `.btn--primary`.
- [x] **Typography, scannable copy & text wrapping** ([tokens.css](file:///d:/VS_Studio/G45_SAWP/sawp-frontend/src/styles/tokens.css#L34-L74), [components.css](file:///d:/VS_Studio/G45_SAWP/sawp-frontend/src/styles/components.css#L35-L44)): Bumped `--fs-sm` from `0.8rem` to `0.875rem` (14px), widened `--container` to `82rem` for laptop tables, and switched `.card` from `overflow-wrap: anywhere` to `overflow-wrap: break-word` so normal words don't break mid-word.
- [x] **Table readability** ([components.css](file:///d:/VS_Studio/G45_SAWP/sawp-frontend/src/styles/components.css#L204-L248)): Added sticky `thead th`, subtle zebra striping (`nth-child(even)`), and soft row hover highlight.
- [x] **Motion restraint** ([components.css](file:///d:/VS_Studio/G45_SAWP/sawp-frontend/src/styles/components.css#L45-L46)): Removed `-1deg` rotation on `.card--hover:hover` so text doesn't tilt when reading.
- [x] **Document language** ([index.html](file:///d:/VS_Studio/G45_SAWP/sawp-frontend/index.html#L2)): Updated `<html lang="en">` to `<html lang="vi">`.
- [x] **Pagination & sub-cards** ([PaginationBar.tsx](file:///d:/VS_Studio/G45_SAWP/sawp-frontend/src/components/common/PaginationBar.tsx#L41)): Softened `2px solid #1E293B` border to `var(--border-subtle)` and `var(--shadow-soft)` so it blends cleanly with `.data-table-wrapper`.
- [ ] **Modal accessibility & scroll lock (optional / when convenient):** Migrate [GeometricModal.tsx](file:///d:/VS_Studio/G45_SAWP/sawp-frontend/src/components/common/GeometricModal.tsx) to native `<dialog>` (`showModal()`) with `overscroll-behavior: contain` to trap focus, prevent background page scrolling, and support mobile back-gesture dismissal.

### 1.2. Shared Mobile & Touch Fixes
- [x] **Consolidate conflicting `@media (max-width: 640px)` rules** ([components.css](file:///d:/VS_Studio/G45_SAWP/sawp-frontend/src/styles/components.css#L574-L660)): Merged duplicate `.modal-overlay` / `.modal-box` blocks and removed conflicting `!important` overrides.
- [x] **Touch target sizing (`>= 44×44px`)** ([components.css](file:///d:/VS_Studio/G45_SAWP/sawp-frontend/src/styles/components.css#L639-L647)): Added `@media (pointer: coarse)` minimum target sizes for `.btn`, `.pill-tab`, `.modal-close-btn`, `.mobile-drawer-close`, and `.status-toggle__btn`.
- [x] **Dynamic viewport & focus clearance** ([MainLayout.css](file:///d:/VS_Studio/G45_SAWP/sawp-frontend/src/layouts/MainLayout.css#L1-L20), [base.css](file:///d:/VS_Studio/G45_SAWP/sawp-frontend/src/styles/base.css#L3-L5)): Switched `100vh` to `100dvh` on `.layout-root` / `.layout-sidebar` and added `scroll-padding-bottom` on `html` so focused inputs are not hidden behind the mobile bottom navigation bar.
- [ ] **Compact mobile header (`< 380px`):** Verify [ChildSelectorPill.css](file:///d:/VS_Studio/G45_SAWP/sawp-frontend/src/components/parent/ChildSelectorPill.css) and header action spacing on narrow `320px–375px` screens.

---

## Part 2: Workflow-by-Workflow Checklist (WF 1 – WF 6)

> Each team member owns their assigned Workflow and checks/updates the corresponding pages and components for:
> 1. **Thinner borders & softer shadows** (replace inline `2px solid var(--color-fg)` + `4px` hard shadows on buttons, badges, toolbars, and sub-cards with `var(--border-subtle)` / `1px–1.5px` borders).
> 2. **Clearer, easier-to-read text & descriptions** (concise button/tab labels, plain-language helper descriptions instead of dense paragraphs, strong text contrast).
> 3. **Mobile responsiveness & `>= 44px` touch targets**.

### WF 1: Auth, Account Management, Staff & Profile
**Scope:** `LoginPage`, `ForgotPasswordPage`, `SetPasswordPage`, `ProfilePage`, `AccountRequestsPage`, `AccountRequestReviewPage`, `UsersManagementPage`, `StaffListPage`
- [ ] **[LoginPage.css](file:///d:/VS_Studio/G45_SAWP/sawp-frontend/src/pages/Auth/LoginPage.css):** Replace `min-height: 100vh` with `100dvh`; collapse `.demo-accounts-grid` from 2 columns to 1 column below `400px`.
- [ ] **Data tables in `AccountRequestsPage` (6 tables), `AccountRequestReviewPage` (3 tables), `UsersManagementPage`, `StaffListPage`, `ProfilePage`:**
  - Verify on `360px` mobile width: ensure every table has `.mobile-card-list` or `.table-scroll-cue` so columns don't squeeze text vertically.
  - Soften nested `2px` borders/hard shadows on sub-cards and secondary tables for easier scanning.

### WF 2: Attendance & Punctuality *(Completed)*
**Scope:** `AttendancePage`, `AttendanceRosterTable`, `AttendanceStatusToggle`, `AttendanceSummaryBar`, `AbsenceFollowUpPanel`, `ChildAttendancePage`
- [x] **[AttendanceStatusToggle.tsx](file:///d:/VS_Studio/G45_SAWP/sawp-frontend/src/components/attendance/AttendanceStatusToggle.tsx):** Switched selected pills from neon fills (including low-contrast white-on-pink) to calm pastel fills with dark WCAG AA text, bold typography (`fontWeight: 800`), and crisp `1.5px` borders; softened outer toggle border.
- [x] **[AttendanceSummaryBar.tsx](file:///d:/VS_Studio/G45_SAWP/sawp-frontend/src/components/attendance/AttendanceSummaryBar.tsx) & [AttendanceSummaryBar.css](file:///d:/VS_Studio/G45_SAWP/sawp-frontend/src/components/attendance/AttendanceSummaryBar.css):** Removed repetitive `pop-in` on chips and improved `.chip--unexcused .chip__value` contrast.
- [x] **[AttendanceRosterTable.tsx](file:///d:/VS_Studio/G45_SAWP/sawp-frontend/src/components/attendance/AttendanceRosterTable.tsx) & [AttendancePage.css](file:///d:/VS_Studio/G45_SAWP/sawp-frontend/src/pages/TeacherPortal/AttendancePage.css):** Removed `pop-in` on the roster card, softened table/input borders, replaced inline JS `onMouseEnter`/`onMouseLeave` with CSS zebra striping + sticky `thead th` + `:hover`, and merged duplicate `.status-toggle` mobile rules.
- [x] **[AttendancePage.tsx](file:///d:/VS_Studio/G45_SAWP/sawp-frontend/src/pages/TeacherPortal/AttendancePage.tsx):** Removed heavy inline `2px` borders and `4px` hard shadows from header tabs, toolbar, selects/date inputs, action buttons, reattendance inbox, empty/error/result cards, summary KPI cards, summary table, and sticky footer; added dedicated `.mobile-only-cards` for the Attendance Summary tab (`<= 768px`); simplified page description, tab names, and action labels; fixed nested `<main>` landmark.
- [x] **[ClassAttendanceMatrixTable.tsx](file:///d:/VS_Studio/G45_SAWP/sawp-frontend/src/components/attendance/ClassAttendanceMatrixTable.tsx) & [StudentAttendanceDetailView.tsx](file:///d:/VS_Studio/G45_SAWP/sawp-frontend/src/components/attendance/StudentAttendanceDetailView.tsx):** Softened borders/shadows on legend chips, matrix cells, calendar grid, and daily log table; added `.mobile-only-cards` for the daily attendance log on phones (`<= 768px`) and `.mobile-only-hint` on the matrix.
- [x] **[AbsenceFollowUpPanel.tsx](file:///d:/VS_Studio/G45_SAWP/sawp-frontend/src/components/attendance/AbsenceFollowUpPanel.tsx) & [ChildAttendancePage.tsx](file:///d:/VS_Studio/G45_SAWP/sawp-frontend/src/pages/ParentPortal/ChildAttendancePage.tsx):** Removed `pop-in` and heavy `2px` borders/hard shadows; added `.mobile-only-cards` for unexcused absence follow-ups on phones (`<= 768px`); fixed nested `<main>` landmark in `ChildAttendancePage`.

### WF 3: Students, Classes & Homeroom Roster
**Scope:** `StudentsPage`, `ClassesPage`, `HomeroomRosterPage`, `ChildDashboardPage`
- [ ] Check table and filter-bar alignment at `1280px` laptop width (no awkward wrapping or horizontal overflow).
- [ ] Verify `.mobile-card-list` on `360px–390px`: ensure student code/class badges don't crowd the card header and action buttons meet `44px` touch height.
- [ ] Check modals (`StudentDetailModal`, `CreateStudentModal`, `ClassDetailModal`, `DuplicateResolveModal`) on mobile; remove `.pop-in` on page containers if distracting.

### WF 4: Leave & Administrative Requests
**Scope:** `LeaveRequestPage`, `LeaveApprovalPage`, `AdministrativeRequestsPage`, `AdminRequestsManagementPage`, `AdministrativeApprovalPage`
- [ ] Verify filter tabs (`.pill-tabs` / `.responsive-tabs`) scroll smoothly on mobile without wrapping or clipping.
- [ ] Ensure Approve / Reject / View Attachment buttons on both desktop tables and mobile cards have clear spacing and `>= 44px` touch targets on mobile.
- [ ] Verify `AttachmentPreviewModal`, `BoardDecisionModal`, and `StaffReviewDocumentModal` scrolling and close button accessibility on small screens.

### WF 5: Boarding & Meal Headcount
**Scope:** `ParentLunchPage`, `MealHeadcountPage`, `TeacherBoardingPage`
- [ ] **[MealHeadcountPage.tsx](file:///d:/VS_Studio/G45_SAWP/sawp-frontend/src/pages/ServiceStaffPortal/MealHeadcountPage.tsx) (5 tables):** Audit all secondary tables on `360px` mobile to ensure `.mobile-card-list` or `.table-scroll-cue` prevents vertical text squishing; soften nested borders/shadows for long-session number scanning.
- [ ] **`ParentLunchPage` & `TeacherBoardingPage`:** Check `.calendar-mobile-scroll` cues and touch targets on mobile.

### WF 6: E-Contact Book, Notifications & System Config *(Completed)*
**Scope:** `EContactBookPage`, `TeacherContactBookPage`, `BroadcastNotificationsPage`, `AuditLogsPage`, `SystemConfigPage`
- [x] **[EContactBookPage.tsx](file:///d:/VS_Studio/G45_SAWP/sawp-frontend/src/pages/ParentPortal/EContactBookPage.tsx), [TeacherContactBookPage.tsx](file:///d:/VS_Studio/G45_SAWP/sawp-frontend/src/pages/TeacherPortal/TeacherContactBookPage.tsx) & [ContactBook.css](file:///d:/VS_Studio/G45_SAWP/sawp-frontend/src/components/contactBook/ContactBook.css):** Revamped the class feed by separating **Pinned Announcements ("Tin quan trọng đã ghim")** into a dedicated warm-amber collapsible section above **Recent Feed ("Bảng tin gần đây")** with horizontal-scrollable category filter pills, author avatar headers, mobile-friendly action/comment layout, mobile-friendly evaluation modal (`.cb-rating-grid`, `.cb-modal-footer`), concise mobile tab labels (`Sổ nhận xét (T{n})`), replaced undefined `btn--outline` with `btn--secondary`, added `.responsive-tabs`, removed `pop-in` on page/notice wrappers, and fixed `overflow-wrap: anywhere` -> `break-word`.
- [x] **[BroadcastNotificationsPage.tsx](file:///d:/VS_Studio/G45_SAWP/sawp-frontend/src/pages/Shared/BroadcastNotificationsPage.tsx) & [SystemConfigPage.tsx](file:///d:/VS_Studio/G45_SAWP/sawp-frontend/src/pages/AdminPortal/SystemConfigPage.tsx):** Added missing `.container` wrapper on `BroadcastNotificationsPage` for mobile/desktop padding; wrapped `SystemConfigPage` tables in `.table-scroll-cue` with softer `--border-subtle` headers so they don't clip on narrow phones. (`AuditLogsPage` already includes `.mobile-card-list`.)
