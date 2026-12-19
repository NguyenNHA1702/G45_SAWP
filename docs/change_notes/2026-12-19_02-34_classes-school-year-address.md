# Classes page: the shown school year is in the address

- **Written:** 19/12/2026, 02:34 UTC. The change was made on 18/12/2026 (notes `2026-12-18_03-23` and `2026-12-18_12-14`,
  together with other changes) and moved to its own branch `feature/classes-school-year-address` (from `main` after pull
  request #115).
- This note describes the app on that day. Where it disagrees with the code or with `srs-overrides.md`, they win.

## Problem

- Office Staff choose a school year on the classes page (`/classes`), but the address did not change. A reload, a link
  sent to a colleague or the way back from another page opened the active year again, not the one being worked on.
- After "Khởi tạo năm học", the page loaded the years again without the new one's id, so it could jump back to the
  active year while the new year's empty class list was shown.
- `/classes?schoolYearId=120` (an id that names no school year, e.g. a hand-edited link) silently showed the current
  year; nothing told the user why the year in the address was ignored. Values that are not ids (`abc`, `0`, `-1`) were
  dropped the same way.

## Requirement

The page shows the year the address names, keeps the address in step with the year on screen, and says so when the
address names no school year (18/12/2026; UC-14).

## What changed

`pages/OfficeStaffPortal/ClassesPage.tsx`:

- **Address follows the shown year:** whenever the shown year changes (the year selector, a new year, the first load),
  the address is set to `?schoolYearId=<id>` with `replace`, so no extra history entry is made; other parameters stay.
- **Address opens its year:** on the first load the value of `?schoolYearId=` is passed to `loadSchoolYears` as typed.
  The page shows that year when it exists; otherwise the active year (or the newest), with the toast "Không tìm thấy năm
  học này; đang hiển thị năm học hiện tại." An empty `?schoolYearId=` names no year and opens the current year without
  a notice.
- **A new school year stays shown:** after "Khởi tạo năm học" the years are loaded again with the new year's id, so the
  new year is the one shown, in the selector and in the address. Activating a draft year does the same with that year.

## How it was checked

- Type check and web build pass; lint shows the same warnings as `main`; `tools/check_user_text_ids.py` finds none.
- In the browser as office1 on a copy of the demo database: choosing another year puts its id in the address, and a
  reload keeps it; `?schoolYearId=` with 120, `abc`, 0, -1, 1.5 and script text each shows the current year, the notice,
  the address with the current year's id and other parameters kept; an empty value shows no notice; a newly created
  school year is the one shown afterwards, with its id in the address.

## Left open

- What will happen if there are no school year? Should we show user an error page?
