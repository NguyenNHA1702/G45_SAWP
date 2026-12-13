# Simplify borders and shadows across the administrative requests flow

Date: 13/12/2026 (09:47 UTC)

## Problem

The administrative requests pages for all three participating roles (Parent, Office Staff, and School Board) and their shared modals still used heavy `1.5px–3px solid #1E293B` borders and hard offset shadows (`2px 2px 0 #1E293B`, `4px 4px 0`, `8px 8px 0 #1E293B`) on cards, stat widgets, segmented tabs, filter bars, table wrappers, status badges, and modal sub-cards. For example, `RequestHistoryModal` rendered a custom fixed overlay with a `3px solid #1E293B` border and `8px 8px 0 #1E293B` shadow instead of `GeometricModal`, and `AdministrativeApprovalPage` / `AdministrativeRequestsPage` / `AdminRequestsManagementPage` cards and `.request-card-hover:hover` retained dark hard-offset borders and shadows.

## Decision / Guideline

Follow [docs/UI_IMPROVEMENT_PLAN.md](../UI_IMPROVEMENT_PLAN.md) (Part 1.1 "Surface hierarchy & thinner borders across controls" and Part 2 "Thinner borders & softer shadows") and [docs/ui-guidelines.md](../ui-guidelines.md) ("Modals and pages"):

- Replace heavy `#1E293B` borders and hard offset shadows on cards, stat cards, segmented tab bars, filter toolbars, table containers, and sub-cards with `var(--border-subtle)` and `var(--shadow-soft)`.
- Thin status badges, type tags, and semantic alert/info boxes to `1px–1.5px` pastel/semantic borders.
- Keep `.btn--primary` dark border styling unchanged.
- Migrate `RequestHistoryModal` to `GeometricModal` so it shares the standard modal surface, Esc handling, and no-outside-click-close behaviour.

## What changed

- [sawp-frontend/src/pages/ParentPortal/AdministrativeRequestsPage.tsx](../../sawp-frontend/src/pages/ParentPortal/AdministrativeRequestsPage.tsx): Softened header icon badge, segmented tab bar and active tabs, loading/empty states, request cards, history/cancel buttons, status pills, result/alert boxes, and transfer/document/other form cards.
- [sawp-frontend/src/pages/OfficeStaffPortal/AdminRequestsManagementPage.tsx](../../sawp-frontend/src/pages/OfficeStaffPortal/AdminRequestsManagementPage.tsx): Softened header icon badge, 5 stat widgets, filter bar, desktop table wrapper and row/header dividers, type tags, and status pills.
- [sawp-frontend/src/pages/SchoolBoardPortal/AdministrativeApprovalPage.tsx](../../sawp-frontend/src/pages/SchoolBoardPortal/AdministrativeApprovalPage.tsx): Softened header icon badge, 4 clickable stat widgets and icon boxes, filter bar, loading/empty states, request cards (replacing `4px 4px 0` / `2px 2px 0 #1E293B` shadows with `var(--shadow-soft)`), type tags, and endorsement/decision boxes.
- [sawp-frontend/src/components/requests/RequestHistoryModal.tsx](../../sawp-frontend/src/components/requests/RequestHistoryModal.tsx): Migrated from a custom `3px solid #1E293B` / `8px 8px 0 #1E293B` overlay to `GeometricModal` with `var(--border-subtle)` and `var(--shadow-soft)` timeline cards.
- [sawp-frontend/src/components/requests/BoardDecisionModal.tsx](../../sawp-frontend/src/components/requests/BoardDecisionModal.tsx), [ResubmitModal.tsx](../../sawp-frontend/src/components/requests/ResubmitModal.tsx), [StaffReviewDocumentModal.tsx](../../sawp-frontend/src/components/requests/StaffReviewDocumentModal.tsx), [StaffReviewTransferModal.tsx](../../sawp-frontend/src/components/requests/StaffReviewTransferModal.tsx): Softened summary boxes, alert boxes, decision option cards, and segmented action buttons from `2px–2.5px` dark/hard-shadow borders to `var(--border-subtle)` / `1.5px` semantic borders and `var(--shadow-soft)`.
- [sawp-frontend/src/styles/components.css](../../sawp-frontend/src/styles/components.css): Softened `.request-card-hover:hover` from `3px 3px 0 #1E293B !important` to `0 4px 12px rgb(30 41 59 / 0.08) !important`.

## Verification

- Verified with `git grep` across all changed files that no `#1E293B` borders or hard `#...` `boxShadow` offsets remain outside `.btn--primary`.
- Ran `tsc -b && vite build` in `sawp-frontend` after the final edit; the production build succeeded with 0 errors.

## Left open

- Visual/axe browser check at 360 px (Parent) and 1024 px (Office Staff, School Board) was not run in this session.
