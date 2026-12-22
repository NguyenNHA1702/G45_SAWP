# Administrative Requests UI: Vietnamese Validation, Error Details, Board Transfer Reason & Download Toast

## Problem
In the Parent, Office Staff, and School Board administrative request screens, several forms still relied on native HTML5 `required` browser tooltips, which displayed English popups such as `"Please fill out this field."` above empty textareas and selects during demos instead of consistent Vietnamese inline validation and toasts. In addition:

1. Error handlers in the transfer submission/review/execution flows displayed only the top-level API `message` field, hiding more specific backend validation messages returned in `errors[0]`.
2. School Board reviewers on `/board/requests` and in `BoardDecisionModal` saw Office Staff's endorsement and capacity summary for class transfers, but not the parent's `transferReason` text directly on the card or modal header.
3. Downloading an already-uploaded official PDF/image via `handleDownloadDoc` opened/downloaded the blob silently via `openProtectedFile` without a success toast (whereas legacy `/download-document` downloads showed `'Đã tải văn bản chính thức thành công!'`).

## Decision / Requirement
- Align the live Administrative Requests UI with `docs/ui-guidelines.md` (role font tokens `--type-helper`, color tokens `--text-error`, `--text-primary`, `--text-secondary`) and `AGENTS.md` (no requirement/message IDs in user-facing text).
- Keep all Backend validation limits (`1000` characters), `ResubmitModal` fields, and System Test Excel files untouched per user approval.

## What Changed and Why

1. **Vietnamese client-side validation (`noValidate` + inline `role="alert"` + toast)**
   - [`sawp-frontend/src/pages/ParentPortal/AdministrativeRequestsPage.tsx`](../../sawp-frontend/src/pages/ParentPortal/AdministrativeRequestsPage.tsx): Added `noValidate` to the Class Transfer, Document, and Other Request forms with `fieldErrors` state (`targetClassId`, `transferReason`, `documentPurpose`, `otherTitle`, `otherContent`), inline `<div role="alert">` error messages, `borderColor: var(--text-error)`, and `aria-invalid` attributes.
   - [`sawp-frontend/src/components/requests/ResubmitModal.tsx`](../../sawp-frontend/src/components/requests/ResubmitModal.tsx): Added `noValidate` and `formError` inline alert under the reason/purpose textarea (leaving `numberOfCopies` untouched).
   - [`sawp-frontend/src/components/requests/StaffReviewTransferModal.tsx`](../../sawp-frontend/src/components/requests/StaffReviewTransferModal.tsx): Added `noValidate`, `fieldError` inline alerts on the Endorse, Request Amendment, and Reject tabs, plus a minimum 5-character check matching backend validation on amendment/rejection notes.
   - [`sawp-frontend/src/components/requests/StaffReviewDocumentModal.tsx`](../../sawp-frontend/src/components/requests/StaffReviewDocumentModal.tsx): Added `noValidate` and `fieldError` inline alerts across the Endorse, Request Amendment, Direct Issue, and Reject tabs.
   - [`sawp-frontend/src/components/requests/BoardDecisionModal.tsx`](../../sawp-frontend/src/components/requests/BoardDecisionModal.tsx): Added `noValidate` and `notesError` inline alert under the decision notes textarea, clearing automatically on decision switch or typing.

2. **Prioritize specific backend error details (`errors?.[0]`)**
   - Updated `handleSubmitTransfer` and `handleSubmitDocument` in `AdministrativeRequestsPage.tsx`, `handleEndorse` / `handleRequestAmendment` / `handleReject` in `StaffReviewTransferModal.tsx`, and `handleExecuteTransfer` in [`sawp-frontend/src/pages/OfficeStaffPortal/AdminRequestsManagementPage.tsx`](../../sawp-frontend/src/pages/OfficeStaffPortal/AdminRequestsManagementPage.tsx) to show `res.errors?.[0] || res.message` and `err?.response?.data?.errors?.[0] || err?.response?.data?.message`.

3. **Display parent class transfer reason for School Board**
   - [`sawp-frontend/src/components/requests/BoardDecisionModal.tsx`](../../sawp-frontend/src/components/requests/BoardDecisionModal.tsx): Added a full-width bottom block separated by `1px dashed var(--color-border)` inside the top summary grid showing `LÝ DO PHỤ HUYNH TRÌNH BÀY:` (`transfer.transferReason`) when present on class transfer requests.
   - [`sawp-frontend/src/pages/SchoolBoardPortal/AdministrativeApprovalPage.tsx`](../../sawp-frontend/src/pages/SchoolBoardPortal/AdministrativeApprovalPage.tsx): Added a compact `Lý do phụ huynh: ...` line in the transfer request card details.

4. **Success toast on uploaded document download**
   - [`sawp-frontend/src/utils/fileViewer.ts`](../../sawp-frontend/src/utils/fileViewer.ts): Changed `openProtectedFile` return type from `Promise<void>` to `Promise<boolean>` (`true` when opened/downloaded, `false` on empty URL or error).
   - [`AdminRequestsManagementPage.tsx`](../../sawp-frontend/src/pages/OfficeStaffPortal/AdminRequestsManagementPage.tsx) and [`AdministrativeApprovalPage.tsx`](../../sawp-frontend/src/pages/SchoolBoardPortal/AdministrativeApprovalPage.tsx): Show `toast.success('Đã tải văn bản chính thức thành công!')` when `openProtectedFile(issuedUrl, true)` returns `true`.

## How It Was Tested
- Ran `npm run build` (`tsc -b && vite build`) inside `sawp-frontend`: passed with exit code `0` (`2122 modules transformed`, built in `17.60s`).
- Verified none of the 8 modified frontend files contain requirement/message IDs (`UC-xx`, `BR-xx`, `OVR-xx`, `MSGxx`) in user-facing JSX strings (`Select-String` returned only 3 code comments).
- Live browser visual verification was not re-run in this session (left to user during local dev run).

## Left Open
- `tools/check_user_text_ids.py` could not run directly in this environment because `python` / `py` is not installed on PATH; AST-level check should be run before final commit in an environment with Python 3.
- System Test Excel workbooks were intentionally left untouched per user instruction.
