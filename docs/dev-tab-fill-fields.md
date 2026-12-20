# Tab fills an example value (development only)

A list of the text boxes where Tab fills in a sample value while the web client runs in development (`npm run dev`).
The helper itself, and the rule that keeps it out of production, are in [dev-only-features.md](dev-only-features.md).

## How it works

- An empty text box whose placeholder is an example ("Ví dụ: …", "VD: …", "vd: …") shows a small **Tab** key icon at its
  right edge. Pressing Tab in it puts the example in, without the prefix and the trailing dots, as if typed.
- A box with `data-dev-fill="<value>"` gets that value instead; `data-dev-fill="off"` turns the helper off for that box.
- Only an empty box is filled. Once it has a value, the icon goes away and the next Tab moves to the next field as usual.
  Shift+Tab, and Tab with another modifier key, are never changed.
- **Development build only.** `src/main.tsx` loads `src/dev/tabFillPlaceholder.ts` behind `import.meta.env.DEV`, so a
  production build (`npm run build`) has neither the key handler, nor the icon's style sheet, nor the icon marks. The
  `data-dev-fill` attributes are plain JSX, so `vite.config.ts` (plugin `sawp-strip-dev-fill-attributes`) removes them
  from the `.tsx` files during `vite build`, before the JSX is compiled. Write the attribute as a plain string,
  `data-dev-fill="…"`: the plugin then stops the build if the text `data-dev-fill` is still anywhere in the output, so
  a form it cannot remove (e.g. `data-dev-fill={value}`) is caught instead of shipped.

## Turned off on purpose

