# Demo data: a full grade 1 class, 1D (35 of 35)

- **Written:** 20/12/2026, 05:31 UTC, branch `feature/demo-class-1d-full` (from `main`).
- This note describes the app on that day. Where it disagrees with the code or with `srs-overrides.md`, they win.

## Problem

Every class of the demo data had room left (20 to 26 students for a capacity of 35), so a demo could not show what
happens with a full class: the class card at 35/35, assigning one more student, or a transfer into a full class.

## Requirement

Add one more grade 1 class with 35 of 35 students to the demo data (20/12/2026).

## What changed

- `SAWP.Backend/Infrastructure/Data/SeedData/demo-data.yaml`:
  - new class `1D` (grade 1, capacity 35, 35 students), listed **after** 5A. Students are numbered in the order of the
    class list, so the students of the other classes keep their numbers (HS001-HS159, e.g. parent1's HS077 in 2A). 1D
    has HS160-HS194; the six active students without a class move from HS160-HS165 to HS195-HS200;
  - new homeroom teacher `teacher14@sawp.edu.vn` / `GV014`, "Cao Minh Châu", grade 1 (the three grade 1 teachers already
    have a class).
- Both seeders read the file, so the API seeder (`docs/demo/seed_demo_via_api.py`, run by `start-fresh.sh`) and the C#
  development seed create 1D, its teacher and its students without other changes; lunch, attendance and the other
  rules apply to the new students as to every student.
- `DemoSeedDataTests`: the counts are now 8 classes, 194 students in classes, 200 in all and 14 teachers; a new test
  checks that 1D is full and listed last (HS159 in 5A, HS160 and HS194 in 1D, HS195 without a class).
- `README.md` (demo data, "People") and the student code comment of `docs/demo/make_import_xlsx.py` give the new numbers.
  The README's old count, "165 students in 7 classes plus 6", counted the six students without a class twice: the
  classes held 159.

## How it was checked

- All 1,205 unit tests pass; `Dump_matches_the_python_script` with `SAWP_SEED_DUMP` gives the same students as
  `seed_demo_via_api.py --dump-rules` (200 rows, 35 of them in 1D).
- A fresh, empty database was seeded with `seed_demo_via_api.py` against this build: no errors, 5 classes created
  (with the 3 bootstrap ones, 8), 7 homeroom teachers assigned (with 1A's, 8), 200 students, 194 of them placed, so 1D
  holds its 35.

## Left open

- A demo database seeded before this change has no 1D; run `docs/demo/start-fresh.sh` to get it.
