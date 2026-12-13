# Include staff draft file URL in School Board and Office Staff request lists (B10)

Date: 13/12/2026 (17:08 UTC)

## Problem

When Office Staff uploaded a draft PDF/image and endorsed a `Document` (or `Other`) request to the School Board (`Status = UnderReview`), opening the request on the School Board approval screen (`AdministrativeApprovalPage` -> `BoardDecisionModal`, clicking "Phê duyệt / Từ chối") displayed: `"Giáo vụ chưa đính kèm tệp văn bản PDF/ảnh nào cho đơn này"`, preventing the School Board from downloading the draft to sign.

For example, `GET /api/Requests/board/paged` and `GET /api/Requests/board` returned `documentRequest.issuedDocumentUrl: null` and `documentContentDraft: null` whenever `Status` was `UnderReview` or `ReturnedToStaff`, even though `GET /api/Requests/{id}` returned the uploaded draft URL. `AdministrativeApprovalPage` passes the list item directly to `BoardDecisionModal`.

## Decision / Requirement

- Keep the early-draft protection introduced in `388e2e5` for Parents: Parents must not see unapproved `documentContentDraft` or `issuedDocumentUrl` before `Status` reaches `Approved` or `Completed` (neither in `GET /api/Requests/my-requests*` nor in `GET /api/Requests/{id}`).
- Expose `documentContentDraft` and `issuedDocumentUrl` in all Office Staff and School Board endpoints (`GetOfficeStaffRequestsAsync`, `GetOfficeStaffRequestsPagedAsync`, `GetSchoolBoardRequestsAsync`, `GetSchoolBoardRequestsPagedAsync`, and `GetRequestDetailAsync` for `OfficeStaff`/`SchoolBoard`/`Admin`) so Office Staff can review/revise drafts on `ReturnedToStaff` and School Board can view and download the endorsed draft in `BoardDecisionModal`.

## What changed

- [SAWP.Backend/Services/Implementations/RequestWorkflowEngine.cs](../../SAWP.Backend/Services/Implementations/RequestWorkflowEngine.cs):
  - Added `bool includeDraftContent` to `FetchPagedSummariesAsync` and projected `DocumentContentDraft` and `IssuedDocumentUrl` conditionally using `includeDraftContent`, matching `ProjectToSummaryDto`.
  - Passed `includeDraftContent: true` in `GetOfficeStaffRequestsAsync`, `GetOfficeStaffRequestsPagedAsync`, `GetSchoolBoardRequestsAsync`, and `GetSchoolBoardRequestsPagedAsync`, while keeping `includeDraftContent: false` in `GetMyRequestsAsync` and `GetMyRequestsPagedAsync`.
  - Added `ResolveRequestAccessAsync` (shared by `CanAccessRequestAsync` and `GetRequestDetailAsync`) so `GetRequestDetailAsync` passes `includeDraftContent: true` only for `OfficeStaff`, `SchoolBoard`, or `Admin`, and `false` for Parents/other viewers.
- [SAWP.Backend/Tests/SAWP.UnitTests/RequestWorkflowEngineTests.cs](../../SAWP.Backend/Tests/SAWP.UnitTests/RequestWorkflowEngineTests.cs):
  - Added `B10_SchoolBoardAndStaffLists_IncludeDraftFileUrl_WhileParentListHidesItBeforeApproval` and `B10_GetRequestDetail_ExposesDraftToSchoolBoard_HidesDraftFromParentBeforeApproval`.

## How it was tested

- Ran `dotnet test SAWP.Backend/Tests/SAWP.UnitTests/SAWP.UnitTests.csproj --no-restore` after the final edit: `1104` passed, `0` failed, `0` skipped.

## Left open

- Live UI verification in the browser on `AdministrativeApprovalPage` was not run in this session.