Tab fills free text: names, addresses, occupations, positions, reasons, notes, comments, contents and titles. It is
not given to search and filter boxes, emails and phone numbers (fixed formats), passwords, codes (student, staff and
document codes keep the example their placeholder gives), the inner boxes of `CustomSelect` and `DateInput`, read-only
boxes (the school year name) or boxes that take one value per line (the dish library's bulk list).

| Screen | Field | Why |
|---|---|---|
| Sign-in | Email | The example address is not an account; the page's sample accounts box fills real ones. |
| Forgot password | Email | Same reason. |

## The fields

The list was made from the code on 18/12/2026 (every `placeholder` that starts with an example prefix, plus every
`data-dev-fill`); the free-text boxes without an example placeholder got their own value on 20/12/2026. A new box with an example placeholder joins it by itself; add it here when you add one.

| Screen | Field | File | Value Tab puts in |
|---|---|---|---|
| Parent, leave request form | Reason | `src/pages/ParentPortal/LeaveRequestPage.tsx` | Cháu bị sốt nhẹ, gia đình xin phép cô cho cháu nghỉ một buổi để đi khám |
| Parent, leave request | Note when withdrawing a request | `src/pages/ParentPortal/LeaveRequestPage.tsx` | Cháu đã hết sốt và gia đình cho đi học trở lại |
| Parent, lunch calendar | Reason for cancelling a lunch | `src/pages/ParentPortal/ParentLunchPage.tsx` | Gia đình đón bé về ăn trưa tại nhà |
| Parent, document request | Purpose of the document | `src/pages/ParentPortal/AdministrativeRequestsPage.tsx` | Bổ sung hồ sơ xin trợ cấp phúc lợi tại cơ quan phụ huynh, làm thẻ xe buýt học sinh |
| Parent, other request | Request title | `src/pages/ParentPortal/AdministrativeRequestsPage.tsx` | Đơn xin bảo lưu kết quả học tập, Đơn xin đón muộn định kỳ, Kiến nghị |
| Announcements | Title | `src/pages/Shared/BroadcastNotificationsPage.tsx` | Lịch nghỉ Lễ & Họp phụ huynh học kỳ I |
| Meal board, service days | Remark of a day without lunch | `src/pages/ServiceStaffPortal/MealHeadcountPage.tsx` | Nhà trường tổ chức hoạt động ngoại khóa cả ngày |
| Meal board | Reason for unlocking the day | `src/pages/ServiceStaffPortal/MealHeadcountPage.tsx` | Bấm nhầm khóa sớm, cần mở lại để điều chỉnh suất ăn |
| Meal board, registration window | Message to parents | `src/pages/ServiceStaffPortal/MealHeadcountPage.tsx` | Đề nghị phụ huynh hoàn tất đăng ký trước 17h00 ngày 28 để nhà trường chốt danh sách |
| Meal board | Reason for restoring a lunch | `src/pages/ServiceStaffPortal/MealHeadcountPage.tsx` | Phụ huynh báo học sinh đi học lại, bếp còn suất dự phòng |
| School calendar | Note of a day | `src/pages/OfficeStaffPortal/SchoolCalendarPage.tsx` | Nghỉ lễ Quốc khánh |
| Teacher, contact book post | Content | `src/pages/TeacherPortal/TeacherContactBookPage.tsx` | Chuẩn bị dụng cụ môn Mỹ thuật ngày mai |
| Teacher, contact book post | Link (own value, data-dev-fill) | `src/pages/TeacherPortal/TeacherContactBookPage.tsx` | https://www.youtube.com/watch?v=uMqx8NNT4xY |
| Teacher, contact book | Note to one student's parents | `src/pages/TeacherPortal/TeacherContactBookPage.tsx` | Nhắc phụ huynh bọc lại vở bài tập Toán của con |
| Attendance (Office Staff) | Reason for recording on behalf of the Teacher | `src/pages/TeacherPortal/AttendancePage.tsx` | Giáo viên nghỉ ốm đột xuất, Phòng Giáo vụ bổ sung điểm danh |
| Attendance | Reason for correcting a record | `src/pages/TeacherPortal/AttendancePage.tsx` | Đã quá giờ khóa sổ hoặc cần điều chỉnh lại trạng thái vắng của học sinh |
| Teacher, leave requests | Note when refusing | `src/pages/TeacherPortal/LeaveApprovalPage.tsx` | Tuần này có bài kiểm tra khảo sát chất lượng, phụ huynh vui lòng cho con đi học đầy đủ |
| Teacher, leave requests | What to add (asking for more information) | `src/pages/TeacherPortal/LeaveApprovalPage.tsx` | Phụ huynh vui lòng đính kèm giấy khám bệnh hoặc xác nhận của bác sĩ |
| Meal board, dish library | Dish name | `src/components/lunch/DishLibraryModal.tsx` | Cá hồi áp chảo sốt cam |
| Meal board, weekly menu | Menu name | `src/components/lunch/WeeklyMenuTemplateModal.tsx` | Thực đơn Tuần C – Hải sản & Canh chua |
| Meal board, weekly menu | Dish of a day | `src/components/lunch/WeeklyMenuTemplateModal.tsx` | Cá thu sốt cà chua |
| Classes, edit class | Class name (only when emptied) | `src/components/classes/EditClassModal.tsx` | <grade>A, e.g. 1A |
| Classes, new school year | School year name | `src/components/classes/CreateSchoolYearModal.tsx` | 2027-2028 |
| Classes, new class | Class name (own value) | `src/components/classes/CreateClassModal.tsx` | 4D |
| Students, new student | Student code | `src/components/students/CreateStudentModal.tsx` | HS2026001 |
| Office, document request review | What to add | `src/components/requests/StaffReviewDocumentModal.tsx` | Vui lòng ghi rõ cơ quan tiếp nhận giấy xác nhận, hoặc nộp thêm bản chụp giấy khai sinh |
| Office, document request review | Document number | `src/components/requests/StaffReviewDocumentModal.tsx` | SAWP-GXN-2026-0045 |
| Office, transfer request review | What to add | `src/components/requests/StaffReviewTransferModal.tsx` | Cần bổ sung giấy xác nhận thay đổi hộ khẩu/nơi ở mới, hoặc giải trình rõ hơn về điều kiện sức khỏe |
| Office, transfer request review | Reason for refusing | `src/components/requests/StaffReviewTransferModal.tsx` | Đơn trùng lặp với đơn trước đó, không đủ điều kiện chuyển lớp, học sinh đã rút hồ sơ |
| Parent, contact book | Comment on a class post | `src/pages/ParentPortal/EContactBookPage.tsx` | Cô ơi, gia đình cảm ơn cô đã chia sẻ hoạt động của lớp ạ |
| Parent, contact book | Reply to a weekly evaluation | `src/pages/ParentPortal/EContactBookPage.tsx` | Gia đình đã đọc nhận xét, cảm ơn cô. Ở nhà con sẽ luyện thêm bài đọc mỗi tối |
| Parent, transfer request | Reason | `src/pages/ParentPortal/AdministrativeRequestsPage.tsx` | Gia đình chuyển nơi ở sang quận khác, xin chuyển lớp để con được đưa đón cùng anh trai học cùng khối |
| Parent, other request | Content | `src/pages/ParentPortal/AdministrativeRequestsPage.tsx` | Gia đình đề nghị nhà trường cho phép đón con muộn 30 phút vào thứ Năm hằng tuần do lịch làm việc của bố mẹ |
| Parent, resubmitting a request | Reason / content / purpose / note to Office Staff | `src/components/requests/ResubmitModal.tsx` | The same texts as the first request; the note: Gia đình đã bổ sung thông tin theo hướng dẫn của phòng Giáo vụ |
| Announcements | Content | `src/pages/Shared/BroadcastNotificationsPage.tsx` | Nhà trường thông báo lịch họp phụ huynh học kỳ I vào 8h00 sáng Chủ nhật tại phòng học của từng lớp. Kính mời quý phụ huynh tham dự đầy đủ |
| Announcements | Link | `src/pages/Shared/BroadcastNotificationsPage.tsx` | https://www.youtube.com/watch?v=uMqx8NNT4xY |
| Meal board | Note when locking the day | `src/pages/ServiceStaffPortal/MealHeadcountPage.tsx` | Đã chốt số suất theo danh sách điểm danh buổi sáng của các lớp |
| Meal board, weekly menu | Description | `src/components/lunch/WeeklyMenuTemplateModal.tsx` | Áp dụng cho các tuần học kỳ I |
| Admin, new staff account | Full name | `src/pages/AdminPortal/UsersManagementPage.tsx` | Trần Minh Đức |
| Admin, new or edited staff account | Position | `src/pages/AdminPortal/UsersManagementPage.tsx` | Giáo viên chủ nhiệm |
| Admin, new or edited staff account | Department | `src/pages/AdminPortal/UsersManagementPage.tsx` | Tổ chuyên môn khối 3 |
| Teacher, contact book | Reply to a comment | `src/pages/TeacherPortal/TeacherContactBookPage.tsx` | Cảm ơn phụ huynh đã phản hồi, cô sẽ tiếp tục theo dõi và báo lại gia đình ạ |
| Teacher, contact book post | Details | `src/pages/TeacherPortal/TeacherContactBookPage.tsx` | Ngày mai lớp học môn Mỹ thuật, phụ huynh nhắc con mang bút màu, giấy A4 và kéo an toàn |
| Teacher, weekly evaluation | Remark | `src/pages/TeacherPortal/TeacherContactBookPage.tsx` | Em chăm chỉ, tích cực phát biểu xây dựng bài; cần rèn thêm chữ viết cho đều và sạch hơn |
| Attendance sheet | Remark of a student (table and phone card) | `src/components/attendance/AttendanceRosterTable.tsx` | Phụ huynh báo con đến muộn |
| Attendance (Office Staff) | Reason for refusing a re-marking | `src/pages/TeacherPortal/AttendancePage.tsx` | Danh sách điểm danh bổ sung chưa khớp với sổ theo dõi của lớp, đề nghị cô kiểm tra lại |
| Attendance, correcting a record | Remark | `src/pages/TeacherPortal/AttendancePage.tsx` | Phụ huynh đã gọi điện báo con đến muộn |
| Attendance, correcting a record | Reason | `src/pages/TeacherPortal/AttendancePage.tsx` | Phụ huynh nộp giấy khám bệnh sau giờ khóa sổ, chuyển sang vắng có phép |
| Contact notes | Note | `src/components/attendance/ContactNotesModal.tsx` | Đã gọi điện cho mẹ em, gia đình cho biết em bị sốt và sẽ gửi đơn xin nghỉ trong hôm nay |
| Contact notes | Reason for marking a note superseded | `src/components/attendance/ContactNotesModal.tsx` | Ghi nhầm kênh liên hệ: đã gọi điện cho phụ huynh, không phải nhắn tin |
| Teacher, leave requests | Note when forwarding to the School Board | `src/pages/TeacherPortal/LeaveApprovalPage.tsx` | Đã liên hệ phụ huynh xác nhận học sinh bị ốm điều trị tại viện, kính chuyển Ban Giám hiệu phê duyệt |
| Profile | Full name, address, occupation | `src/pages/Auth/ProfilePage.tsx` | Nguyễn Thị Hương; Số 12 ngõ 45 Trần Duy Hưng, phường Trung Hòa, quận Cầu Giấy, Hà Nội; Nhân viên văn phòng |
| Students, new student | Student name, address; guardian name, address | `src/components/students/CreateStudentModal.tsx` | Nguyễn Minh Khang; Nguyễn Văn Bình; Số 12 ngõ 45 Trần Duy Hưng, phường Trung Hòa, quận Cầu Giấy, Hà Nội |
| Students, student detail | Name, address, special-support note | `src/components/students/StudentDetailModal.tsx` | Nguyễn Minh Khang; the address above; Dị ứng hải sản, cần tránh tôm cua trong bữa trưa |
| Students, guardians | Name, occupation, address (edit); name, address (new guardian) | `src/components/students/StudentGuardiansSection.tsx` | Lê Thị Mai, Kinh doanh tự do / Phạm Văn Hùng; Số 8 ngách 21 ngõ 102 Nguyễn Trãi, phường Thượng Đình, quận Thanh Xuân, Hà Nội |
| Office, document request review | Remark for the School Board | `src/components/requests/StaffReviewDocumentModal.tsx` | Hồ sơ học sinh đầy đủ, thông tin khớp sổ đăng bộ; đề nghị Ban Giám hiệu ký xác nhận |
| Office, document request review | Reply to the Parent | `src/components/requests/StaffReviewDocumentModal.tsx` | Phụ huynh nhận giấy xác nhận tại phòng Giáo vụ từ thứ Hai, trong giờ hành chính |
| Office, document request review | Reason for refusing | `src/components/requests/StaffReviewDocumentModal.tsx` | Đơn trùng với đơn gia đình đã gửi trước đó |
| Office, transfer request review | Recommendation | `src/components/requests/StaffReviewTransferModal.tsx` | Học sinh học lực khá, lớp đích còn 2 chỗ; đề nghị Ban Giám hiệu đồng ý chuyển lớp từ thứ Hai tuần sau |
| School Board, request decision | Notes | `src/components/requests/BoardDecisionModal.tsx` | Đồng ý theo đề xuất của phòng Giáo vụ |
