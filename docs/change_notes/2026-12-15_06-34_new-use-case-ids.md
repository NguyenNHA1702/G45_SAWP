# New use case ids in the code and its documents (15/12/2026)

## Problem

On 14/12/2026 the use cases were renumbered: UC-01 to UC-59 without gaps, in the order of the SRS (OVR-69). The submitted reports
use the new ids, but the code still cited the old ones. Most numbers now name another use case, so an old comment misleads.

Example: a comment said `(UC-53 A8)` for the staff code correction. UC-53 is now "View Administrative Request Reports"; Manage
User Accounts is UC-54.

## Decision

- OVR-69 replaces OVR-62 ("ids are never renumbered").
- The map and the converter are in [docs/use-case-ids/](../use-case-ids/README.md).

## What changed

- **Converted in one pass:** every old id in code comments, `#region` names, message contexts of `SystemMessages.cs` and
  `messages.ts`, the demo data comments and the documents in `docs/`. That is 145 files, listed in
  `docs/use-case-ids/converted_files.tsv`, so no file is converted twice.
- **Removed use cases** have no new id, and some old numbers (UC-54 to UC-59) now name other use cases:
  - In `docs/srs-overrides.md` such an id is written as "the former UC-xx", with its name.
  - Code comments now name the use case that covers the code today. The forced change of a temporary password is UC-04
    Change Password (BR-80), since the password reset of the old UC-60 is gone (OVR-40). The notice broadcast is UC-48.
  - Comments about the old UC-54 to UC-57 functions are dropped.
- **`docs/srs-overrides.md`:**
  - new entry OVR-69;
  - OVR-62 is marked as replaced.
- **Not changed:**
  - Unit test method names such as `UC67_Create_…` and `UC09A6_…`: Report 5.1 lists the tests by these names.
  - Older change notes and migrations: they are records of their day.
  - `docs/use-case-ids/lines_to_update.tsv`: it is the list of 14/12, made before this change.
- **One user-facing text fixed:** the class transfer refusal showed "… đang trong quá trình xử lý (UC-37 E1)." with the use
  case id. `RequestWorkflowEngine.SubmitClassTransferRequestAsync` now uses the text of MSG216, which has no id.

## Tests

- Backend build and frontend type check pass.
- All unit tests pass.
- No system test checks the changed message.

## Left open

- The system test specs (outside this repository) and Jira still use the old ids.
