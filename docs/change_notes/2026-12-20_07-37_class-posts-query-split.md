# Split class feed query to remove Cartesian explosion

- **Written:** 20/12/2026, 07:37 UTC, branch `main`.
- This note describes the app on that day. Where it disagrees with the code or with `srs-overrides.md`, they win.

## Problem

Loading a class feed (`GET /api/contact-book/classes/{classId}/posts`) took 19,803 ms in a logged SQL Server run.
`EContactBookService.GetClassPostsAsync` executed a single EF Core query that called `.Include()` on three collection
navigations at once (`Attachments`, `Comments.User`, and `Reactions`) plus `AuthorUser` and `Class`, without
`.AsSplitQuery()` or column projection.

That caused:

- **Cartesian explosion:** for each post, SQL Server multiplied rows across `Attachments x Comments x Reactions` and
  sorted the expanded result set on `IsPinned`, `CreatedAt`, and every joined table's `Id`.
- **Over-fetching:** the query transferred all columns of `Users` twice (including `PasswordHash`), all columns of
  `Classes` (even though `targetClass` had already been loaded), and every `PostReactions` row even though the DTO
  only needs the total count and the current user's reaction.

## Requirement

Fix the slow class feed load while preserving the existing `ClassPostDto` contract, ordering, role labels, and comment
moderation flags.

## What changed

- `SAWP.Backend/Services/Implementations/EContactBookService.cs` (`GetClassPostsAsync`):
  - Replaced the single multi-collection `Include` query with flat, `AsNoTracking()` projected queries:
    1. `ClassPosts` with only `AuthorUser.FullName` (reusing `targetClass.ClassName` instead of re-joining `Classes`),
       ordered by `IsPinned DESC`, `CreatedAt DESC`, `Id`. Returns early with an empty list if there are no posts.
    2. `PostAttachments` filtered by `postIds`, ordered by `Id`.
    3. `PostComments` filtered by `postIds`, projecting only `User.FullName`, ordered by `CreatedAt`, `Id`.
    4. `PostReactions` counts aggregated in SQL via `GroupBy(r => r.PostId).Select(... Count())`.
    5. Current user's `PostReactions` filtered by `postIds` and `UserId == currentUserId`, using the unique
       `(PostId, UserId)` index.
  - Only queries `StudentGuardians` (for `"Phụ huynh em ..."` labels) when there is at least one comment written by a
    user other than that post's author.
  - Assembles `Attachments` and `Comments` in memory with `GroupBy().ToDictionary()`.
  - No `Users.PasswordHash` or unused columns are selected.
  - Existing indexes already cover `ClassPosts (ClassId, CreatedAt)`, `(ClassId, IsPinned)`, `PostAttachments (PostId)`,
    `PostComments (PostId, CreatedAt)`, and `PostReactions (PostId, UserId)` (unique), so no migration was added.

## How it was checked

- `dotnet test SAWP.Backend/Tests/SAWP.UnitTests/SAWP.UnitTests.csproj --filter "FullyQualifiedName~EContactBookServiceTests" --no-restore`:
  23 passed, 0 failed.
- Verified with `git diff` that no user-facing text changed and no API contract changed.

## Left open

- Not benchmarked against the live SQL Server database that produced the 19,803 ms log; re-running that request against
  the same database will confirm the real latency drop.
- `GetClassPostsAsync` still returns all posts in the class without pagination.
- `UpdateClassPostAsync` still includes both `Attachments` and `Reactions` for a single post (bounded to one post, so
  left unchanged here).
