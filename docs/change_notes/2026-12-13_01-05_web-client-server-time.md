# The web client follows the server's time, not the device's

- **Written:** 13/12/2026 (UTC, see the file name).
- **Branch:** `feature/update-import-guardian` (a separate change from the update import). Built and tested; not
  committed or merged when this note was written.

## The problem, with examples

The server judged the school rules with its own clock, but the web client trusted the device:

- A computer set three days ahead read a new sign-in token as expired and sent the user back to the sign-in page.
- A computer a few minutes fast could not save a contact note with the pre-filled time.
- Default dates and "today" followed a wrong device date or another time zone.
- The date of a contact book evaluation was stored as the device sent it.

## What changed

- New `GET /api/clock` (open, read only): the school clock's instant and the school time zone offset.
  `ISchoolClock` gained `UtcNow`.
- `utils/date.ts`: every build reads `/api/clock` (every 5 seconds in development, every 5 minutes otherwise).
  `schoolNow()` gives the school's wall-clock time, `serverNow()` the instant, `schoolInputToInstant()` converts a typed
  time. Stored timestamps are shown in school time.
- The attendance, boarding, meal headcount, lunch, administrative request and contact note screens and the school year
  and certificate dialogs use these instead of the device's date.
- The client no longer judges whether a token has expired; the server's 401 signs the user out.
- The server sets the date of a contact book evaluation; `evaluationDate` left the create request.

## How it was tested

- Unit tests: 1117 of 1117 pass, with a new case for the evaluation date.
- New system test `36_wrong_device_clock`: a browser days off and in the New York time zone signs in, gets the school's
  today on the leave form, saves a contact note with the pre-filled time, and is signed out when the server refuses
  the token. All pass.

## Left open

- An API that does not have `/api/clock` yet (an older build still running) leaves the client on the device's clock and
  no longer follows the Development clock: restart the API after updating.
- On the server, the current week of an evaluation and the student import date checks still use the real clock.
- `25_screen_sizes`, parent attendance at 320 px, fails: the Sunday column sticks out. It fails the same way without
  this change and was not fixed here.
