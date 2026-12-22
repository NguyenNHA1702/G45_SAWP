# Demo seeder sends independent requests at the same time

## Problem

`docs/demo/seed_demo_via_api.py` sent its 2,969 requests one after another and took 186 seconds. Two kinds of request took
about 70% of that: 1,358 weekly evaluations (70 s) and 656 attendance sheets (61 s).

## What changed

- `seed_demo_via_api.py`: the new `Api.call_all` sends requests that do not depend on each other 8 at a time and waits for
  all of them. It is used for the attendance sheets of one session, the evaluations of one class in one week, and the
  lunch registrations. The days still run in order: the school clock moves only after every request before it has ended.
- New option `--parallel N`. `--parallel 1` sends one request at a time, e.g. to find the cause of an error.
- `common.sh`: the API that `start-fresh.sh` starts writes no log line per SQL query. An API started by hand logs as before.

Creating the students stays one at a time: siblings share a guardian record, which must exist before the second child.

## How it was tested

- Two new, empty databases were filled on the same computer: one request at a time in 186 s, 8 at a time in 73 s, both with
  0 errors and the same number of rows in every table.
- Attendance records, evaluations and lunch registrations were compared with a database filled one request at a time:
  the same rows. Only the time within a day of an evaluation differs, as between any two runs.
- `start_api` of `common.sh` started the API for this run. `start-fresh.sh` as a whole was not run.
