# JwtMiddleware removed (unused, and unsafe if it were used)

- **Written:** 20/12/2026, 01:44 UTC, branch `cleanup/remove-jwt-middleware` (from `main` after pull request #125).
- This note describes the app on that day. Where it disagrees with the code or with `srs-overrides.md`, they win.

## Problem

`SAWP.Backend/API/Middlewares/JwtMiddleware.cs` has been in the project since the first backend commit. It read the
`Authorization` header, decoded the token with `JwtSecurityTokenHandler.ReadJwtToken` and put the `id` / `nameid`
claim into `HttpContext.Items["UserId"]`. It was never registered in `Program.cs`: authentication runs in the standard
JwtBearer handler (`AddJwtBearer`, `UseAuthentication`), and every controller takes the user from the validated claims.
Nothing read `Items["UserId"]`. `DEVELOPER_GUIDE.md` described it as "Bearer token verification", but it only decoded
the token and never checked its signature or expiry, so if someone registered it later, it would trust the user id of
any token, signed or not.

## Requirement

`docs/cleanup-backlog.md`: unused code is removed one item per change (new item B25).

## What changed

- `API/Middlewares/JwtMiddleware.cs` is deleted.
- `docs/DEVELOPER_GUIDE.md`: its line in the back-end file tree is gone.
- `docs/cleanup-backlog.md`: item B25, done. It notes that the Report 4 back-end package diagram (Figure 1.2.2) still
  draws the class; the report is final.

## How it was checked

- Before removing: no use of `JwtMiddleware` in the backend, the frontend, the unit tests or `Program.cs`, and no reader
  of `HttpContext.Items["UserId"]`.
- The API builds and all 1,204 unit tests pass.

## Left open

- `API/Middlewares/DataScopeFilter.cs` is unused in the same way (backlog item B19, still open).
