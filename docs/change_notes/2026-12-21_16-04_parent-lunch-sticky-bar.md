# Parent lunch page: monthly registration sticky bar and compact rule summary

- **Written:** 21/12/2026, 16:04 UTC, branch `Tung` (based on `main` `ca173f7`).
- This note describes the app on that day. Where it disagrees with the code or with `srs-overrides.md`, they win.

## Problem

On `/parent/lunch`, Parents registering a whole month (for example `2027-01` with 19 open days) had to scroll back up to
the rule banner at the top of the page to click "Chọn tất cả ngày còn mở (19)" and "Đăng ký ngay (19 ngày)". When dates
were selected, two identical primary buttons appeared at once ("Đăng ký ngay" in the rule banner and "Xác nhận đăng ký"
in the selection bar between the KPI cards and the calendar). The full rule banner above the KPI cards also pushed the
calendar further down the screen.

## Requirement

Keep the existing API, backend logic and one-standard-meal behaviour (OVR-14) unchanged, while making monthly lunch
registration easy to reach from anywhere on the calendar and keeping only one primary action button visible at a time
(`docs/ui-guidelines.md`).

## What changed

- `sawp-frontend/src/pages/ParentPortal/ParentLunchPage.tsx`:
  - Replaced the top rule banner with a compact row of two summary badges (`Hạn đổi trong ngày: …`, `Kỳ ĐK tháng: 25–28 cuối tháng`), and moved the full rule card below the registration history table. The rule card also notes that outside the 25–28 reminder window, Parents can still register for open days before the cutoff.
  - Removed the duplicate "Chọn tất cả ngày còn mở" and "Đăng ký ngay" buttons from the top banner.
  - Added a single `Chọn cả tháng (N)` outline button in the calendar header (shown only while open days remain and nothing is selected) for Parents who want to select the whole month and uncheck a few days before confirming.
  - Replaced the static selection bar with a sticky `.lunch-sticky-bar` placed immediately after the calendar card:
    - When dates are selected: shows the selection count badge, truncated `dd/MM/yyyy` date list (hidden below `640px`), `Bỏ chọn` (`.btn--outline`) and `Xác nhận đăng ký (N ngày)` (`.btn--primary`).
    - When nothing is selected and open days remain: shows the open-day count and one `Đăng ký cả tháng (N)` primary button (`.btn--primary`) that opens the confirmation modal directly.
    - When no open days remain and nothing is selected: hidden.
- `sawp-frontend/src/styles/components.css`:
  - Added `.lunch-sticky-bar`, `.lunch-sticky-bar--selected`, `.lunch-sticky-bar__info` and `.lunch-sticky-bar__actions`.
  - Below `768px`, sets `bottom: calc(76px + env(safe-area-inset-bottom, 0px))` so the sticky bar sits above `.mobile-bottom-nav`.
  - Below `640px`, hides `.lunch-sticky-bar__dates` and gives buttons `min-height: 44px` spanning the row.

## How it was checked

- `npm run build` (`tsc -b && vite build`) and `npm run lint` (`oxlint`, 0 errors) in `sawp-frontend` after merging `origin/main`.
- `python tools/check_user_text_ids.py` from the repository root: `0 text(s) with a requirement id in 358 source files.`

## Left open

- Manual visual verification at `360 x 640`, `320 px` wide, `1024 x 768` and `200%` zoom, plus Lighthouse/axe contrast check, should be done by hand on the running page.
