# The homeroom Teacher removes comments (OVR-42), the lunch export message, and two count badges

- **Written:** 11/12/2026, 15:24 UTC.
- **Branch:** `fix/comment-moderation-and-ui`, started from `main` after PR #90. Built and tested; not merged when this
  note was written. The fixes were made earlier the same day, after a full check of the screens in the browser had found them.
- **Decisions:** OVR-42 in [srs-overrides.md](../srs-overrides.md) (decided 09/12/2026); UC-31 A1 (MSG198); the UI
  guideline [ui-guidelines.md](../ui-guidelines.md) (WCAG 2.2 AA contrast).
- This note describes the app on that day. Where it disagrees with the code or with `srs-overrides.md`, they win.

## In short

1. The homeroom Teacher can now delete **any** comment on the class feed of their class, e.g. an inappropriate comment
   of a Parent. Before, only the comment's author could delete it.
2. The lunch operation-list export (Service Staff) confirms with the SRS text MSG198 instead of a text of its own.
3. Two count badges had text too faint to read reliably; both now meet the 4.5:1 contrast the guideline asks for.

## 1. Comment moderation by the homeroom Teacher (OVR-42)

**The problem, with an example.** The Teacher of 1A posts "Lịch tham quan ngày 20/12" on the class feed. A Parent
replies under it with an insulting remark about another family. The Teacher sees it but cannot remove it: the app let
only the comment's author delete a comment, and the delete button was even labelled "Xóa bình luận của bạn". The remark
stayed visible to every family of the class until its author removed it.

**The decision.** OVR-42 (09/12/2026, BR-58, UC-62 A1): a class feed shared by many families needs someone who can
remove an inappropriate comment, and the homeroom Teacher answers for the class. The deletion is written to the audit
log with the person who deleted it as the actor.

**The rule as built.**

| Who | Their own comment | Someone else's comment |
| --- | --- | --- |
| The comment's author (Parent or Teacher) | may delete | – |
| The homeroom Teacher of the class | may delete | **may delete (new)** |
| Another Teacher, another Parent | may delete their own | refused, MSG10 |

- "Homeroom Teacher of the class" means: the user's staff profile is the class's homeroom teacher
  (`IsHomeroomTeacherAsync` in `EContactBookService`).
- Unchanged: a comment in a school year that is no longer active cannot be deleted (MSG09); every deletion writes the
  audit action `POST_COMMENT_DELETE`; the page confirms with "Đã xóa bình luận." (the text of MSG298).
- The class feed returns `CanDelete = true` on every comment for the homeroom Teacher, so the delete button shows on
  Parents' comments too. Its label is now "Xóa bình luận" (with the same `aria-label`), because it is no longer always
  "your" comment.

## 2. The lunch export message (UC-31 A1, MSG198)

Service Staff export the day's operation list (.csv) from the meal headcount page. The page confirmed with "Đã xuất
file CSV danh sách học sinh!", a text of its own. UC-31 A1 names MSG198: "Đã xuất danh sách vận hành bán trú (.csv)
thành công." The page now shows `SYSTEM_MESSAGES.MSG198.content`.

## 3. Two count badges with too little contrast

The UI guideline requires WCAG 2.2 AA contrast, 4.5:1 for normal text. The automated accessibility check (axe) over
every screen found two badges below it:

| Screen | Badge | Before | After |
| --- | --- | --- | --- |
| Parent: administrative requests | the count on the tab "Danh sách đơn đã gửi" | white on `#6366F1`: 4.46:1 | theme accent `--color-accent` with `--color-accent-fg`: 5.7:1 |
| School Board: administrative approvals | the count chip of the selected status tab (e.g. "Chờ BGH duyệt") | white on a 30 % white chip: 3.28:1 | accent text on a white chip: 5.7:1 |

## 4. What changed in the code

| File | Change |
| --- | --- |
| `SAWP.Backend/Services/Implementations/EContactBookService.cs` | `IsHomeroomTeacherAsync`; `DeleteCommentAsync` lets the author or the homeroom Teacher delete; `GetClassPostsAsync` sets `CanDelete` for the homeroom Teacher |
| `SAWP.Backend/Tests/SAWP.UnitTests/EContactBookServiceTests.cs` | `TC_CTB_14_DeleteComment_ShouldAllowOnlyAuthor_AndLogAuditAction` becomes `TC_CTB_14_OVR42_DeleteComment_AllowsAuthorAndHomeroomTeacher_AndLogsAuditAction` |
| `sawp-frontend/src/pages/TeacherPortal/TeacherContactBookPage.tsx` | delete button label "Xóa bình luận" |
| `sawp-frontend/src/pages/ServiceStaffPortal/MealHeadcountPage.tsx` | MSG198 after the export |
| `sawp-frontend/src/pages/ParentPortal/AdministrativeRequestsPage.tsx` | count badge colours |
| `sawp-frontend/src/pages/SchoolBoardPortal/AdministrativeApprovalPage.tsx` | active tab count chip colours |
| `docs/srs-overrides.md` | OVR-42 marked built, with a code note |

No database change and no migration.

## 5. How it was tested

- **Unit tests:** `TC_CTB_14_OVR42_…` checks that the homeroom Teacher sees `CanDelete` on a Parent's comment and may
  delete it, that the author may delete their own, that another Parent and another Teacher get MSG10, and that the
  deletion is audit logged. All unit tests pass.
- **In the browser** (the API and web app of this branch, on a copy of the demo database): the homeroom Teacher
  removes a Parent's comment in the contact book page ("Đã xóa bình luận."); the lunch export shows MSG198; the
  readability check of every screen (axe, WCAG 2.2 AA, no text below 12 px) passes, both badges included.

## 6. How to try it in the app

1. Sign in as a Parent of a 1A student and comment on a post of the 1A class feed.
2. Sign in as the homeroom Teacher of 1A, open "Sổ liên lạc lớp", find the comment and click the trash button
   ("Xóa bình luận"): the comment disappears and "Đã xóa bình luận." appears.
3. As a Teacher of another class, the button does not show on that Parent's comments.

## 7. Found on the way, not fixed here

- The refusal for another user still carries the detail "Bạn chỉ có thể xóa bình luận do chính mình viết." with MSG10.
  It is true for everyone who gets it, but UC-62 shows MSG10 without a text of its own.
- The success answer of the API is MSG08; the page shows its own "Đã xóa bình luận." (the MSG298 text). The texts the
  users see are right; aligning the message codes is a separate clean-up.
- Office Staff and the School Board still cannot open the contact book at all (OVR-44, not built).
