# A guardian's corrected name and phone also reach the Parent account

- **Written:** 13/12/2026, 10:23 UTC.
- **Branch:** `feature/update-import-guardian`, on top of `main` after PR #95. Not committed when this note was written.
- **Requirements:** UC-09 A6 (OVR-39), UC-09 A2, UC-11; BR-69.

## The problem, with an example

A guardian record and its Parent account each store a name and a phone number. Office Staff correct Trần Văn Nam's phone
from 0911111111 to 0944444444, in the guardian form or with an update file. Only the record changed:

- the class roster reads the account first, so the Teacher still saw 0911111111;
- Nam's profile page showed 0911111111. When he changed only his address and saved, the old number was written back to
  the guardian record, and the school's correction was lost.

The guardian form already had this defect. The update import made it possible for many guardians with one file.

## What changed

- New `GuardianAccountContact.CopyToAccountAsync` copies the record's name and phone to the Parent account, in the same
  save. It does nothing for a guardian without an account. The sign-in email is never copied: it changes only through
  its confirmation link (BR-69).
- It is called wherever the school changes a guardian's name or phone:
  - the update import (`StudentImporter.Updates.cs`);
  - the guardian form (`StudentService.UpdateGuardianContactAsync`), also when the phone number is cleared;
  - a new-students import and the guardian forms, when they fill the empty phone number of an existing record.
- No screen, message or database column changed. The audit entry is still the one of the guardian record
  (`GUARDIAN_CONTACT_UPDATE`); there is no second entry for the account.

**Why a copy and not one shared field:** every account has a name and phone, staff accounts too, and several screens read
them from there. Reading a Parent's contact data only from the guardian record would be cleaner, but it changes many
queries.

## How it was tested

- Unit tests: 1127 of 1127 pass, with new cases for the update import, the form (new number, cleared number) and the
  filled empty phone.
- System tests: new `UC09A6_05` in spec 35 changes a name and phone with an update file, then the Parent saves their
  profile and both values stay; the guardian form is checked through its API. Specs 12, 18 and 35 pass.
- The class roster was not opened in a test. It reads the account's phone (`ClassRepository.cs`), which the tests check.

## Left open

- **Records that already differ** from their account are not repaired by this change, and an update file with the stored
  value counts as "no change". Saving the guardian form once repairs a record. This query lists them (not run):

```sql
SELECT g.Id, g.FullName, u.FullName AS AccountName, g.PhoneNumber, u.PhoneNumber AS AccountPhone
FROM Guardians g JOIN Users u ON u.Id = g.UserId
WHERE g.FullName <> u.FullName OR ISNULL(g.PhoneNumber, '') <> ISNULL(u.PhoneNumber, '');
```
