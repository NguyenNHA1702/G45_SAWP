# Demo data: C# seed off by default, parent1's children have lunch for the whole month, only the team's phone numbers

## Problem

- In Development the API filled a new database with the C# demo seed (`Seed:DemoData` was `true` in
  `appsettings.Development.json`). That data has no waiting requests, notifications or contact book, so it does not fit
  a demo. It also blocked the real demo seeder, `docs/demo/seed_demo_via_api.py`, which stops when the database
  already has students. Everyone had to turn the setting off in `appsettings.Local.json` first.
- Lunch days were opened and registered only for ten school days from the demo day (01/12 to 14/12/2026). The lunch
  calendars of the children of `parent1@gmail.com` (HS001 in 1A, HS031 in 1B, HS077 in 2A) were therefore
  empty for the second half of December.
- The staff, Teacher and Parent accounts had made-up phone numbers (e.g. `0912345678`), and so did the demo import files. The
  app opens calls and Zalo chats from these numbers, so a click in a demo could reach a stranger.

## What changed

- `appsettings.Development.json`: `Seed:DemoData` is `false`. A new Development database gets the demo accounts, the
  school year and the classes 1A-1C. The C# seed stays in the code; set it to `true` in `appsettings.Local.json` to use it.
- `demo-data.yaml`: new list `demo_day.lunch_whole_month_students` (`[1, 31, 77]`). These students are registered for every school
  day from the demo day to the end of its month.
- `seed_demo_via_api.py`: opens the lunch service days, with their menus, to the end of that month and registers the listed
  students for all of them. The other registered students keep their ten days, so days are left to register in a demo (e.g. as
  `parent2@gmail.com`).
- Phone numbers: every number in `demo-data.yaml` is one of the four of `students.pools.phones`, which belong to the team.
  Each Teacher has the number written in the file; `DbInitializer.cs` no longer makes one up from the Teacher's number.
- `make_import_xlsx.py`: new rows and changed phones use the same four numbers (`DEMO_PHONES`). A row that changes a
  guardian's phone gets another number than the stored one. The deliberately wrong `12345` stays.
- New unit test `DemoSeedDataTests.Every_phone_number_is_one_of_the_teams_own_numbers`.
- `README.md`, `FIRST_ADMIN_SETUP.md` and the texts of `reset-db.sh` / `reset-db.ps1` describe the new default.

Existing databases do not change. Run `docs/demo/start-fresh.sh` to get the new data (it drops the database).

Two meals stay cancelled as the demo's examples of a Parent's cancellation: 03/12/2026 for HS001, 01/12/2026 for HS031.

## How it was tested

- Backend unit tests: 1,239 passed. The students and attendance of both seeders are still the same
  (`DemoSeedDataTests.Dump_matches_the_python_script`, compared with `--dump-rules`).
- The API was started in Development on a new, empty database without a `Seed` setting in `appsettings.Local.json`, then
  `seed_demo_via_api.py` was run on it: 0 errors. Lunch days served in December: 23 (01/12 to 31/12). HS001 has a
  registration on all 23, of which 22 are active (03/12 is cancelled); HS002 has 10 (to 14/12), as before.
- HS031 and HS077 were added to the list after that run. A second new database was seeded up to the lunch step: HS001, HS031
  and HS077 each have a registration on all 23 days.
- Phone numbers: in the database seeded this way, every phone number of the accounts and guardians is one of the four.
  `make_import_xlsx.py --check` on it: every student and staff file gave its expected preview; the class files were
  skipped (they need a Draft school year and hold no phone numbers).
- `reset-db.ps1` was not run (only its texts changed).

## Left open

- The sample rows of the import templates (`StudentImporter.cs`, `StaffImporter.cs`), the form hints and the message about a
  wrong phone number still show example numbers such as `0912345678`. They are app texts, not demo data.
