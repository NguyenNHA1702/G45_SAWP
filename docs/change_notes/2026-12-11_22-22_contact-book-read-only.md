# Office Staff and the School Board read the contact book of every class (OVR-44)

- **Written:** 11/12/2026, 22:22 UTC.
- **Branch:** `feature/contact-book-read-only`, started from `main` after PR #91. Built and tested; not merged when this
  note was written.
- **Decision:** OVR-44 in [srs-overrides.md](../srs-overrides.md) (decided 09/12/2026): UC-62 A3, UC-63 A5, BR-57.
- This note describes the app on that day. Where it disagrees with the code or with `srs-overrides.md`, they win.

## In short

Office Staff and the School Board now have a menu entry "Sổ liên lạc lớp". It opens a read-only page where they choose
any class of the active school year and read its class feed (posts, attachments, comments) and its weekly evaluations,
including the private note to the Parent and the Parent's acknowledgement and feedback. They cannot change anything.
Office Staff can no longer upload contact book attachments.

## 1. The problem, with an example

A Parent of 2B complains to the school office that the homeroom Teacher wrote something unfair in the weekly
evaluation of their child, and that a notice on the class feed was misleading. The Office Staff member who takes the
call wants to read both before answering. Before this change they could not: the contact book screen existed only for
the Teacher of the class (and the Parent's own view), so Office Staff and the principal had no way to see what the
school had told the family, although the API already allowed them to read it.

## 2. The decision behind it

OVR-44 (09/12/2026): the school answers for what its teachers tell families, and Office Staff and the School Board
follow up complaints and oversee the classes. Reading changes nothing, so least privilege still holds.

- UC-62 A3: Office Staff and the School Board open [Sổ liên lạc lớp], select any class, and read its posts, attachments
  and comments; they cannot post, comment, like, pin, lock or remove anything.
- UC-63 A5: on the tab [Sổ nhận xét học sinh] they select any class and week and read the weekly evaluations, with the
  private note to the Parent and the Parent's acknowledgement and feedback; they cannot write, finalize, unlock or
  acknowledge an evaluation.
- BR-57: only the homeroom Teacher posts and writes evaluations; Office Staff and the School Board may read every class
  but never change it.
- Office Staff no longer upload attachments: only Teachers create posts, so an Office Staff upload attached to nothing.

## 3. What the page shows

Route `/contact-book`, for Office Staff and the School Board only; menu entry "Sổ liên lạc lớp" in both menus.

| Part | Content |
| --- | --- |
| Header | badge "Chỉ xem", title "Sổ liên lạc lớp", the active school year |
| Class picker "Lớp học:" | every class of the active school year, by grade and name, with its homeroom Teacher; the chosen class stays in the address (`/contact-book?classId=…`), so a link or a reload opens the same class |
| Tab "Bảng tin lớp (n)" | the posts, pinned first: category, "Đã ghim", author and time, title, text, attachments (open or download), the number of reactions, the number of comments, "(Đã tắt bình luận)" when comments are off, and every comment with its author |
| Tab "Sổ nhận xét học sinh" | a week picker (future weeks greyed out, the current week chosen first), "Đã nhận xét: x / y học sinh", and a table: student, rating, badges, Parent acknowledgement |
| "Xem chi tiết" (per evaluated student) | a read-only window: teacher and week, rating, badges, "Lời nhận xét của cô giáo", "Dặn dò riêng cho phụ huynh", the Parent's acknowledgement (time and guardian), "Phản hồi của phụ huynh", and "Đã chốt nhận xét" when locked |

The page has no button or field that changes anything: no new post, reaction buttons, comment box, pin, lock or delete,
no write, finalize or unlock. The rating names are the SRS ones (UC-63 step 4): "Tích cực", "Đạt yêu cầu", "Cần nhắc
nhở".

It is a desktop-tier screen (1024 x 768, `ui-guidelines.md`): role colour and size tokens only, the evaluation table
scrolls inside its own box.

## 4. What changed in the code

| File | Change |
| --- | --- |
| `sawp-frontend/src/pages/Shared/ClassContactBookViewPage.tsx` | new read-only page |
| `sawp-frontend/src/App.tsx` | route `/contact-book` for Office Staff and the School Board |
| `sawp-frontend/src/layouts/MainLayout.tsx` | menu entry "Sổ liên lạc lớp" in both menus |
| `sawp-frontend/src/utils/schoolWeeks.ts` | the school-week helper (`computeSchoolWeeks`), moved out of the Teacher's page so both pages share it |
| `sawp-frontend/src/pages/TeacherPortal/TeacherContactBookPage.tsx` | imports the shared week helper (no other change) |
| `SAWP.Backend/API/Controllers/ContactBookController.cs` | `upload-attachment` for Teachers only |
| `docs/srs-overrides.md` | OVR-44 marked built, with a code note |
| `docs/ui-guidelines.md` | the new screen in the desktop tier |

No new API: the page uses the existing endpoints, which already let both roles read the feed, the attachments, the
roster and the evaluations, and refuse every change to them by role. No database change and no migration.

## 5. How it was tested

- **Unit tests:** all 1084 pass (no unit test covers controller roles; the API check below does).
- **In the browser** (the API and web app of this branch, on a copy of the demo database):
  - Office Staff open "Sổ liên lạc lớp" from their menu, choose 1A and read a notice of the homeroom Teacher with a
    Parent's comment; the post has no button and no field.
  - The School Board open the tab "Sổ nhận xét học sinh", see this week chosen, open "Xem chi tiết" of an evaluated
    student and read the teacher's remark and the private note; the window has no field and no save, finalize or
    unlock action.
  - Through the API, both roles read the feed (200) and are refused posting, commenting and reacting (403); an Office
    Staff upload is refused (403) while a Teacher's upload works (200).
  - The readability check (axe, WCAG 2.2 AA, no text below 12 px) and the screen-size check run on the two new screens
    with every other screen; the Teacher's contact book was run again after the week helper moved.

## 6. How to try it in the app

1. Sign in as Office Staff (or School Board), open the menu group and click "Sổ liên lạc lớp".
2. Choose a class: its posts and comments appear, read only.
3. Open "Sổ nhận xét học sinh", choose a week, and click "Xem chi tiết" on a student with an evaluation.

## 7. Found on the way, not fixed here

- The Teacher's page labels the ratings "⭐⭐⭐ Tích cực", "⭐⭐ Đạt", "⭐ Cần lưu ý"; UC-63 names them "Tích cực",
  "Đạt yêu cầu", "Cần nhắc nhở" (the new page uses the SRS names).
- The page shows the classes of the active school year only; reading an archived year's contact book is not offered.
