# Change notes and docs describe their checks in the team's own terms

- **Written:** 19/12/2026, 00:49 UTC.
- **Branch:** `docs/remove-outer-repo-references`, from `main` after pull request #106.
- This note describes the documents on that day. Where it disagrees with the code or with `srs-overrides.md`, they win.

## The problem

Many change notes, `cleanup-backlog.md` and `requirements-gaps.md` described how a change was tested with names from a
test suite that is not part of this repository: spec numbers ("Specs 23 and 25 pass"), file paths
(`tests/system/specs/42_phone_contact.spec.ts`), test ids and scripts. A team member cannot open those files, so the
lines said nothing they could repeat. `docs/use-case-ids/converted_files.tsv` named every converted file by its full
path on one developer's computer (`/home/<user>/coding/<folder>/code/...`).

## What changed

- **35 change notes** (12/12 to 18/12/2026), `cleanup-backlog.md` and `requirements-gaps.md`: each such line now says
  what was checked and how a team member can repeat it with what this repository has: in the browser, with the device
  toolbar at a phone width, with Lighthouse or axe, with network throttling, or through the API. Nothing else in these
  files changed. The change notes README loses the same kind of remark in one row.
- **`docs/use-case-ids/convert_uc_ids.py`** writes each converted file to `converted_files.tsv` by its path from the
  repository root (`docs/import-spec.md`), and compares paths the same way, so the log is the same on every computer.
  The 136 rows of the log were rewritten to these paths.

## How it was checked

- A search of the repository for spec numbers, `.spec.ts`, `tests/system`, recording and demo video names, and
  local folder paths finds none left. "Playwright" in `dev-clock.md` and `import-workflow-redesign.md` names the tool,
  not a test suite, and stays; the remaining matches are ordinary words ("recording attendance", the
  `RecordingWorkQueue` test class).
- `convert_uc_ids.py --check` on two files of the log still answers "converted before".

## Left open

- None.
