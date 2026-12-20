# Fix remaining multi-collection EF Core queries across services

- **Written:** 20/12/2026, 07:40 UTC, branch `main`.
- This note describes the app on that day. Where it disagrees with the code or with `srs-overrides.md`, they win.

## Problem

After splitting `EContactBookService.GetClassPostsAsync` (see
[2026-12-20_07-37_class-posts-query-split.md](2026-12-20_07-37_class-posts-query-split.md)), a scan of every
`.Include()` / `.ThenInclude()` query in `SAWP.Backend` (outside migrations and tests) found other queries combining
multiple collection navigations without `.AsSplitQuery()` or projection:

- `AuthService.GetProfileAsync`: joined `UserRoles`, `StaffProfile.HomeroomClasses`, and
  `Guardian.StudentGuardians -> Student.ClassAssignments -> Class` in one tracked query.
- `LunchService.NotifyLunchRegistrationWindowAsync`: loaded every active `Student` with both `StudentGuardians` and
  `ClassAssignments -> Class -> SchoolYear` only to collect distinct `Guardian.UserId` integers.
- `EContactBookService.UpdateClassPostAsync`: included both `Attachments` and `Reactions` for one post (multiplying
  rows across `Attachments x Reactions`) and loaded the full author `User` via `FindAsync` only to read `FullName`,
  reaction count, and the teacher's own reaction.
- `AccountRequestService.ResendActivationAsync` and `GuardianQuery()`: `ResendActivationAsync` included both
  `Guardian.StudentGuardians` and `CreatedUser.UserRoles`; `CheckRowsAsync` and `CreateParentAccountsAsync` called
  `GuardianQuery()` (nested `StudentGuardians -> Student -> ClassAssignments`) without `.AsSplitQuery()`.
- `AdminService.DeleteUserAsync`: included both `UserRoles` and `VerificationTokens` without `.AsSplitQuery()`.

## Requirement

Eliminate remaining multi-collection Cartesian explosions without changing API contracts or business behaviour.

## What changed

- `SAWP.Backend/Services/Implementations/AuthService.cs` (`GetProfileAsync`): added `.AsNoTracking().AsSplitQuery()`.
- `SAWP.Backend/Services/Implementations/LunchService.cs` (`NotifyLunchRegistrationWindowAsync`): replaced the
  multi-collection `Include` of all active students with one `AsNoTracking()` query projecting distinct
  `Guardian.UserId` values via `SelectMany(s => s.StudentGuardians).Distinct()`.
- `SAWP.Backend/Services/Implementations/EContactBookService.cs` (`UpdateClassPostAsync`): removed
  `.Include(p => p.Reactions)`, replaced `FindAsync` with a `FullName` projection, counted reactions with
  `CountAsync`, and fetched the current teacher's reaction type with a single projected query.
- `SAWP.Backend/Services/Implementations/AccountRequestService.cs`: added `.AsSplitQuery()` to `ResendActivationAsync`
  and inside `GuardianQuery()` so all callers split the nested collections.
- `SAWP.Backend/Services/Implementations/AdminService.cs` (`DeleteUserAsync`): added `.AsSplitQuery()`.

Other multi-`Include` queries found by the scan (`RequestWorkflowEngine`, `LeaveRequestService`, `AttendanceService`,
`StudentService`, `EContactBookService.GetStudentEvaluations`, `LunchMenuService`) either join only reference (1-1 /
n-1) navigations or a single collection, and `ClassRepository` / `StudentRepository` already use `.AsSplitQuery()`.

## How it was checked

- `dotnet test SAWP.Backend/Tests/SAWP.UnitTests/SAWP.UnitTests.csproj --no-restore`: **1,205 passed, 0 failed,
  0 skipped** (13 s).
- Zero new compiler warnings in the edited files.

## Left open

- Not benchmarked against a live SQL Server database; re-run those endpoints against SQL Server to confirm the
  generated SQL plans and latencies.
- Single-reference queries that include `User` entities still select full `User` columns (including `PasswordHash`);
  projecting only needed columns can be done separately if desired, since they do not cause row multiplication.
