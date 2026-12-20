# DataScopeFilter removed (an empty filter that was never used)

- **Written:** 20/12/2026, 03:26 UTC, branch `cleanup/remove-data-scope-filter` (from `main` after pull request #126).
- This note describes the app on that day. Where it disagrees with the code or with `srs-overrides.md`, they win.

## Problem

`SAWP.Backend/API/Middlewares/DataScopeFilter.cs` has been in the project since the first backend commit: an action filter
whose body only called `next()`. No controller or action carried `[DataScopeFilter]`, and `Program.cs` did not register
it as a filter. `DEVELOPER_GUIDE.md` described it as a "Role data scope authorization filter", which suggested a check
that does not exist there: the data scope checks (e.g. a Teacher sees only the homeroom class) are done in the services
and repositories, with MSG10 when access is refused.

## Requirement

`docs/cleanup-backlog.md`, item B19: delete the file.

## What changed

- `API/Middlewares/DataScopeFilter.cs` is deleted.
- `docs/DEVELOPER_GUIDE.md`: the Middlewares folder of the back-end file tree now lists its two real files,
  `ExceptionHandlingMiddleware.cs` and `PasswordChangeGate.cs` (which the tree had left out).
- `docs/cleanup-backlog.md`: item B19, done. Like `JwtMiddleware` (B25), the class is still drawn in the Report 4
  back-end package diagram (Figure 1.2.2); the report is final.

## How it was checked

- Before removing: no use of `DataScopeFilter` in the backend, the frontend, the unit tests or `Program.cs`.
- The API builds and all 1,204 unit tests pass.

## Left open

- The alias `SystemMessages.MSG10_PermissionDataScopeDenied` is one of the unused alias names of backlog item B20.
