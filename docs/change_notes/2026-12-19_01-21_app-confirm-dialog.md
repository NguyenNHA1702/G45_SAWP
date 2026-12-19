# Confirmations use the app's dialog instead of the browser's box

- **Written:** 19/12/2026, 01:21 UTC. The change was made on 18/12/2026 together with other popup fixes and moved to its
  own branch `fix/confirm-dialog` (from `main` after pull request #109).
- This note describes the app on that day. Where it disagrees with the code or with `srs-overrides.md`, they win.

## Problem

Thirteen confirmations still used the browser's own box (`window.confirm`). That box looks different in every browser,
has no title, labels its buttons "OK" and "Cancel" whatever the action, stops the whole page while it is open, and does
not follow the app's colours, text sizes or phone layout. Example: a Teacher deleting a contact book comment saw a grey
browser box with the message and "OK", while the rest of the app asks in its own dialog.

## Decision

`docs/ui-guidelines.md` ("Modals and pages") wants one dialog style across the app. The app already has a confirmation
dialog for the whole app (`contexts/ConfirmContext.tsx`, `useConfirm()`), so every confirmation uses it, with a title
and a confirm button that names the action.

## What changed

Each `window.confirm(...)` became `await confirm({ title, body, confirmText })`, with the same question as before:

| Screen | Confirmation | Title / confirm button |
|---|---|---|
| `AssignTeacherModal.tsx` | Remove the homeroom Teacher | Gỡ giáo viên chủ nhiệm / Gỡ |
| `ClassDetailModal.tsx` | Remove the chosen students, or one student, from the class | Gỡ học sinh khỏi lớp / Gỡ khỏi lớp |
| `StudentDetailModal.tsx` | Change a student's status (two places) | Chuyển trạng thái học sinh / Chuyển trạng thái |
| `AdminRequestsManagementPage.tsx` | Apply a class transfer | Thực thi chuyển lớp / Thực thi chuyển lớp |
| `AdministrativeRequestsPage.tsx` | The Parent cancels a request | Hủy đơn / Hủy đơn, with "Không" to keep it |
| `EContactBookPage.tsx` | The Parent deletes a comment | Xóa bình luận / Xóa |
| `TeacherContactBookPage.tsx` | Delete a post, delete a comment (MSG45) | Xóa bài viết, Xóa bình luận / Xóa |
| `AttendancePage.tsx` | Unlock and lock a sheet | Mở khóa bảng điểm danh / Mở khóa; Khóa lại bảng điểm danh / Khóa lại |
| `AttendancePage.tsx` | Leave a sheet with unsaved marks (another tab, class, day or session) | Bỏ thay đổi chưa lưu? / Bỏ thay đổi, with "Ở lại" |

The attendance sheet's check for unsaved marks (`guardDirty`) now waits for the answer, so the handlers that call it
(tabs, class, date, session) are `async`. Each handler reads the chosen value before it waits, so the value used is the one
chosen, whatever the controlled select shows while the dialog is open.

## How it was checked

- Type check and web build pass; lint shows the same warnings as `main` (101); `tools/check_user_text_ids.py` finds
  none.
- No `window.confirm` call is left in `sawp-frontend/src`.
- In the browser on a copy of the demo database: deleting a contact book comment asks in the app's dialog, "Hủy"
  keeps it and "Xóa" deletes it, with no browser box shown; the other contact book flows work as before.

## Left open

- None.
