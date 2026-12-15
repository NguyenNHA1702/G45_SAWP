# Demo data: brought up to date with the API, and enough data to demo every feature

Date: 15/12/2026 (UTC 17:40).

## Problem

The demo data (`SAWP.Backend/Infrastructure/Data/SeedData/demo-data.yaml`) and the API seeder that reads it
(`docs/demo/seed_demo_via_api.py`) were written for an older API and had fallen behind:

- **The script failed against the current API.** It signed in with a `username` (users sign in with their email,
  OVR-09), sent meal types that no longer exist (one standard lunch, OVR-14), created students with a class
  (`initialClassId`; placement is now a step of its own, UC-18), linked a second guardian to a student (a student has
  one guardian) and wrote the calendar as Admin.
- **Times were read seven hours late.** Contact notes were sent with a time without a zone, e.g. `"2026-11-02T15:00:00"`.
  The API reads such a time as UTC, which is 22:00 at school, so it refused all 100 of them as "in the future".
- **Requests sent on a past school day got today's date.** A request's submission date was the real `DateTime.UtcNow`,
  not the school clock. When the seeder moved the dev clock to 16/11/2026 and sent a document request, its submission
  date became 15/12/2026, so issuing it "on 16/11" was refused (MSG275: issue date before the submission date).
- **Missing data for a full demo.** Only one Parent account; nothing waiting on the demo day (no leave request for the
  Teacher or the School Board, no class transfer or document request at each step); no students without a class; no
  dish catalog or weekly menus from the API seeder (only the C# seed made them), so the menu screens were empty.
- **Documents out of date.** The README described `DbInitializerDemo.cs`, which no longer exists.

## What changed

- **`demo-data.yaml`**
  - Four Parent accounts (`parent1` to `parent4`), each the guardian record of named students; `parent1` manages three
    children (child switching, UC-49).
  - Six active students without a class (UC-18, UC-50).
  - A `demo_day` section: what each role finds waiting on 01/12/2026 at 07:30. Leave requests waiting for the Teacher,
    for the School Board, for more information, and one rejected; class transfers waiting for Office Staff, for the
    School Board and to be applied; document requests waiting for Office Staff, for the School Board and for the
    Parent's amendment; another request; Parent lunch cancellations; a re-attendance request; a superseded contact
    note; a comment, a reaction and acknowledged evaluations.
- **C# seed** (`DemoSeedData.cs`, `DbInitializer.cs`): the same Parent children, one guardian per student (an account's
  record, a sibling's, or a new one), and the students without a class. `DemoSeedDataTests` still checks that both
  seeders generate the same students and attendance.
- **API seeder** (`docs/demo/seed_demo_via_api.py`)
  - Fixed: sign-in by email, no meal types, class placement through `assign-students`, the calendar written by Office
    Staff, contact notes written by the homeroom Teacher (OVR-10).
  - Times sent as UTC (`utc_iso`), the way the browser sends them.
  - The dish catalog, the two weekly menu templates and template A applied to every service day (`seed_menus`), as the
    C# seed does.
  - A one-page PDF uploaded (`upload-attachment`) before a document request is endorsed to the Board (MSG261) or issued
    to the Parent.
  - The demo-day step (`seed_demo_day`). The approved class transfer takes effect on the demo day, so Office Staff can
    apply it in the demo: the app refuses to apply a transfer before its effective date, and a date a week later would
    have needed a clock move.
- **Backend:** `RequestWorkflowEngine` (class transfer, document, other request) and `LeaveRequestService` stamp the
  submission date from the school clock (`ISchoolClock.UtcNow`). In production that is the real time, so nothing
  changes there; with the dev clock moved, a request gets the day it was sent.
- **README:** the section "Demo data (`SeedData/demo-data.yaml`)" replaces the one about `DbInitializerDemo.cs`.

## What the demo data covers

Checked on a fresh database after the API seeder (0 errors):

| Area | Use cases | Data |
|---|---|---|
| Accounts | UC-01 to UC-06, UC-14, UC-54, UC-55 | Every role; 142 guardians with an email and no account, for creating Parent accounts |
| Students and classes | UC-07 to UC-13, UC-15 to UC-21 | 165 students, 7 classes, 6 students without a class, 6 Teachers without a class; the class import needs a new Draft year, created in the demo |
| Calendar | UC-20 | A holiday and a makeup Saturday |
| Attendance | UC-22 to UC-25, UC-29 | 41 school days of sheets, 100 contact notes, absences without a note, a re-attendance request; the demo day's sheets are empty |
| Leave | UC-26 to UC-28 | Approved, pending, forwarded to the Board, more information asked, rejected |
| Lunch | UC-30 to UC-36 | 51 service days with menus, 128 registered students, locked past days, 10 days ahead, two cancellations |
| Requests | UC-37 to UC-45 | Transfers and documents at every step, an issued document with its file, another request |
| Notifications | UC-46 to UC-48 | 5 announcements (everyone, Teachers, class 1A) and the workflow notifications |
| Dashboards and reports | UC-49 to UC-53 | Follow from the data above |
| Contact book | UC-56 to UC-59 | 49 class posts (one pinned, one with comments locked), 1113 evaluations, acknowledgements with feedback |
| Audit log | UC-55 | 980 entries from the seeding itself |

## Tests

- Unit tests: 1154/1154 pass.
- The API seeder was run three times on a new database (`SAWP_DEMO_CHECK`, never `SAWP_DB`): first 102 errors (the
  three problems above), then 1, then 0. A fourth run applied the approved transfer as Office Staff on the demo day
  (MSG35). The row counts per table were checked against the table above. The database was
  dropped afterwards.

## Left open

- A past school day with no saved sheet, for the "fill in a missing day" flow of UC-23, is not in the data: every day of
  the history is saved. The demo can show a correction of a saved sheet instead.
- No Parent account is waiting for activation and none is deactivated: the demo creates them (UC-14, UC-54).
- Other code still uses `DateTime.UtcNow` where the school clock would be right (GAP-03 names one place); only the
  submission dates were changed here.
