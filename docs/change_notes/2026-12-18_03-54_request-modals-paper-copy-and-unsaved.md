# Remove leftover paper-copy option in Staff document review and fix false unsaved-input warnings in request modals

- **Written:** 18/12/2026, 03:54 UTC.
- **Branch:** current working tree on `main`. Built and linted (`sawp-frontend`).
- **References:** `docs/ui-guidelines.md` ("Modals and pages"), `commit 64d50ef` (which removed paper-copy options from the Parent form, request tables, and backend workflow).
- This note describes the app on that day. Where it disagrees with the code or with `srs-overrides.md`, they win.

## In short

1. **Office Staff direct-issue checkbox removed (`StaffReviewDocumentModal`):** Removed the leftover `"Xác nhận phụ huynh đăng ký nhận bản giấy tại phòng Giáo vụ"` checkbox (`staffPaperCopy`), its `isPaperCopy` state/payload field, and the paper-copy hint in the staff feedback placeholder. The backend (`RequestWorkflowEngine`) already hardcoded `IsPaperCopyRequested = false`.
2. **Copy count removed from review modals (`StaffReviewDocumentModal`, `BoardDecisionModal`):** Removed the remaining `(${doc.numberOfCopies} bản)` label to match the Parent form and both Office Staff / School Board tables updated in `64d50ef`.
3. **Accurate `hasUnsavedInput` on request review modals (`BoardDecisionModal`, `StaffReviewDocumentModal`, `StaffReviewTransferModal`):** Switching radio options (e.g. from *Phê duyệt* to *Từ chối* and back to *Phê duyệt*) or tabs without entering text, uploading a file, or changing the effective date no longer triggers `"Bạn đã nhập thông tin chưa lưu. Thoát bây giờ sẽ bỏ các thay đổi này."` when closing via `X` or `Esc`.

## 1. The problem, with an example

- **Leftover paper-copy UI:** Commit `64d50ef` removed the paper-copy checkbox and copy count from the Parent request form (`AdministrativeRequestsPage`) and the request list pages (`AdminRequestsManagementPage`, `AdministrativeApprovalPage`), and forced `IsPaperCopyRequested = false` in `RequestWorkflowEngine`. However, `StaffReviewDocumentModal` still rendered the `staffPaperCopy` checkbox in the *Phát hành trực tiếp* tab, mentioned *"nhận bản giấy tại phòng Giáo vụ"* in the feedback textarea placeholder, and both `StaffReviewDocumentModal` and `BoardDecisionModal` still displayed `(${doc.numberOfCopies} bản)`.
- **False unsaved-input prompt in `BoardDecisionModal`:** `GeometricModal` listens to bubbling `onInput` and `onChange` events whenever a child form does not pass `hasUnsavedInput`. Because `BoardDecisionModal` uses `<input type="radio">` for its decision options (`PHÊ DUYỆT`, `YÊU CẦU GIÁO VỤ TRÌNH LẠI`, `TỪ CHỐI`), clicking *Từ chối* and then clicking back to *Phê duyệt* without typing anything fired `change` events and latched `typedSinceOpened = true` for the rest of the modal session. Pressing `Esc` or clicking `X` then showed `"Bạn đã nhập thông tin chưa lưu. Thoát bây giờ sẽ bỏ các thay đổi này."` even though nothing was entered.

## 2. What changed and why

- **`sawp-frontend/src/components/requests/StaffReviewDocumentModal.tsx`:**
  - Removed `isPaperCopy` state, the `staffPaperCopy` checkbox block (`!isOther`), and `isPaperCopy` from the `directIssue` payload; updated the staff notes placeholder to `"Nhập nội dung phản hồi hoặc hướng dẫn cho phụ huynh..."`.
  - Removed `(${doc.numberOfCopies} bản)` from the document title summary.
  - Added `initialValues` tracking when opening for a request and passed `hasUnsavedInput` to `GeometricModal`, comparing against those initial values (and checking `staffNotes` / `rejectReason` non-empty).
- **`sawp-frontend/src/types/request.types.ts`:**
  - Removed the unused `isPaperCopy?: boolean` property from `StaffDirectIssueRequest`.
- **`sawp-frontend/src/components/requests/BoardDecisionModal.tsx`:**
  - Removed `(${doc.numberOfCopies} bản)` from the document title summary.
  - Stored `initialEffectiveDate` when the modal opens (`open && request`) and passed `hasUnsavedInput` to `GeometricModal` only when `!isAlreadyProcessed` and either `notes` is non-empty, `signedDocumentUrl` is non-empty, or (for an approved class transfer) `officialEffectiveDate !== initialEffectiveDate`.
- **`sawp-frontend/src/components/requests/StaffReviewTransferModal.tsx`:**
  - Added `initialValues` tracking (and reset `rejectReason` on open) and passed accurate `hasUnsavedInput` to `GeometricModal` so tab switches and unchanged fields do not trigger false unsaved warnings.

Why keep the `GeometricModal` guard via `hasUnsavedInput` instead of removing it globally: `docs/ui-guidelines.md` ("Modals and pages") requires preventing accidental loss of typed input on `Esc` / `X`, while `hasUnsavedInput` ensures the guard only fires when actual input exists.

## 3. How it was tested

- **`sawp-frontend` build (`npm.cmd run build` — `tsc -b && vite build`):** Passed (0 errors, 2119 modules built).
- **`sawp-frontend` lint (`npm.cmd run lint` / `npx.cmd oxlint` on the 4 modified files):** 0 errors (3 pre-existing `react(set-state-in-effect)` warnings on modal reset effects).
- **`tools/check_user_text_ids.py`:** Not run because Python is not installed in this Windows environment; `git grep` over the 4 modified files found no `UC-xx`, `BR-xx`, `OVR-xx`, or `MSGxx` ids.

## 4. Found, not changed here

- `ResubmitModal.tsx` still renders a `numberOfCopies` input when a parent resubmits a document request needing amendment; left untouched because it was outside this task's scope (Office Staff / School Board modals).
