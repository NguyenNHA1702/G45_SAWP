# Class transfer effective-date note and locked action button

## Problem

1. **School Board approval dialog (`BoardDecisionModal`):** Below `"Ngày có hiệu lực chính thức"`, the helper note said
   `"Mặc định theo ngày đề xuất của Giáo vụ (16/12/2026)..."`, but formatted the editable input state
   `officialEffectiveDate` instead of the date proposed by Office Staff (`request.classTransfer.effectiveDate`). As soon
   as the School Board picked another date in the input, the note text changed to claim that the Board's new date was
   what Office Staff had proposed.
2. **Office Staff requests table and mobile cards (`AdminRequestsManagementPage`):** When a Board-approved class
   transfer request had not yet reached its effective date, the disabled button `Chờ hiệu lực (16/12/2026)` had
   `white-space: nowrap` inside a fixed `180 px` right-aligned action column (`148 px` inner width). The button was
   wider than the cell and overflowed to the left over the `"TRẠNG THÁI"` status badge (`BGH đã duyệt (Chờ thực thi)`).
   Its inline `#94A3B8` background with `opacity: 0.75` and white text (plus `.btn--primary`'s box shadow on mobile
   cards) also looked muddy against the light green row background.

## Decision / guideline

- Keep the helper note truthful to the Office Staff's original proposal (`transfer.effectiveDate`), with clear wording
  when the proposed date is absent or already in the past so the input falls back to next Monday (`initialEffectiveDate`).
- Follow [docs/ui-guidelines.md](../ui-guidelines.md): widen the action column, let action button text wrap inside its
  cell instead of overflowing into adjacent columns, and style the locked waiting button with `.btn--outline` and
  `--text-secondary` on `#F1F5F9` without `.btn--primary`'s shadow.

## Changes

- [sawp-frontend/src/components/requests/BoardDecisionModal.tsx](../../sawp-frontend/src/components/requests/BoardDecisionModal.tsx)
  - Update the helper text below `#board-effective-date` to display `transfer.effectiveDate` when present (or explain the
    next-Monday default when missing or already past), keeping it independent of `officialEffectiveDate`.
  - Update the two `repeat(auto-fit, ...)` grids in the modal to `minmax(min(100%, ...), 1fr)` and add
    `flexWrap: 'wrap'` on the form footer button row.
- [sawp-frontend/src/pages/OfficeStaffPortal/AdminRequestsManagementPage.tsx](../../sawp-frontend/src/pages/OfficeStaffPortal/AdminRequestsManagementPage.tsx)
  - Widen the desktop table `minWidth` from `900` to `960` and column 5 (`THAO TÁC`) from `180` to `216` (`col 2` from
    `24%` to `22%`), and add `tabIndex={0}`, `role="region"`, and `aria-label` on the horizontal scroll wrapper.
  - Extract `renderExecuteTransferButton` shared by desktop rows and mobile cards so `lockedByEffectiveDate` renders a
    crisp disabled `.btn--outline` button (`Clock` icon, `#F1F5F9` background, `var(--color-input-border)` border,
    `var(--text-secondary)` text, `boxShadow: 'none'`, `opacity: 1`).
  - Allow wrapping (`whiteSpace: 'normal'`, `maxWidth: '100%'`, `textAlign: 'center'`, `lineHeight: 1.3`) on column 5
    action buttons so no button can bleed into the status column.

## Checks

- `cd sawp-frontend && npm run lint` (`oxlint`): 0 errors across 157 files (the 2 warnings reported on the two edited
  files are pre-existing `react(set-state-in-effect)` hooks).
- `cd sawp-frontend && npm run build` (`tsc -b && vite build`): succeeded.
- `node tools/user_text_reader.cjs` on both edited files: no requirement or message ids found in user-facing strings
  (`python` was not installed in PATH on this machine, so `tools/check_user_text_ids.py` could not run directly).
