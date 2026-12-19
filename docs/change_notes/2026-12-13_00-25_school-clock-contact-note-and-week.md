# A moved school clock: contact notes and the contact book week

- **Written:** 13/12/2026, 00:25 UTC.
- **Branch:** `feature/update-import-guardian` (a separate change from the update import). Built and tested; not
  committed or merged when this note was written.

## The problem, with an example

The Development clock (`/api/dev/clock`) was set to 09:00 on 14/12 while the real date was 13/12.

- A homeroom Teacher saved a contact note with the time 09:00 on 14/12. The server compared it with the **real** time
  and refused it as lying in the future. The dialog also filled the field from the device's clock.
- The School Board opened the class contact book. The week list marked week 15 (07/12 – 13/12) as the current one,
  although the school clock was in week 16.

Outside Development the two clocks agree, so users of a deployed school were not affected.

## What changed

- `AttendanceService.AddContactNoteAsync`: the contact time is compared with the school clock, with the same 5 minutes
  of tolerance.
- `ContactNotesModal`, `utils/schoolWeeks.ts`, the evaluation date of `TeacherContactBookPage` and the date shown on
  `EContactBookPage` use `schoolNow()` instead of the device's clock.

## How it was tested

- Unit tests: a new case saves a contact note with a clock moved 30 days ahead; two older cases used the real time
  and now use the test clock.
- In the browser: the contact note and the read-only contact book, with the school clock moved ahead (`/api/dev/clock`).

## Left open

Other screens still take "today" from the device's clock, for example the attendance page, the meal headcount page and
the month lists of the lunch and request pages.
