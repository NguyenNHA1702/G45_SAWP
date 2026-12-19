# Import warnings: what each import warns about

A reference for developers, testers and Office Staff trainers: every warning (and every note) the Excel imports can
show, why, and what the person importing should do about it. The rules behind them are in
[import-spec.md](import-spec.md); the message texts are in `SAWP.Backend/Core/Constants/SystemMessages.cs`.

Written 18/12/2026 from the code of that day. The code wins when the two differ; update this file in the same change as
a new or changed warning.

## Errors, warnings and notes

Each import first checks the whole file and shows a preview. Every message in the preview has one of three kinds:

| Kind | Meaning | Effect on the import |
|---|---|---|
| **Error** | The row cannot be imported as it is (a missing or invalid value, a duplicate, a conflict with SAWP's data). | The whole file is refused until the file is fixed (all or nothing, OVR-13). While a file has an error, no warning tick box is shown: the errors are fixed first. |
| **Warning** | The row can be imported, but something is unusual and must be checked against the school's own records first. | The file is imported only after the person ticks the warning box above the confirm button. The server refuses a confirm without it (BR-77), and the audit entry records the acknowledged warnings. |
| **Note** | Information only: what will change, or what happened to the row. | None. |

The preview groups the messages by sheet and column. When every row of a group has the same text, the text is shown
once on the group's line and the rows under it show only their row number, identifier and name (see "How a group
shows its text" below).

## Student import: new students only

| Warning | Message | Column | When | What to do |
|---|---|---|---|---|
| Age outside 6–10 | MSG98: "Học sinh {age} tuổi, ngoài độ tuổi chuẩn của học sinh tiểu học (6–10 tuổi). …" | Ngày sinh | The student's age in the school year (counted by year) is below 6 or above 10 (BR-79, OVR-23). An age below 5 or a date in the future is an error instead. | Check the date of birth against the school's record (late entry, repeating a year). Fix the date if it was mistyped; otherwise tick the box. |

Tick box: "Tôi đã kiểm tra … cảnh báo độ tuổi …" (one box for all age warnings of the file).

Notes after the import (in the result, not the preview):
- "Đã nhập học sinh; dùng hồ sơ phụ huynh có sẵn." – the guardian's email matched one guardian record already in SAWP,
  and the row's guardian data equals it, so that record was linked (BR-66).
- "Đã nhập học sinh; tạo hồ sơ phụ huynh mới." – no guardian record had the email, so a new one was created.

Not warnings, but errors (for comparison): a guardian whose email is on a stored record but whose name, phone or
address differs (MSG347, MSG348, OVR-67); two rows with the same guardian email but different guardian data; several
guardian records sharing the email (MSG112); one guardian who would be "Bố" of one student and "Mẹ" of another (MSG349,
OVR-75).

## Student import: updates only

| Warning | Message | Column | When | What to do |
|---|---|---|---|---|
| Age outside the standard | MSG98 (as above) | Ngày sinh | The row changes the date of birth and the new age is outside 6–10. | As above. |
| Guardian's name changed | MSG337: "Đổi họ tên người giám hộ chỉ để sửa lỗi chính tả hoặc gõ nhầm; người giám hộ khác thì liên kết ở mục Người giám hộ." | Họ tên phụ huynh | The row changes the primary guardian's name. | Change a name only to fix a typing mistake. If it is another person, do not import the change: link the other guardian on the student page instead. |
| Record changed since the last import | MSG336: "Hồ sơ đã được {editor} sửa ngày {date}, sau lần nhập trước; tệp có thể là dữ liệu cũ." | Họ và tên (student) or Họ tên phụ huynh (guardian) | Someone changed the student or the guardian record in SAWP (not by an import) after it was last imported. A record no import has written gets no such warning. | The file may hold older data than SAWP: compare it with the record before overwriting the newer edit. |

Tick boxes: one for the age warnings, one for the record warnings ("Tôi đã kiểm tra {n} cảnh báo về hồ sơ sẽ được
sửa.").

Notes in the preview (what will change):
- "'old value' → 'new value'" on each changed column.
- "Địa chỉ phụ huynh: 'old' → 'new'" when the guardian's address changes.
- "Hồ sơ phụ huynh dùng chung cho {n} học sinh: thay đổi áp dụng cho tất cả." – the guardian record is shared by
  siblings, so the change reaches every child of that guardian.
- "Không có thay đổi." – the row equals SAWP's data; nothing is written.

## Staff import (new accounts only)

| Warning | Message | Column | When | What to do |
|---|---|---|---|---|
| Email of a guardian | MSG338: "Email này đang là email của người giám hộ {name}; người này sẽ không nhận được tài khoản phụ huynh với email này." | Email | The new staff account's email is on a guardian record (BR-68, OVR-54). The account is still created. | If the staff member is also a parent at the school, give the guardian record another email, or give the staff account another one. Tick the box to go on. |
| Activation email not sent | MSG59: "Không thể gửi email lúc này. Vui lòng thử lại sau." | Email | After the import: the account was created but its activation email could not be sent. | The account exists; its holder asks for a new link with "Quên mật khẩu". |

Tick box: "Tôi đã đọc {n} rows có cảnh báo và vẫn nhập Excel file này." (MSG59 comes after the import and needs no tick.)

Notes after the import: "Đã tạo tài khoản; chờ kích hoạt qua email." or "Đã tạo tài khoản ở trạng thái Đã khóa."
(the account was created locked, because "Kích hoạt tài khoản ngay" was not ticked).

## Class import (the classes of a draft school year)

| Warning | Message | Sheet | When | What to do |
|---|---|---|---|---|
| Age outside the grade | MSG99 (older than the grade's standard age, e.g. late entry, repeating a year) or MSG324 (younger, only by skipping a grade), prefixed with "Học sinh {code} ({name}), lớp {class}:" | HocSinh | The student's age does not match the grade of the class (BR-79, IMP-Y05, IMP-Y06). | Check the school's record of that student. |
| Class over capacity | "Lớp {class} có {n} học sinh, vượt sĩ số tối đa {capacity}." | Lop | More students are placed in the class than its capacity (IMP-C09). | Move students to another class, or raise the class capacity if the school decided so. |
| Class without students | "Lớp {class} chưa có học sinh nào." | Lop | A class of the file has no student in the HocSinh sheet. | Add its students, or remove the class from the file. |

Tick box: one for all warnings of the file: "Tôi đã kiểm tra {n} cảnh báo ở trên với hồ sơ của trường." (shown only
when the file has no error).

## How a group shows its text

The preview puts every message in a group: one group per sheet and column, per kind (errors, warnings, notes). When
every message of a group has exactly the same text, that text is written once on the group's line, and each row under
it shows only "Row N", its identifier (student code, email or class) and the name. Example: 300 rows without a student
code become one line "column Mã học sinh: Thiếu mã học sinh. (300 rows)" with the 300 rows listed under it. When the
texts differ (they quote each row's own value, e.g. "Giới tính 'Nan' không hợp lệ (chỉ chấp nhận đúng 'Nam' hoặc 'Nữ')."), each row shows its own text.

The comparison is exact (`sharedTextOf` in `sawp-frontend/src/components/import/ImportMessageGroups.tsx`): one
different character keeps every row's text. A group lists at most 300 rows; the rest are counted on a last line, and
every row is in the marked file to download.

## Open points

Guardian data that disagrees with a stored record or with other rows is an error, not a warning: see
[guardian-data-conflicts.md](guardian-data-conflicts.md), which also lists the open points about guardians.

- The new-students import does not check whether a guardian email belongs to a staff account. The update import
  refuses that (BR-68), and creating the Parent account refuses it later, but the guardian record is created with it.
