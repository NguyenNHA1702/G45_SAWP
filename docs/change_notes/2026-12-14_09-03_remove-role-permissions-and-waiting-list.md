# Role permissions, the monthly meal quota and the lunch waiting list are removed

## Problem

Three things were left from features that the SRS no longer has. None of them did anything, but they stood in the database and one
of them on the screen:

- **Role permissions.** The System Administrator could open `/admin/config`, clear "Duyệt đơn xin nghỉ học" for the Teacher role and
  save. The audit log wrote the change, and every Teacher could still approve leave: the API checks the role itself
  (`[Authorize(Roles = "Teacher,SchoolBoard")]`), never the permission.
- **The monthly meal quota.** The table `LunchMonthlyQuotas` had no screen, no service and no row.
- **The lunch waiting list.** `LunchRegistrations.IsWaitlisted` was only ever written as false, but about fifteen queries had to
  remember to leave waiting rows out of a meal count.

## Decision

OVR-68 (access is decided by the role of the account, BR-05 and BR-73) and OVR-71 (no quota and no waiting list) in
[srs-overrides.md](../srs-overrides.md).

## What changed

- Migration `20261214085606_RemoveRolePermissionsAndWaitingList`: drops `Permissions`, `RolePermissions`, `LunchMonthlyQuotas` and the
  column `LunchRegistrations.IsWaitlisted`. Before the column goes, it deletes rows that still wait: they were never counted as
  meals, and without the column they would turn into registrations. 37 tables become 34.
- Back end: the entities, their configurations and the seeding of permissions; `GET api/admin/permissions`,
  `PUT api/admin/roles/{id}/permissions`; the waiting list conditions in the lunch, leave and student services; `isWaitlisted` and
  `waitlistedCount` in the student history answer (the web client never showed them).
- Web client: the page `/admin/config`, its entry in the side menu and on the dashboard. The bottom bar of the phone view shows the audit
  log in its place. The old address goes to the overview page.
- Old audit entries `ROLE_PERMISSIONS_UPDATE` stay, and the audit log page still names them.

## Before you update your own database

The migration runs when the API starts. The dropped data cannot be brought back: `Down` creates the tables again, empty. Back up a
database you want to keep.

## Tests

- 1104 unit tests pass. The permission half of one test is gone; the rest of it is now
  `GetUserProfileLinks_ShowsTheGuardianRecordOfTheAccount`. The period report test lost its waiting row and "IgnoresWaitlist" in its name.
- A demo database made by the version before (37 tables, 12 permissions, 21 grants, 3 registrations set to waiting by hand) was
  upgraded by starting the new API: 34 tables, the 3 waiting rows gone, 159 students and 5245 registrations kept.
- The EF Core model and the snapshot have no difference.

## Open

- Report 5.1 still lists the method `UpdateRolePermissionsAsync`, and Report 5.3 has a system test that opens `/admin/config`.
