# Restrict Class Transfer Effective Date to Active School Year Bounds

## Problem
On the class transfer workflow, the effective date field (*Thời điểm mong muốn chuyển* for Parents, *Ngày đề xuất chuyển lớp* for Office Staff, and *Ngày có hiệu lực chính thức* for School Board) only blocked past dates (`< SchoolToday`). Users could select or submit an effective date arbitrarily far in the future beyond the current active school year's `EndDate` (or before `StartDate` if today precedes the start of the active school year).

Example: With an active `2026-2027` school year configured from `05/09/2026` to `31/05/2027`, a Parent, Office Staff member, or School Board member could choose `15/08/2027` (after the school year already ends) and both the UI date picker and the Backend API accepted it.

## Decision / Requirement
- Enforce two-sided bounds on both Frontend and Backend so any class transfer effective date must satisfy `effectiveDate >= today` and `SchoolYear.StartDate <= effectiveDate <= SchoolYear.EndDate`.
- If the active school year has already ended (`EndDate < today`), Backend rejects setting a new effective date with a clear Vietnamese error message, and Frontend stops suggesting an out-of-range default Monday while warning the user.
- Parents may still leave the optional *Thời điểm mong muốn chuyển* field blank, but if they enter or pick an invalid or out-of-bounds date, Frontend blocks form submission instead of silently sending `undefined`.
- All user-facing texts stay free of requirement/message IDs (`AGENTS.md`), and date logic uses `ISchoolClock` / `schoolNow()` (`docs/dev-clock.md`).

## What Changed and Why

1. **Backend school-year validation (`RequestWorkflowEngine`)**
   - [`SAWP.Backend/Services/Implementations/RequestWorkflowEngine.cs`](../../SAWP.Backend/Services/Implementations/RequestWorkflowEngine.cs):
     - Added `ResolveClassTransferSchoolYearAsync` (prefers `targetClass.SchoolYear`, then `SchoolYear` by `targetClass.SchoolYearId`, then active `SchoolYear` from repository or `_unitOfWork.Classes.GetActiveSchoolYearAsync`) and `ValidateTransferEffectiveDateAsync` (enforces `>= SchoolToday`, rejects already-ended school years, and enforces `[StartDate, EndDate]`).
     - Wired `ValidateTransferEffectiveDateAsync` into `SubmitClassTransferRequestAsync` (when `EffectiveDate` is provided), `EndorseTransferAsync`, and `ProcessBoardDecisionAsync` (when approving `ClassTransfer` and `EffectiveDate` is set on the decision or transfer detail), and included `.ThenInclude(c => c!.SchoolYear)` on `EndorseTransferAsync` and `ProcessBoardDecisionAsync`.

2. **Frontend date bounds helper, `DateInput` limits & submit checks**
   - [`sawp-frontend/src/utils/date.ts`](../../sawp-frontend/src/utils/date.ts): Added `getTransferEffectiveDateBounds` (computes `minDate = max(today, StartDate)`, `maxDate = EndDate`, `isSchoolYearEnded`, and clamped `defaultDate`) and `validateTransferEffectiveDateInput`.
   - [`sawp-frontend/src/pages/ParentPortal/AdministrativeRequestsPage.tsx`](../../sawp-frontend/src/pages/ParentPortal/AdministrativeRequestsPage.tsx): Loaded `/classes/school-years/active`, clamped initial/reset `effectiveDate`, passed `min`, `max`, and `onTextStateChange` to `<DateInput id="transfer-effective-date" />`, and validated via `validateTransferEffectiveDateInput` inside `handleSubmitTransfer` so invalid/out-of-range typed dates block submission.
   - [`sawp-frontend/src/pages/OfficeStaffPortal/AdminRequestsManagementPage.tsx`](../../sawp-frontend/src/pages/OfficeStaffPortal/AdminRequestsManagementPage.tsx) & [`sawp-frontend/src/components/requests/StaffReviewTransferModal.tsx`](../../sawp-frontend/src/components/requests/StaffReviewTransferModal.tsx): Loaded active school year and enforced `min`, `max`, clamped suggestion, and `validateTransferEffectiveDateInput` on `StaffReviewTransferModal`.
   - [`sawp-frontend/src/pages/SchoolBoardPortal/AdministrativeApprovalPage.tsx`](../../sawp-frontend/src/pages/SchoolBoardPortal/AdministrativeApprovalPage.tsx) & [`sawp-frontend/src/components/requests/BoardDecisionModal.tsx`](../../sawp-frontend/src/components/requests/BoardDecisionModal.tsx): Loaded active school year and enforced `min`, `max`, clamped suggestion, and `validateTransferEffectiveDateInput` on `BoardDecisionModal`.

3. **Unit tests**
   - [`SAWP.Backend/Tests/SAWP.UnitTests/RequestWorkflowEngineTests.cs`](../../SAWP.Backend/Tests/SAWP.UnitTests/RequestWorkflowEngineTests.cs): Added 8 test cases covering `SubmitClassTransferRequestAsync`, `EndorseTransferAsync`, and `ProcessBoardDecisionAsync` with mocked `ISchoolClock` for dates before `StartDate`, after `EndDate`, within `[StartDate, EndDate]`, and already-ended school years.

## How It Was Tested
- Ran `dotnet test SAWP.Backend/Tests/SAWP.UnitTests/SAWP.UnitTests.csproj --no-restore --filter "FullyQualifiedName~RequestWorkflowEngineTests"`: **123 passed, 0 failed, 0 skipped** (duration `3 s`).
- Ran `npm run build` (`tsc -b && vite build`) inside `sawp-frontend`: passed with exit code `0` (`2122 modules transformed`, built in `708ms`).
- Checked modified frontend files with `Select-String`: 0 requirement/message IDs in user-facing text.

## Left Open
- `tools/check_user_text_ids.py` was not run because Python is not installed on PATH in this environment.
- Live browser manual verification of the calendar popup bounds was left for the local dev check.
