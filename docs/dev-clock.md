# The development clock (`/api/dev/clock`)

Use it when a behaviour depends on the date or the time of day: the kitchen cutoff at 08:15, "today's" attendance,
school days, school week numbers, deadlines. It moves the **school clock** of a running API, without a restart and
without changing the computer's clock. Written on 13/12/2026; where this page and the code disagree, the code wins
(`API/Controllers/DevClockController.cs`, `Infrastructure/Common/SchoolClock.cs`).

## The endpoint

Available when the API runs in the Development environment (or with `Demo:AllowClockOverride` set to `true`);
otherwise it answers 404. It needs no sign-in, so never enable it on a server that real users reach.

| Request | What it does |
|---|---|
| `GET /api/dev/clock` | Reads `schoolNow`, `schoolToday`, `utcNow`, `isOverridden`, `offsetSeconds` |
| `POST /api/dev/clock` with `{"schoolTime": "2026-12-14T07:30:00"}` | Sets date and time |
| `POST /api/dev/clock` with `{"date": "2026-12-14"}` or `{"time": "08:20"}` | Sets one of them, keeps the other |
| `DELETE /api/dev/clock` (or `POST /api/dev/clock/reset`) | Back to the real clock |

Times are school time (Vietnam). Send them without `Z` or `+07:00`.

```bash
curl http://localhost:5299/api/dev/clock
curl -X POST -H 'Content-Type: application/json' -d '{"schoolTime":"2026-12-14T07:30:00"}' http://localhost:5299/api/dev/clock
curl -X DELETE http://localhost:5299/api/dev/clock
```

```powershell
Invoke-RestMethod -Method Post -Uri http://localhost:5299/api/dev/clock -ContentType 'application/json' -Body '{"schoolTime":"2026-12-14T07:30:00"}'
Invoke-RestMethod -Method Delete -Uri http://localhost:5299/api/dev/clock
```

To step by days, use `docs/demo/clock-shift.sh forward`, `back`, `+7` or `-3 08:10` (`clock-shift.ps1` or `.bat` on
Windows).

## How it behaves

- The clock keeps running from the time you set.
- The value lives in the API's memory: a restart returns to real time.
- It is one value for the whole API. Everyone using that API sees it, so check `GET` first, do not move the clock of an
  API someone else is using, and `DELETE` when you are done.
- The web client follows it through `GET /api/clock` (see the next section): a development build (`npm run dev`) asks
  at start and every 5 seconds. A value a page worked out when it opened (a default date, the current week) changes after
  a reload.
- Data already saved keeps its dates. Moving the clock back can leave records that lie "in the future".

## The server time for the web client (`/api/clock`)

`GET /api/clock` answers `{"utcNow": "...", "utcOffsetMinutes": 420}` in every environment, without sign-in: the
instant of the school clock and the school time zone. The web client uses it so that a device with a wrong clock or
another time zone still shows the right school date. It only reads; moving the clock stays with `/api/dev/clock`.

To test the web client on a wrong device clock, give the browser another clock and time zone and leave the API alone
(Playwright: `page.clock.install({ time })` and `test.use({ timezoneId })`).

## What stays on real time

On purpose: sign-in tokens, account links and their expiry, sign-in limits, audit log timestamps, and most "saved at"
columns. A record created under a moved clock can therefore show a creation time that does not match its school date.

Not yet following the school clock (check the code before relying on a moved clock for these): on the server, the
current school week of a contact book evaluation (`EContactBookService.ComputeCurrentSchoolWeek`) and the date checks of
the student Excel imports (birth date in the future, age against the grade when no school year gives a start date).

## Writing code that works with it

**Server.** Take "now" and "today" from `ISchoolClock` (`_clock.Now`, `_clock.Today`) for every school rule. To compare
a UTC value sent by a client with "now", convert it first: `_clock.ToSchoolTime(utcValue) > _clock.Now`. Keep
`DateTime.UtcNow` for technical time (the list above).

**Web client.** Never ask the device what day it is. From `src/utils/date.ts`:

- `schoolNow()` or `todayIso()` for calendar work: defaults, date limits, "is this in the future", the current week.
  `schoolNow()` shows the school's wall-clock time in its local fields; never call `toISOString()` on it.
- `serverNow()` for a timestamp sent to the server, and `schoolInputToInstant(value)` for a date and time the user typed.
- `new Date()` / `Date.now()` only for temporary ids and timers. Do not judge token expiry in the client: the server
  answers 401 and the client signs out.

**Unit tests.** Do not call the endpoint. Mock `ISchoolClock`, and build the test's dates from the mocked values, never
from `DateTime.UtcNow`: a test that mixes both passes or fails depending on the day it runs.

## Testing against a running API

1. `GET /api/dev/clock` and note whether someone already moved it.
2. Set a **school day** when the test records attendance or leave; weekends and holidays are refused.
3. Make the test take "today" from `schoolToday`, not from its own machine.
4. For a cutoff, run the "before" part at 07:30, set 08:20, then run the "after" part. No restart is needed.
5. `DELETE /api/dev/clock` at the end, also when the test fails.

A test that fails only with a moved clock usually points at a place that reads the real clock. Report it rather than
working around it in the test.
