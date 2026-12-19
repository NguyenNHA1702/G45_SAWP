// Standard System Messages defined in SRS Report 3 (MSG01 to MSG319, MSG324 to MSG328, MSG332, MSG338 and MSG340 to MSG343)

export interface SystemMessage {
  code: string;
  messageType: string;
  context: string;
  content: string;
}

// Placeholders that code fills, one constant per message and key (MSGxxx_PLACEHOLDER_NAME). The text below is built
// from the constant and the code that fills the message replaces the same constant, so a key is written once per
// message. The server has the same constants next to each message in SystemMessages.cs.
export const MSG60_PLACEHOLDER_COUNT = '{count}';

export const MSG65_PLACEHOLDER_ROLES = '{roles}';

export const MSG98_PLACEHOLDER_AGE = '{age}';

export const MSG99_PLACEHOLDER_GRADE = '{grade}';
export const MSG99_PLACEHOLDER_YEARS = '{years}';

export const MSG118_PLACEHOLDER_CONFIRM_QUESTION = '{confirmQuestion}';
export const MSG118_PLACEHOLDER_GUARDIAN_NAME = '{guardianName}';
export const MSG118_PLACEHOLDER_STUDENT_NAME = '{studentName}';

export const MSG139_PLACEHOLDER_GUARDIAN_NAME = '{guardianName}';
export const MSG139_PLACEHOLDER_REASON = '{reason}';

export const MSG324_PLACEHOLDER_GRADE = '{grade}';
export const MSG324_PLACEHOLDER_YEARS = '{years}';

export const MSG325_PLACEHOLDER_COUNT = '{count}';

export const MSG326_PLACEHOLDER_STUDENT_CODE = '{studentCode}';
export const MSG326_PLACEHOLDER_STUDENT_NAME = '{studentName}';

export const MSG327_PLACEHOLDER_STUDENT_CODE = '{studentCode}';

export const MSG328_PLACEHOLDER_STUDENT_CODE = '{studentCode}';
export const MSG328_PLACEHOLDER_HISTORY = '{history}';

export const MSG338_PLACEHOLDER_GUARDIAN_NAME = '{guardianName}';

export const MSG341_PLACEHOLDER_GUARDIAN_NAME = '{guardianName}';
export const MSG341_PLACEHOLDER_STUDENT_NAME = '{studentName}';

export const SYSTEM_MESSAGES = {
  MSG01: {
    code: "MSG01",
    messageType: "Inline / Toast (Error)",
    context: "Required or invalid input",
    content: "Vui lòng kiểm tra và nhập đầy đủ thông tin hợp lệ.",
  },
  MSG02: {
    code: "MSG02",
    messageType: "Toast (Error)",
    context: "Invalid login/current password",
    content: "Email hoặc mật khẩu không chính xác.",
  },
  MSG03: {
    code: "MSG03",
    messageType: "Toast (Error)",
    context: "Inactive/deactivated account",
    content: "Tài khoản hiện không hoạt động. Vui lòng liên hệ quản trị viên.",
  },
  MSG04: {
    code: "MSG04",
    messageType: "Inline (Error)",
    context: "New password policy or confirmation fails",
    content: "Mật khẩu mới chưa đáp ứng yêu cầu hoặc xác nhận mật khẩu không khớp.",
  },
  MSG05: {
    code: "MSG05",
    messageType: "Toast (Success)",
    context: "Login successful",
    content: "Đăng nhập thành công.",
  },
  MSG06: {
    code: "MSG06",
    messageType: "Toast (Success)",
    context: "Logout successful",
    content: "Đã đăng xuất khỏi hệ thống.",
  },
  MSG07: {
    code: "MSG07",
    messageType: "Toast (Error)",
    context: "Session expired",
    content: "Phiên đăng nhập đã hết hạn. Vui lòng đăng nhập lại.",
  },
  MSG08: {
    code: "MSG08",
    messageType: "Toast (Success)",
    context: "Record saved",
    content: "Lưu thông tin thành công.",
  },
  MSG09: {
    code: "MSG09",
    messageType: "Toast (Error)",
    context: "Operation cannot be completed in current state",
    content: "Không thể thực hiện thao tác với trạng thái hiện tại.",
  },
  MSG10: {
    code: "MSG10",
    messageType: "Toast (Error)",
    context: "Permission/data-scope denied",
    content: "Bạn không có quyền truy cập hoặc thực hiện thao tác này.",
  },
  MSG11: {
    code: "MSG11",
    messageType: "Toast (Error)",
    context: "Student not found",
    content: "Không tìm thấy hồ sơ học sinh.",
  },
  MSG12: {
    code: "MSG12",
    messageType: "Inline / Toast (Error)",
    context: "Duplicate student code",
    content: "Mã học sinh đã tồn tại trong hệ thống.",
  },
  MSG13: {
    code: "MSG13",
    messageType: "Toast (Success)",
    context: "Guardian link updated",
    content: "Đã cập nhật liên kết phụ huynh/người giám hộ.",
  },
  MSG14: {
    code: "MSG14",
    messageType: "Toast (Error)",
    context: "No active school year",
    content: "Chưa có năm học đang hoạt động.",
  },
  MSG15: {
    code: "MSG15",
    messageType: "Toast (Error)",
    context: "Class unavailable/capacity conflict",
    content: "Lớp được chọn không còn phù hợp hoặc đã đạt giới hạn sĩ số.",
  },
  MSG16: {
    code: "MSG16",
    messageType: "Toast (Success)",
    context: "Class assignment saved",
    content: "Đã cập nhật phân lớp cho học sinh.",
  },
  MSG17: {
    code: "MSG17",
    messageType: "Inline / Toast (Error)",
    context: "Schedule conflict",
    content: "Thời khóa biểu bị trùng khung giờ. Vui lòng kiểm tra lại.",
  },
  MSG18: {
    code: "MSG18",
    messageType: "Toast (Success)",
    context: "Attendance saved",
    content: "Đã lưu điểm danh.",
  },
  MSG19: {
    code: "MSG19",
    messageType: "Toast (Error)",
    context: "Attendance record locked",
    content: "Bản ghi điểm danh đã bị khóa. Vui lòng liên hệ Giáo vụ nếu cần điều chỉnh.",
  },
  MSG20: {
    code: "MSG20",
    messageType: "Toast (Error)",
    context: "Teacher not authorized for class",
    content: "Bạn không được phân công phụ trách lớp này.",
  },
  MSG21: {
    code: "MSG21",
    messageType: "Toast (Success)",
    context: "Leave request submitted",
    content: "Đã gửi đơn xin nghỉ/vắng học.",
  },
  MSG22: {
    code: "MSG22",
    messageType: "Notification / Toast (Success)",
    context: "Leave approved",
    content: "Đơn xin nghỉ/vắng học đã được chấp thuận.",
  },
  MSG23: {
    code: "MSG23",
    messageType: "Notification / Toast (Info)",
    context: "Leave rejected",
    content: "Đơn xin nghỉ/vắng học không được chấp thuận.",
  },
  MSG24: {
    code: "MSG24",
    messageType: "Inline / Toast (Error)",
    context: "Invalid/overlapping leave dates",
    content: "Khoảng thời gian xin nghỉ không hợp lệ hoặc đang trùng với yêu cầu khác.",
  },
  MSG25: {
    code: "MSG25",
    messageType: "Toast (Success)",
    context: "Lunch registration successful",
    content: "Đăng ký ăn trưa thành công.",
  },
  MSG26: {
    code: "MSG26",
    messageType: "Toast (Success)",
    context: "Lunch cancellation successful",
    content: "Đã hủy đăng ký ăn trưa.",
  },
  MSG27: {
    code: "MSG27",
    messageType: "Toast (Error)",
    context: "Lunch cutoff passed",
    content: "Đã quá thời hạn đăng ký hoặc hủy ăn trưa cho ngày này.",
  },
  MSG28: {
    code: "MSG28",
    messageType: "Toast (Error)",
    context: "Lunch service unavailable",
    content: "Dịch vụ ăn trưa không khả dụng cho ngày đã chọn.",
  },
  MSG29: {
    code: "MSG29",
    messageType: "Toast (Info)",
    context: "Duplicate lunch registration",
    content: "Học sinh đã có đăng ký ăn trưa cho ngày này.",
  },
  MSG30: {
    code: "MSG30",
    messageType: "Toast (Success)",
    context: "Administrative request submitted",
    content: "Đã gửi yêu cầu hành chính.",
  },
  MSG31: {
    code: "MSG31",
    messageType: "Notification / Toast (Success)",
    context: "Request approved",
    content: "Yêu cầu đã được phê duyệt.",
  },
  MSG32: {
    code: "MSG32",
    messageType: "Notification / Toast (Info)",
    context: "Request rejected",
    content: "Yêu cầu không được phê duyệt.",
  },
  MSG33: {
    code: "MSG33",
    messageType: "Notification / Toast (Success)",
    context: "Request completed",
    content: "Yêu cầu đã được xử lý hoàn tất.",
  },
  MSG34: {
    code: "MSG34",
    messageType: "Toast (Error)",
    context: "Request cannot be cancelled",
    content: "Yêu cầu không thể hủy ở trạng thái hiện tại.",
  },
  MSG35: {
    code: "MSG35",
    messageType: "Notification / Toast (Success)",
    context: "Class transfer applied",
    content: "Đã cập nhật chuyển lớp cho học sinh.",
  },
  MSG36: {
    code: "MSG36",
    messageType: "Notification / Toast (Success)",
    context: "School document issued",
    content: "Tài liệu/giấy xác nhận đã được xử lý và phát hành.",
  },
  MSG37: {
    code: "MSG37",
    messageType: "Toast (Success)",
    context: "Notifications marked read",
    content: "Đã đánh dấu thông báo là đã đọc.",
  },
  MSG38: {
    code: "MSG38",
    messageType: "Toast (Success)",
    context: "User account created",
    content: "Tạo tài khoản người dùng thành công.",
  },
  MSG39: {
    code: "MSG39",
    messageType: "Toast (Success)",
    context: "User account deactivated",
    content: "Đã vô hiệu hóa tài khoản người dùng.",
  },
  MSG40: {
    code: "MSG40",
    messageType: "Toast (Success)",
    context: "Role/permission updated",
    content: "Đã cập nhật vai trò và quyền truy cập.",
  },
  MSG41: {
    code: "MSG41",
    messageType: "Inline / Toast (Error)",
    context: "Invalid attachment/import file",
    content: "Tệp không hợp lệ, không đúng định dạng hoặc vượt quá dung lượng cho phép.",
  },
  MSG42: {
    code: "MSG42",
    messageType: "Toast (Error)",
    context: "Audit-log access denied",
    content: "Bạn không có quyền xem nhật ký hệ thống.",
  },
  MSG43: {
    code: "MSG43",
    messageType: "Empty-state message",
    context: "No matching data",
    content: "Không có dữ liệu phù hợp để hiển thị.",
  },
  MSG44: {
    code: "MSG44",
    messageType: "Toast (Success)",
    context: "Configuration saved",
    content: "Đã lưu cấu hình hệ thống.",
  },
  MSG45: {
    code: "MSG45",
    messageType: "Confirmation Dialog",
    context: "Confirm sensitive action",
    content: "Bạn có chắc chắn muốn thực hiện thao tác này?",
  },
  MSG46: {
    code: "MSG46",
    messageType: "Toast (Success)",
    context: "Password changed",
    content: "Đổi mật khẩu thành công.",
  },
  MSG47: {
    code: "MSG47",
    messageType: "Toast (Success)",
    context: "Profile/contact updated",
    content: "Cập nhật thông tin thành công.",
  },
  MSG48: {
    code: "MSG48",
    messageType: "Toast / Summary",
    context: "Import completed",
    content: "Nhập dữ liệu hoàn tất. Vui lòng kiểm tra kết quả các bản ghi thành công và lỗi.",
  },
  MSG49: {
    code: "MSG49",
    messageType: "Toast / Summary (Error)",
    context: "Import has no/partial valid rows",
    content: "Một số dữ liệu không thể nhập. Vui lòng kiểm tra danh sách lỗi.",
  },
  MSG50: {
    code: "MSG50",
    messageType: "Toast (Error)",
    context: "Unexpected system error",
    content: "Đã xảy ra lỗi hệ thống. Vui lòng thử lại sau.",
  },
  MSG51: {
    code: "MSG51",
    messageType: "Toast (Success)",
    context: "Class post published",
    content: "Bài viết lớp học đã được đăng tải thành công.",
  },
  MSG52: {
    code: "MSG52",
    messageType: "Toast (Success)",
    context: "Student evaluation submitted",
    content: "Đã lưu và gửi phiếu nhận xét rèn luyện của học sinh.",
  },
  MSG53: {
    code: "MSG53",
    messageType: "Toast (Success)",
    context: "Evaluation acknowledged",
    content: "Đã xác nhận tiếp nhận thông tin và gửi phản hồi thành công.",
  },
  MSG54: {
    code: "MSG54",
    messageType: "Toast (Info)",
    context: "Comments disabled",
    content: "Bài viết này hiện đã tắt tính năng bình luận.",
  },
  MSG55: {
    code: "MSG55",
    messageType: "Toast (Success)",
    context: "Contact note saved",
    content: "Đã lưu ghi chú liên hệ gia đình.",
  },
  MSG56: {
    code: "MSG56",
    messageType: "Toast (Info)",
    context: "Recovery or activation link requested",
    content: "Nếu địa chỉ email đã được đăng ký, một đường liên kết sẽ được gửi đến hộp thư của bạn. Vui lòng kiểm tra email.",
  },
  MSG57: {
    code: "MSG57",
    messageType: "Inline / Toast (Error)",
    context: "Link invalid, expired, or already used",
    content: "Liên kết không hợp lệ hoặc đã hết hạn. Vui lòng yêu cầu liên kết mới.",
  },
  MSG58: {
    code: "MSG58",
    messageType: "Toast (Error)",
    context: "Too many link requests",
    content: "Bạn đã yêu cầu quá nhiều lần. Vui lòng thử lại sau ít phút.",
  },
  MSG59: {
    code: "MSG59",
    messageType: "Toast (Error)",
    context: "Activation or recovery email could not be sent",
    content: "Không thể gửi email lúc này. Vui lòng thử lại sau.",
  },
  // Placeholders (ASCII keys, AGENTS.md): {count} = SRS {số lượng}
  MSG60: {
    code: "MSG60",
    messageType: "Toast (Success)",
    context: "Parent accounts created",
    content: `Đã tạo ${MSG60_PLACEHOLDER_COUNT} tài khoản phụ huynh; liên kết kích hoạt đã được gửi qua email.`,
  },
  // MSG61 is retired: Office Staff create Parent accounts directly, with no account request or approval (OVR-25). The id is not reused.
  MSG62: {
    code: "MSG62",
    messageType: "Toast / Summary (Error)",
    context: "School year not in Draft",
    content: "Chỉ có thể nhập dữ liệu xếp lớp cho năm học ở trạng thái Bản nháp.",
  },
  MSG63: {
    code: "MSG63",
    messageType: "Toast (Error)",
    context: "School year cannot be activated",
    content: "Không thể kích hoạt năm học: năm học phải ở trạng thái Bản nháp và tất cả các lớp phải được đánh dấu Đã rà soát.",
  },
  MSG64: {
    code: "MSG64",
    messageType: "Inline / Toast (Error)",
    context: "Role locked (account has data)",
    content: "Không thể thay đổi vai trò của tài khoản đã có dữ liệu liên kết.",
  },
  // Placeholders (ASCII keys, AGENTS.md): {roles} = SRS {vai trò}
  MSG65: {
    code: "MSG65",
    messageType: "Confirm Dialog",
    context: "Confirm account enabling or role change",
    content: `Bạn sắp kích hoạt tài khoản với vai trò "${MSG65_PLACEHOLDER_ROLES}". Vui lòng xác nhận.`,
  },
  MSG66: {
    code: "MSG66",
    messageType: "Inline / Toast (Error)",
    context: "Email already used by an enabled account",
    content: "Không thể kích hoạt tài khoản: địa chỉ email đã được một tài khoản đang hoạt động khác sử dụng.",
  },
  MSG67: {
    code: "MSG67",
    messageType: "Toast (Success)",
    context: "Announcement published",
    content: "Đã đăng thông báo của nhà trường.",
  },
  MSG68: {
    code: "MSG68",
    messageType: "Inline / Toast (Error)",
    context: "Attendance for a future date",
    content: "Không thể điểm danh cho ngày tương lai.",
  },
  MSG69: {
    code: "MSG69",
    messageType: "Inline / Toast (Error)",
    context: "Selected date is not a school day",
    content: "Ngày đã chọn không phải ngày học.",
  },
  MSG70: {
    code: "MSG70",
    messageType: "Inline / Toast (Error)",
    context: "Students not yet marked",
    content: "Còn {số lượng} học sinh chưa được điểm danh.",
  },
  MSG71: {
    code: "MSG71",
    messageType: "Inline / Toast (Error)",
    context: "Student not marked on the attendance sheet",
    content: "Học sinh {họ tên} chưa được điểm danh.",
  },
  MSG72: {
    code: "MSG72",
    messageType: "Toast (Error)",
    context: "Today sheet already submitted",
    content: "Bảng điểm danh hôm nay đã được giáo viên nộp. Vui lòng dùng chức năng điều chỉnh từng bản ghi kèm lý do.",
  },
  MSG73: {
    code: "MSG73",
    messageType: "Inline / Toast (Error)",
    context: "Excused absence without approved request needs a note",
    content: "Học sinh {mã học sinh}: vắng có phép chưa có đơn duyệt trên hệ thống cần nhập ghi chú tối thiểu 5 ký tự (ví dụ: Xin phép ngoài hệ thống).",
  },
  MSG74: {
    code: "MSG74",
    messageType: "Toast (Error)",
    context: "Unexcused absence conflicts with approved leave",
    content: "Học sinh {mã học sinh}: đã có đơn xin nghỉ được duyệt, không thể đánh dấu Vắng không phép.",
  },
  MSG75: {
    code: "MSG75",
    messageType: "Inline (Warning)",
    context: "Warning: student attended but meal was cancelled by leave",
    content: "{họ tên}: có đơn nghỉ đã hủy suất ăn nhưng thực tế đi học.",
  },
  MSG76: {
    code: "MSG76",
    messageType: "Inline (Warning)",
    context: "Warning: kitchen cutoff passed, meal cannot be restored",
    content: "{họ tên}: Bếp đã chốt suất lúc {giờ chốt}, không khôi phục được suất ăn.",
  },
  MSG77: {
    code: "MSG77",
    messageType: "Inline / Toast (Error)",
    context: "Past-day attendance requires a reason",
    content: "Bổ sung điểm danh ngày quá khứ bắt buộc nhập lý do từ 5 đến 500 ký tự.",
  },
  MSG78: {
    code: "MSG78",
    messageType: "Inline / Toast (Error)",
    context: "Correction reason required",
    content: "Lý do điều chỉnh bắt buộc từ 5 đến 500 ký tự.",
  },
  MSG79: {
    code: "MSG79",
    messageType: "Toast (Error)",
    context: "Past-day correction to excused absence without a contact note",
    content: "Chỉ được chuyển buổi vắng của ngày đã qua sang Vắng có phép khi buổi vắng đó có ghi chú liên hệ gia đình còn hiệu lực.",
  },
  MSG80: {
    code: "MSG80",
    messageType: "Toast (Error)",
    context: "Correction: unexcused absence conflicts with approved leave",
    content: "Học sinh đã có đơn xin nghỉ được duyệt, không thể đánh dấu Vắng không phép.",
  },
  MSG81: {
    code: "MSG81",
    messageType: "Toast (Info)",
    context: "Correction contains no change",
    content: "Không có thay đổi nào để cập nhật.",
  },
  MSG82: {
    code: "MSG82",
    messageType: "Toast (Success)",
    context: "Attendance record corrected",
    content: "Đã điều chỉnh bản ghi điểm danh thành công.",
  },
  MSG83: {
    code: "MSG83",
    messageType: "Inline / Toast (Error)",
    context: "Re-attendance request reason required",
    content: "Vui lòng nhập lý do yêu cầu điểm danh lại (tối thiểu 5 ký tự).",
  },
  MSG84: {
    code: "MSG84",
    messageType: "Toast (Success)",
    context: "Re-attendance request sent",
    content: "Đã gửi yêu cầu điểm danh lại tới Phòng Giáo vụ.",
  },
  MSG85: {
    code: "MSG85",
    messageType: "Notification (In-app)",
    context: "Office staff notified of a re-attendance request",
    content: "Tiêu đề: GV yêu cầu điểm danh lại lớp {tên lớp} / Nội dung: {họ tên giáo viên} yêu cầu Giáo vụ hỗ trợ điểm danh lại {buổi} ngày {dd/MM/yyyy} cho lớp {tên lớp}. Lý do: {lý do}",
  },
  MSG86: {
    code: "MSG86",
    messageType: "Empty-state message",
    context: "No class student on the selected day",
    content: "Lớp hiện chưa có học sinh nào được xếp vào ngày đã chọn.",
  },
  MSG87: {
    code: "MSG87",
    messageType: "Toast (Error)",
    context: "Temporary password must be changed before continuing",
    content: "Vui lòng đổi mật khẩu tạm thời trước khi tiếp tục.",
  },
  MSG88: {
    code: "MSG88",
    messageType: "Inline / Toast (Error)",
    context: "Email already used by another account (profile update)",
    content: "Email đã được sử dụng bởi một tài khoản khác.",
  },
  MSG89: {
    code: "MSG89",
    messageType: "Inline / Toast (Error)",
    context: "New password equals current password",
    content: "Mật khẩu mới phải khác mật khẩu hiện tại.",
  },
  MSG90: {
    code: "MSG90",
    messageType: "Inline / Toast (Error)",
    context: "New password shorter than 8 characters",
    content: "Mật khẩu mới phải có tối thiểu 8 ký tự.",
  },
  MSG91: {
    code: "MSG91",
    messageType: "Email",
    context: "Password recovery email",
    content: "Tiêu đề: SAWP - Đặt lại mật khẩu / Nội dung: Xin chào {họ tên}, chúng tôi nhận được yêu cầu đặt lại mật khẩu cho tài khoản của bạn. Vui lòng mở đường liên kết để đặt mật khẩu mới. Đường liên kết chỉ dùng được một lần và hết hạn sau {số phút} phút. Nếu bạn không yêu cầu, hãy bỏ qua email này; mật khẩu của bạn không thay đổi.",
  },
  MSG92: {
    code: "MSG92",
    messageType: "Email",
    context: "Account activation email",
    content: "Tiêu đề: SAWP - Kích hoạt tài khoản / Nội dung: Xin chào {họ tên}, tài khoản {email} đã được tạo cho bạn trên hệ thống SAWP. Vui lòng mở đường liên kết để đặt mật khẩu và kích hoạt tài khoản. Đường liên kết chỉ dùng được một lần và hết hạn sau {số giờ} giờ. Nếu đã hết hạn, hãy chọn \"Quên mật khẩu\" trên trang đăng nhập để nhận liên kết mới.",
  },
  MSG93: {
    code: "MSG93",
    messageType: "Toast (Success)",
    context: "Student record created",
    content: "Tạo hồ sơ học sinh thành công!",
  },
  MSG94: {
    code: "MSG94",
    messageType: "Toast (Success)",
    context: "Student record activated",
    content: "Đã kích hoạt hồ sơ học sinh {họ tên}!",
  },
  MSG95: {
    code: "MSG95",
    messageType: "Toast (Info)",
    context: "Duplicate student code detected during creation",
    content: "Mã học sinh đã tồn tại trong hệ thống. Đang chuyển sang màn hình giải quyết trùng lặp.",
  },
  MSG96: {
    code: "MSG96",
    messageType: "Toast (Success)",
    context: "Duplicate student record resolved",
    content: "Xử lý trùng lặp hồ sơ thành công!",
  },
  MSG97: {
    code: "MSG97",
    messageType: "Inline / Toast (Error)",
    context: "Student code format invalid",
    content: "Mã học sinh chỉ được chứa chữ cái, chữ số, dấu gạch ngang (-) và gạch dưới (_) từ 3 đến 30 ký tự.",
  },
  // OVR-23 (BR-79): MSG98, MSG99 and MSG324 are warnings that Office Staff acknowledge, never refusals.
  // Placeholders: {age} = SRS {tuổi}, {grade} = SRS {khối}, {years} = SRS {số năm}.
  MSG98: {
    code: "MSG98",
    messageType: "Inline (Warning)",
    context: "Student age outside the standard primary-school ages (BR-79)",
    content: `Học sinh ${MSG98_PLACEHOLDER_AGE} tuổi, ngoài độ tuổi chuẩn của học sinh tiểu học (6–10 tuổi). Kiểm tra hồ sơ của trường trước khi nhập.`,
  },
  MSG99: {
    code: "MSG99",
    messageType: "Inline (Warning)",
    context: "Student older than the standard age of the grade (BR-79)",
    content: `Học sinh lớn hơn độ tuổi chuẩn của Khối ${MSG99_PLACEHOLDER_GRADE} ${MSG99_PLACEHOLDER_YEARS} tuổi. Kiểm tra hồ sơ của trường (vào lớp 1 muộn, quyết định của Chủ tịch UBND cấp xã hoặc lưu ban).`,
  },
  // MSG100 (class full on student create or update) is retired: a student is created and updated without a class
  // (OVR-18). The id is not reused.
  MSG101: {
    code: "MSG101",
    messageType: "Inline / Toast (Error)",
    context: "Student code already exists (shows owner)",
    content: "Mã học sinh '{mã học sinh}' đã tồn tại trong hệ thống (Học sinh: {họ tên}).",
  },
  MSG102: {
    code: "MSG102",
    messageType: "Toast (Success)",
    context: "Student record updated",
    content: "Đã cập nhật hồ sơ học sinh thành công!",
  },
  MSG103: {
    code: "MSG103",
    messageType: "Inline / Toast (Error)",
    context: "Student full name length invalid (2-100 chars)",
    content: "Họ và tên học sinh phải có độ dài từ 2 đến 100 ký tự.",
  },
  MSG104: {
    code: "MSG104",
    messageType: "Inline / Toast (Error)",
    context: "Date of birth is in the future",
    content: "Ngày sinh không hợp lệ (không thể là ngày trong tương lai).",
  },
  MSG105: {
    code: "MSG105",
    messageType: "Toast (Success)",
    context: "Excel template downloaded",
    content: "Đã tải tệp mẫu Excel thành công!",
  },
  MSG106: {
    code: "MSG106",
    messageType: "Toast (Success)",
    context: "Excel file parsed",
    content: "Đã phân tích {số lượng} dòng dữ liệu từ Excel!",
  },
  MSG107: {
    code: "MSG107",
    messageType: "Confirmation Dialog",
    context: "Confirm student import",
    content: "Xác nhận nhập {số lượng} học sinh hợp lệ",
  },
  MSG108: {
    code: "MSG108",
    messageType: "Toast (Success)",
    context: "Students imported successfully",
    content: "Nhập thành công {số lượng} học sinh mới vào hệ thống!",
  },
  MSG111: {
    code: "MSG111",
    messageType: "Inline (Warning)",
    context: "Guardian match: existing profile reused despite different name",
    content: "Dùng hồ sơ có sẵn \"{họ tên}\" (họ tên trong dữ liệu khác).",
  },
  MSG112: {
    code: "MSG112",
    messageType: "Toast (Error)",
    context: "Guardian match: several profiles share the email",
    content: "Có nhiều hồ sơ người giám hộ trùng email; cần kiểm tra lại dữ liệu.",
  },
  MSG114: {
    code: "MSG114",
    messageType: "Inline / Toast (Error)",
    context: "Excel file contains no worksheet",
    content: "Tệp Excel không chứa trang tính (sheet) nào.",
  },
  MSG115: {
    code: "MSG115",
    messageType: "Inline / Toast (Error)",
    context: "Excel file contains no valid data row",
    content: "Tệp Excel không có dòng dữ liệu hợp lệ nào.",
  },
  MSG116: {
    code: "MSG116",
    messageType: "Inline / Toast (Error)",
    context: "Only .xlsx files are supported",
    content: "Vui lòng chọn tệp Excel định dạng .xlsx!",
  },
  MSG117: {
    code: "MSG117",
    messageType: "Inline / Toast (Error)",
    context: "No valid record to import",
    content: "Không có bản ghi hợp lệ nào để nhập.",
  },
  MSG118: {
    code: "MSG118",
    messageType: "Confirmation Dialog",
    context: "Confirm unlinking a guardian",
    // Placeholders: {confirmQuestion} = SRS {nội dung MSG45} (the text of MSG45), {guardianName} = SRS {họ tên người giám hộ}, {studentName} = SRS {họ tên học sinh}
    content: `${MSG118_PLACEHOLDER_CONFIRM_QUESTION} / (Gỡ liên kết ${MSG118_PLACEHOLDER_GUARDIAN_NAME} khỏi học sinh ${MSG118_PLACEHOLDER_STUDENT_NAME})`,
  },
  MSG119: {
    code: "MSG119",
    messageType: "Toast (Error)",
    context: "Guardian already linked to the student",
    content: "Người giám hộ này đã được liên kết với học sinh.",
  },
  MSG120: {
    code: "MSG120",
    messageType: "Toast (Error)",
    context: "Active student needs a primary guardian (update)",
    content: "Học sinh đang học cần có một người giám hộ chính. Hãy chọn người giám hộ chính khác trước.",
  },
  MSG121: {
    code: "MSG121",
    messageType: "Toast (Error)",
    context: "Primary guardian of an active student cannot be unlinked",
    content: "Không thể gỡ người giám hộ chính của học sinh đang học. Hãy chọn người giám hộ chính khác trước.",
  },
  MSG122: {
    code: "MSG122",
    messageType: "Inline / Toast (Error)",
    context: "Guardian phone number invalid",
    content: "Số điện thoại phải gồm đúng 10 chữ số (bắt đầu bằng số 0, ví dụ: 0912345678).",
  },
  MSG123: {
    code: "MSG123",
    messageType: "Inline / Toast (Error)",
    context: "Guardian email invalid",
    content: "Email người giám hộ không hợp lệ.",
  },
  // MSG125 is retired: Office Staff create Parent accounts directly, with no account request or approval (OVR-25). The id is not reused.
  // MSG126 is retired: Office Staff create Parent accounts directly, with no account request or approval (OVR-25). The id is not reused.
  MSG127: {
    code: "MSG127",
    messageType: "Toast (Error)",
    context: "Resend activation: account is not pending activation",
    content: "Chỉ gửi lại liên kết cho tài khoản đang chờ kích hoạt.",
  },
  // MSG128 is retired: Office Staff create Parent accounts directly, with no account request or approval (OVR-25). The id is not reused.
  // MSG129 is retired: Office Staff create Parent accounts directly, with no account request or approval (OVR-25). The id is not reused.
  // MSG130 is retired: Office Staff create Parent accounts directly, with no account request or approval (OVR-25). The id is not reused.
  MSG131: {
    code: "MSG131",
    messageType: "Inline / Toast (Error)",
    context: "No guardian selected",
    content: "Vui lòng chọn ít nhất một người giám hộ.",
  },
  MSG132: {
    code: "MSG132",
    messageType: "Toast (Error)",
    context: "Guardian already has an account",
    content: "Người giám hộ đã có tài khoản.",
  },
  MSG133: {
    code: "MSG133",
    messageType: "Toast (Error)",
    context: "Guardian profile has no email (BR-64)",
    content: "Hồ sơ người giám hộ chưa có email.",
  },
  MSG134: {
    code: "MSG134",
    messageType: "Toast (Error)",
    context: "Guardian email is invalid",
    content: "Email không hợp lệ.",
  },
  MSG135: {
    code: "MSG135",
    messageType: "Toast (Error)",
    context: "Guardian email belongs to a staff account (BR-68)",
    content: "Email thuộc một tài khoản nhân sự; tài khoản phụ huynh cần một email khác. Hãy sửa email trong hồ sơ người giám hộ rồi gửi lại.",
  },
  MSG136: {
    code: "MSG136",
    messageType: "Toast (Error)",
    context: "Guardian email already used by another account",
    content: "Email đã được dùng cho một tài khoản khác.",
  },
  // MSG137 is retired: Office Staff create Parent accounts directly, with no account request or approval (OVR-25). The id is not reused.
  MSG138: {
    code: "MSG138",
    messageType: "Toast (Error)",
    context: "Same email selected twice",
    content: "Email này xuất hiện hai lần trong danh sách đã chọn.",
  },
  // Placeholders (ASCII keys, AGENTS.md): {guardianName} = SRS {họ tên}; {reason} = SRS {lý do}
  MSG139: {
    code: "MSG139",
    messageType: "Toast (Error)",
    context: "Row not created because of a check",
    content: `${MSG139_PLACEHOLDER_GUARDIAN_NAME}: ${MSG139_PLACEHOLDER_REASON} – không tạo tài khoản.`,
  },
  MSG140: {
    code: "MSG140",
    messageType: "Inline / Toast (Error)",
    context: "Calendar day invalid",
    content: "Ngày cấu hình lịch học không hợp lệ.",
  },
  MSG141: {
    code: "MSG141",
    messageType: "Inline / Toast (Error)",
    context: "Calendar note too long",
    content: "Ghi chú không được vượt quá 250 ký tự.",
  },
  MSG142: {
    code: "MSG142",
    messageType: "Toast (Error)",
    context: "Selected school year not found",
    content: "Không tìm thấy năm học được chọn.",
  },
  MSG143: {
    code: "MSG143",
    messageType: "Toast (Error)",
    context: "Calendar date outside the school year",
    content: "Ngày {ngày} nằm ngoài phạm vi năm học {năm học} ({ngày bắt đầu} – {ngày kết thúc}).",
  },
  MSG144: {
    code: "MSG144",
    messageType: "Inline / Toast (Error)",
    context: "Lunch configuration date required",
    content: "Ngày cấu hình bán trú là bắt buộc.",
  },
  MSG145: {
    code: "MSG145",
    messageType: "Inline / Toast (Error)",
    context: "Calendar range not fully selected",
    content: "Vui lòng chọn đầy đủ Từ ngày và Đến ngày.",
  },
  MSG146: {
    code: "MSG146",
    messageType: "Inline / Toast (Error)",
    context: "Calendar end date before start date",
    content: "Đến ngày phải lớn hơn hoặc bằng Từ ngày.",
  },
  MSG147: {
    code: "MSG147",
    messageType: "Inline / Toast (Error)",
    context: "Calendar bulk update limited to 90 days",
    content: "Chỉ hỗ trợ cập nhật tối đa 90 ngày mỗi lần.",
  },
  MSG148: {
    code: "MSG148",
    messageType: "Notification (In-app)",
    context: "Homeroom teacher notified of a new leave request",
    content: "Tiêu đề: Đơn xin nghỉ học mới / Nội dung: Phụ huynh học sinh đã gửi đơn xin nghỉ từ {từ ngày} đến {đến ngày} ({số lượng} ngày học). Mã đơn: {mã đơn}",
  },
  MSG149: {
    code: "MSG149",
    messageType: "Notification (In-app)",
    context: "School Board notified of a leave request from a class without homeroom teacher",
    content: "Tiêu đề: Đơn xin nghỉ học mới (lớp chưa có GVCN) / Nội dung: Lớp {tên lớp} hiện chưa phân công GVCN. {nội dung đơn}",
  },
  MSG150: {
    code: "MSG150",
    messageType: "Toast (Success)",
    context: "Leave request submitted (to homeroom teacher)",
    content: "Đã gửi đơn xin nghỉ thành công! GVCN sẽ sớm xem xét.",
  },
  MSG151: {
    code: "MSG151",
    messageType: "Toast (Success)",
    context: "Leave request updated and resubmitted",
    content: "Đã cập nhật và gửi lại đơn xin nghỉ học thành công.",
  },
  MSG152: {
    code: "MSG152",
    messageType: "Notification (In-app)",
    context: "Teacher notified that the parent updated a leave request",
    content: "Tiêu đề: Phụ huynh đã cập nhật đơn xin nghỉ học / Nội dung: Đơn xin nghỉ {mã đơn} của học sinh {họ tên} đã được phụ huynh bổ sung/chỉnh sửa ({từ ngày} - {đến ngày}, {số lượng} ngày học).",
  },
  MSG153: {
    code: "MSG153",
    messageType: "Toast (Success)",
    context: "Leave request cancelled by the parent",
    content: "Đã hủy đơn xin nghỉ học thành công.",
  },
  MSG154: {
    code: "MSG154",
    messageType: "Toast (Success)",
    context: "Leave request partially withdrawn",
    content: "Đã thu hồi các ngày chưa qua giờ chốt của đơn nghỉ và khôi phục suất ăn liên quan.",
  },
  MSG155: {
    code: "MSG155",
    messageType: "Toast (Success)",
    context: "Approved leave request withdrawn",
    content: "Đã thu hồi đơn xin nghỉ đã duyệt và khôi phục suất ăn (nếu có) thành công.",
  },
  MSG156: {
    code: "MSG156",
    messageType: "Notification (In-app)",
    context: "Teacher notified that the parent withdrew an approved leave request",
    content: "Tiêu đề: Phụ huynh đã thu hồi đơn nghỉ đã duyệt / Nội dung: Phụ huynh học sinh {họ tên} đã thu hồi đơn nghỉ {mã đơn} cho ngày ({danh sách ngày}) trước giờ chốt. Lý do: {lý do}",
  },
  MSG157: {
    code: "MSG157",
    messageType: "Inline / Toast (Error)",
    context: "Leave date in the past",
    content: "Không thể xin nghỉ học cho ngày trong quá khứ.",
  },
  MSG158: {
    code: "MSG158",
    messageType: "Inline / Toast (Error)",
    context: "Leave start date after end date",
    content: "Ngày bắt đầu nghỉ không được lớn hơn ngày kết thúc.",
  },
  MSG159: {
    code: "MSG159",
    messageType: "Inline / Toast (Error)",
    context: "Leave dates not selected",
    content: "Vui lòng chọn ngày bắt đầu và ngày kết thúc nghỉ.",
  },
  MSG160: {
    code: "MSG160",
    messageType: "Inline / Toast (Error)",
    context: "Leave exceeds the end of the school year",
    content: "Thời gian xin nghỉ không được vượt quá ngày kết thúc năm học hiện tại ({ngày kết thúc năm học}).",
  },
  MSG161: {
    code: "MSG161",
    messageType: "Inline / Toast (Error)",
    context: "Leave start too far in advance",
    content: "Không thể đặt ngày bắt đầu xin nghỉ quá {số ngày} ngày kể từ hôm nay.",
  },
  MSG162: {
    code: "MSG162",
    messageType: "Inline / Toast (Error)",
    context: "Leave calendar span too long",
    content: "Khoảng thời gian xin nghỉ không được vượt quá {số ngày} ngày lịch.",
  },
  MSG163: {
    code: "MSG163",
    messageType: "Inline / Toast (Error)",
    context: "Leave range contains no school day",
    content: "Khoảng thời gian xin nghỉ chỉ gồm ngày cuối tuần hoặc ngày nghỉ lễ. Vui lòng chọn ngày học.",
  },
  MSG164: {
    code: "MSG164",
    messageType: "Inline / Toast (Error)",
    context: "Leave school days exceed limit",
    content: "Tổng số ngày học xin nghỉ không được vượt quá {số ngày} ngày học.",
  },
  MSG165: {
    code: "MSG165",
    messageType: "Inline / Toast (Error)",
    context: "Keep-meal option only for morning leave",
    content: "Tùy chọn giữ suất ăn bán trú chỉ áp dụng cho đơn nghỉ buổi sáng (trưa học sinh vào trường ăn để học buổi chiều).",
  },
  MSG166: {
    code: "MSG166",
    messageType: "Inline / Toast (Error)",
    context: "Keep-meal option without lunch registration",
    content: "Học sinh chưa đăng ký suất ăn bán trú trong các ngày xin nghỉ nên không thể chọn giữ suất ăn.",
  },
  MSG167: {
    code: "MSG167",
    messageType: "Inline / Toast (Error)",
    context: "Leave reason missing",
    content: "Vui lòng nhập lý do xin nghỉ học.",
  },
  MSG168: {
    code: "MSG168",
    messageType: "Inline / Toast (Error)",
    context: "Leave reason length invalid",
    content: "Lý do xin nghỉ học phải từ 5 đến 500 ký tự.",
  },
  MSG169: {
    code: "MSG169",
    messageType: "Inline / Toast (Error)",
    context: "Too many leave attachments",
    content: "Chỉ được đính kèm tối đa 5 tệp minh chứng cho mỗi đơn xin nghỉ.",
  },
  MSG170: {
    code: "MSG170",
    messageType: "Inline / Toast (Error)",
    context: "Attachment path invalid",
    content: "Đường dẫn tệp đính kèm không hợp lệ. Vui lòng tải tệp lên qua hệ thống (chỉ hỗ trợ PDF, JPG, PNG).",
  },
  MSG171: {
    code: "MSG171",
    messageType: "Inline / Toast (Error)",
    context: "Student not selected for the leave request",
    content: "Vui lòng chọn học sinh.",
  },
  MSG172: {
    code: "MSG172",
    messageType: "Toast (Error)",
    context: "Overlapping leave request exists",
    content: "Học sinh đã có đơn xin nghỉ trùng khoảng thời gian này đang chờ duyệt hoặc đã duyệt.",
  },
  MSG173: {
    code: "MSG173",
    messageType: "Toast (Error)",
    context: "Leave request cannot be cancelled in this status",
    content: "Chỉ có thể hủy đơn khi đơn đang ở trạng thái Chờ duyệt hoặc Yêu cầu bổ sung thông tin.",
  },
  MSG174: {
    code: "MSG174",
    messageType: "Toast (Error)",
    context: "Withdrawal impossible: all days past cutoff or locked",
    content: "Tất cả các ngày trong đơn đã qua giờ chốt hoặc đã bị khóa, không thể thu hồi đơn đã duyệt.",
  },
  MSG175: {
    code: "MSG175",
    messageType: "Inline / Toast (Error)",
    context: "Attendance report range too long",
    content: "Khoảng thời gian không hợp lệ (tối đa 366 ngày và Từ ngày phải trước Đến ngày).",
  },
  MSG176: {
    code: "MSG176",
    messageType: "Inline / Toast (Error)",
    context: "Matrix range too long",
    content: "Khoảng thời gian xem ma trận tối đa 31 ngày và Từ ngày phải trước Đến ngày.",
  },
  MSG177: {
    code: "MSG177",
    messageType: "Inline / Toast (Error)",
    context: "From-date after to-date",
    content: "Từ ngày phải trước hoặc bằng Đến ngày.",
  },
  MSG178: {
    code: "MSG178",
    messageType: "Empty-state message",
    context: "No attendance data in range",
    content: "Không có dữ liệu chuyên cần trong khoảng thời gian đã chọn.",
  },
  MSG179: {
    code: "MSG179",
    messageType: "Notification (In-app)",
    context: "Parent confirmation of lunch registration",
    content: "Tiêu đề: Xác nhận đăng ký bán trú / Nội dung: Đã đăng ký thành công {số lượng} ngày ăn bán trú ({danh sách ngày}) cho học sinh {họ tên}.",
  },
  // MSG180 (meal type and allergy note updated) and MSG185 (special diet needs a description) are retired:
  // one standard lunch for everyone (OVR-14, docs/lunch-simplification.md).
  MSG181: {
    code: "MSG181",
    messageType: "Toast (Error)",
    context: "Lunch registration deadline passed",
    content: "Đã quá thời hạn đăng ký ({giờ chốt}) cho ngày {ngày}.",
  },
  MSG182: {
    code: "MSG182",
    messageType: "Toast (Error)",
    context: "Student has approved leave on selected lunch date",
    content: "Học sinh đã có đơn xin nghỉ được phê duyệt cho ngày {ngày}. Vui lòng thu hồi đơn xin nghỉ trước khi đăng ký lại suất ăn.",
  },
  MSG183: {
    code: "MSG183",
    messageType: "Toast (Error)",
    context: "Approved leave blocks lunch registration (ParentLunchPage)",
    content: "Ngày này học sinh đang có đơn xin nghỉ đã được phê duyệt. Vui lòng thu hồi đơn xin nghỉ trước khi đăng ký lại suất ăn.",
  },
  MSG184: {
    code: "MSG184",
    messageType: "Toast (Error)",
    context: "Day without lunch service",
    content: "Ngày {ngày} không phục vụ ăn trưa.",
  },
  MSG186: {
    code: "MSG186",
    messageType: "Notification (In-app)",
    context: "Parent confirmation of lunch cancellation",
    content: "Tiêu đề: Đã hủy đăng ký suất ăn bán trú / Nội dung: Đã hủy suất ăn bán trú ngày {ngày} của học sinh {họ tên} trước giờ chốt ({giờ chốt}).",
  },
  MSG187: {
    code: "MSG187",
    messageType: "Toast (Error)",
    context: "No valid lunch registration for the day",
    content: "Không tìm thấy đăng ký ăn trưa còn hiệu lực cho ngày đã chọn.",
  },
  MSG188: {
    code: "MSG188",
    messageType: "Empty-state message",
    context: "No boarding data",
    content: "Không có dữ liệu bán trú phù hợp.",
  },
  MSG189: {
    code: "MSG189",
    messageType: "Notification (In-app)",
    context: "Parent notified that a lunch was cancelled because school does not serve",
    content: "Tiêu đề: Thông báo hủy suất ăn do đóng ngày phục vụ / Nội dung: Suất ăn bán trú ngày {ngày} của học sinh {họ tên} đã được tự động hủy do nhà trường không phục vụ bán trú ngày này.",
  },
  MSG190: {
    code: "MSG190",
    messageType: "Toast (Success)",
    context: "Lunch day configuration saved with auto-cancellations",
    content: "Đã cập nhật cấu hình ngày phục vụ và tự động hủy {số lượng} suất ăn đã đăng ký.",
  },
  MSG191: {
    code: "MSG191",
    messageType: "Toast (Success)",
    context: "Lunch configuration saved for several days",
    content: "Đã cập nhật cấu hình cho {số lượng} ngày trong tuần!",
  },
  MSG192: {
    code: "MSG192",
    messageType: "Toast (Success)",
    context: "Meal list locked and sent to the kitchen",
    content: "Đã chốt danh sách suất ăn gửi nhà bếp thành công (mốc {giờ chốt})",
  },
  MSG193: {
    code: "MSG193",
    messageType: "Inline / Toast (Error)",
    context: "Unlock reason required",
    content: "Bắt buộc phải nhập lý do mở khóa ngày bán trú.",
  },
  MSG194: {
    code: "MSG194",
    messageType: "Toast (Success)",
    context: "Lunch day unlocked",
    content: "Đã mở khóa ngày bán trú {ngày} thành công.",
  },
  MSG195: {
    code: "MSG195",
    messageType: "Inline / Toast (Error)",
    context: "Lunch cutoff time out of range",
    content: "Giờ chốt suất ăn phải có định dạng HH:mm trong khoảng 06:00 đến 11:00 (trước giờ ăn trưa).",
  },
  MSG196: {
    code: "MSG196",
    messageType: "Toast (Error)",
    context: "Lunch day already closed (locked)",
    content: "Ngày ({ngày}) đã chốt sổ bán trú. Vui lòng mở khóa trước khi thay đổi cấu hình.",
  },
  MSG197: {
    code: "MSG197",
    messageType: "Toast (Error)",
    context: "Day can only be locked if today or past",
    content: "Chỉ được chốt/khóa suất ăn cho ngày hôm nay hoặc ngày đã qua.",
  },
  MSG198: {
    code: "MSG198",
    messageType: "Toast (Success)",
    context: "Daily boarding operation list exported to CSV",
    content: "Đã xuất danh sách vận hành bán trú (.csv) thành công.",
  },
  MSG199: {
    code: "MSG199",
    messageType: "Inline / Toast (Error)",
    context: "Restoration reason required",
    content: "Bắt buộc phải nhập lý do khi khôi phục suất ăn sau giờ chốt.",
  },
  MSG200: {
    code: "MSG200",
    messageType: "Notification (In-app)",
    context: "Alert: meal restored after cutoff",
    content: "Tiêu đề: Cảnh báo: Khôi phục suất ăn sau giờ chốt / Nội dung: Suất ăn ngày {ngày} của học sinh {họ tên} đã được khôi phục ngoại lệ sau giờ chốt ({giờ chốt}). Lý do: {lý do}",
  },
  MSG201: {
    code: "MSG201",
    messageType: "Toast (Success)",
    context: "Meal restored",
    content: "Đã khôi phục suất ăn",
  },
  MSG202: {
    code: "MSG202",
    messageType: "Toast (Error)",
    context: "Meal restoration after cutoff not permitted",
    content: "Đã qua giờ chốt ({giờ chốt}) hoặc ngày đã khóa. Chỉ Nhân viên bán trú / Quản trị viên mới được phép khôi phục ngoại lệ.",
  },
  MSG203: {
    code: "MSG203",
    messageType: "Toast (Error)",
    context: "No cancelled registration to restore",
    content: "Học sinh chưa có bản ghi đăng ký bán trú bị hủy cho ngày này",
  },
  MSG204: {
    code: "MSG204",
    messageType: "Toast (Success)",
    context: "Class meal summary exported to CSV",
    content: "Đã xuất bảng tổng hợp suất ăn theo lớp (.csv) thành công.",
  },
  MSG205: {
    code: "MSG205",
    messageType: "Toast (Success)",
    context: "Boarding statistics report exported to CSV",
    content: "Đã xuất báo cáo thống kê bán trú (.csv)!",
  },
  MSG206: {
    code: "MSG206",
    messageType: "Inline / Toast (Error)",
    context: "Lunch report range invalid",
    content: "Khoảng thời gian báo cáo không hợp lệ (tối đa 92 ngày).",
  },
  MSG207: {
    code: "MSG207",
    messageType: "Inline / Toast (Error)",
    context: "Report period exceeds 92 days (headcount page)",
    content: "Khoảng thời gian báo cáo tối đa 92 ngày.",
  },
  MSG208: {
    code: "MSG208",
    messageType: "Notification (In-app)",
    context: "Office staff notified of a class transfer request",
    content: "Tiêu đề: Yêu cầu chuyển lớp mới / Nội dung: Phụ huynh học sinh {họ tên} vừa nộp đơn xin chuyển từ lớp {lớp hiện tại} sang lớp {lớp muốn chuyển}.",
  },
  MSG209: {
    code: "MSG209",
    messageType: "Toast (Success)",
    context: "Class transfer request submitted",
    content: "Đã gửi đơn xin chuyển lớp thành công!",
  },
  MSG210: {
    code: "MSG210",
    messageType: "Toast (Success)",
    context: "Request resubmitted by the parent",
    content: "Đã nộp lại hồ sơ thành công! Giáo vụ sẽ kiểm tra lại.",
  },
  MSG211: {
    code: "MSG211",
    messageType: "Notification (In-app)",
    context: "Office staff notified that the parent resubmitted a request",
    content: "Tiêu đề: Phụ huynh đã cập nhật & nộp lại hồ sơ / Nội dung: Đơn {mã đơn} của học sinh {họ tên} đã được phụ huynh bổ sung hồ sơ. Vui lòng kiểm tra lại.",
  },
  MSG212: {
    code: "MSG212",
    messageType: "Toast (Error)",
    context: "Student has no class, transfer impossible",
    content: "Học sinh hiện chưa được xếp vào lớp nào nên không thể xin chuyển lớp.",
  },
  MSG213: {
    code: "MSG213",
    messageType: "Toast (Error)",
    context: "Target class equals the current class",
    content: "Lớp muốn chuyển tới trùng với lớp hiện tại của học sinh.",
  },
  MSG214: {
    code: "MSG214",
    messageType: "Toast (Error)",
    context: "Target class is full (transfer request)",
    content: "Lớp {tên lớp} đã đủ sĩ số ({số hiện có}/{sĩ số tối đa}). Không thể nộp đơn xin chuyển tới lớp này.",
  },
  MSG215: {
    code: "MSG215",
    messageType: "Toast (Error)",
    context: "Transfer only allowed within the same grade",
    content: "Chỉ được xin chuyển lớp trong cùng khối (Khối {khối}). Lớp đích '{tên lớp}' thuộc Khối {khối đích}.",
  },
  MSG216: {
    code: "MSG216",
    messageType: "Toast (Error)",
    context: "Student already has a transfer request in progress (UC-37 E1)",
    content: "Học sinh hiện đang có một đơn xin chuyển lớp đang trong quá trình xử lý.",
  },
  MSG217: {
    code: "MSG217",
    messageType: "Inline / Toast (Error)",
    context: "Transfer effective date in the past",
    content: "Ngày mong muốn chuyển lớp không được là ngày trong quá khứ.",
  },
  MSG218: {
    code: "MSG218",
    messageType: "Inline / Toast (Error)",
    context: "File exceeds 10MB",
    content: "Kích thước tệp không được vượt quá 10MB.",
  },
  MSG219: {
    code: "MSG219",
    messageType: "Notification (In-app)",
    context: "School Board notified of a class transfer proposal",
    content: "Tiêu đề: Đề xuất chuyển lớp chờ phê duyệt / Nội dung: Giáo vụ đã thẩm định và đề xuất chuyển lớp cho học sinh {họ tên} (Đơn {mã đơn}).",
  },
  MSG220: {
    code: "MSG220",
    messageType: "Toast (Success)",
    context: "Transfer proposal submitted to the School Board",
    content: "Đã gửi đề xuất chuyển lớp lên Ban Giám Hiệu phê duyệt!",
  },
  MSG221: {
    code: "MSG221",
    messageType: "Inline / Toast (Error)",
    context: "Amendment request content required",
    content: "Vui lòng nhập nội dung yêu cầu bổ sung (tối thiểu 5 ký tự).",
  },
  MSG222: {
    code: "MSG222",
    messageType: "Toast (Success)",
    context: "Amendment request sent to parent (transfer modal)",
    content: "Đã gửi yêu cầu bổ sung hồ sơ tới phụ huynh!",
  },
  MSG223: {
    code: "MSG223",
    messageType: "Notification (In-app)",
    context: "Parent notified that a request needs more information",
    content: "Tiêu đề: Yêu cầu bổ sung thông tin đơn {mã đơn} / Nội dung: Giáo vụ đã gửi yêu cầu bổ sung hồ sơ cho học sinh {họ tên}: {nội dung yêu cầu}",
  },
  MSG224: {
    code: "MSG224",
    messageType: "Inline / Toast (Error)",
    context: "Rejection reason required (min 5 characters)",
    content: "Vui lòng nhập lý do từ chối đơn (tối thiểu 5 ký tự).",
  },
  MSG225: {
    code: "MSG225",
    messageType: "Toast (Success)",
    context: "Request rejected by office staff",
    content: "Đã từ chối đơn thành công!",
  },
  MSG226: {
    code: "MSG226",
    messageType: "Notification (In-app)",
    context: "Parent notified that office staff rejected a request",
    content: "Tiêu đề: Yêu cầu hành chính bị từ chối tiếp nhận / Nội dung: Đơn {mã đơn} ({loại đơn}) cho học sinh {họ tên} không được Giáo vụ tiếp nhận. Lý do: {lý do}",
  },
  MSG227: {
    code: "MSG227",
    messageType: "Toast (Error)",
    context: "Target class became full before endorsement",
    content: "Lớp {tên lớp} đã đủ sĩ số ({số hiện có}/{sĩ số tối đa}).",
  },
  MSG228: {
    code: "MSG228",
    messageType: "Inline / Toast (Error)",
    context: "Effective date of class transfer not selected",
    content: "Vui lòng chọn ngày có hiệu lực chuyển lớp (không được để trống).",
  },
  MSG229: {
    code: "MSG229",
    messageType: "Inline / Toast (Error)",
    context: "Effective date of class transfer in the past",
    content: "Ngày có hiệu lực chuyển lớp không được là ngày trong quá khứ.",
  },
  MSG230: {
    code: "MSG230",
    messageType: "Toast (Error)",
    context: "Request waits for parent amendment, cannot be submitted to the Board",
    content: "Hồ sơ đang ở trạng thái chờ phụ huynh bổ sung thông tin/giấy tờ. Giáo vụ chỉ có thể trình Ban Giám Hiệu sau khi phụ huynh đã hoàn tất bổ sung.",
  },
  MSG231: {
    code: "MSG231",
    messageType: "Toast (Error)",
    context: "Transfer request awaiting parent amendment (modal)",
    content: "Đơn đang chờ phụ huynh bổ sung hồ sơ. Chưa thể trình Ban Giám Hiệu.",
  },
  MSG232: {
    code: "MSG232",
    messageType: "Notification (In-app)",
    context: "Parent notified that the Board approved a class transfer",
    content: "Tiêu đề: BGH đã duyệt đơn chuyển lớp / Nội dung: Đơn chuyển lớp {mã đơn} của học sinh {họ tên} đã được Ban Giám Hiệu phê duyệt. Giáo vụ sẽ thực hiện điều chuyển lớp trong thời gian sớm nhất.",
  },
  MSG233: {
    code: "MSG233",
    messageType: "Notification (In-app)",
    context: "Office staff notified that the Board approved a class transfer",
    content: "Tiêu đề: BGH đã duyệt đơn chuyển lớp / Nội dung: Đơn chuyển lớp {mã đơn} của học sinh {họ tên} đã được BGH duyệt. Vui lòng thực hiện thao tác chuyển lớp.",
  },
  MSG234: {
    code: "MSG234",
    messageType: "Notification (In-app)",
    context: "Parent notified that the Board rejected a request",
    content: "Tiêu đề: Yêu cầu hành chính không được phê duyệt / Nội dung: Yêu cầu {mã đơn} ({loại đơn}) cho học sinh {họ tên} không được BGH phê duyệt. Lý do: {lý do}",
  },
  MSG235: {
    code: "MSG235",
    messageType: "Toast (Success)",
    context: "Board approved class transfer request",
    content: "Đã duyệt đơn chuyển lớp! Hồ sơ đã được chuyển tới Giáo vụ để thực thi phân lớp.",
  },
  MSG236: {
    code: "MSG236",
    messageType: "Toast (Success)",
    context: "Request rejected by the Board and logged",
    content: "Đã từ chối đơn yêu cầu và lưu vào nhật ký hệ thống.",
  },
  MSG237: {
    code: "MSG237",
    messageType: "Inline / Toast (Error)",
    context: "Signed document file required before approval",
    content: "Vui lòng tải lên tệp văn bản đã gắn chữ ký số / đóng dấu (PDF hoặc Ảnh) trước khi phê duyệt phát hành.",
  },
  MSG238: {
    code: "MSG238",
    messageType: "Toast (Success)",
    context: "Board approved and issued official document",
    content: "Đã phê duyệt và phát hành văn bản chính thức!",
  },
  MSG239: {
    code: "MSG239",
    messageType: "Inline / Toast (Error)",
    context: "Board return note required",
    content: "Vui lòng nhập nội dung yêu cầu Giáo vụ chỉnh sửa / gửi lại (tối thiểu 5 ký tự).",
  },
  MSG240: {
    code: "MSG240",
    messageType: "Toast (Success)",
    context: "Request returned to office staff by the Board",
    content: "Đã trả hồ sơ về cho bộ phận Giáo vụ chỉnh sửa và trình lại!",
  },
  MSG241: {
    code: "MSG241",
    messageType: "Inline / Toast (Error)",
    context: "Board rejection reason required",
    content: "Vui lòng nhập lý do từ chối yêu cầu (tối thiểu 5 ký tự).",
  },
  MSG242: {
    code: "MSG242",
    messageType: "Inline / Toast (Error)",
    context: "Board rejection reason missing (Board decision modal)",
    content: "Bắt buộc phải nhập lý do từ chối (tối thiểu 5 ký tự) để thông báo tới phụ huynh.",
  },
  MSG243: {
    code: "MSG243",
    messageType: "Toast (Error)",
    context: "Request not processed by the Board yet or already processed",
    content: "Yêu cầu chưa được Giáo vụ thẩm định hoặc đã được xử lý trước đó.",
  },
  MSG244: {
    code: "MSG244",
    messageType: "Confirmation Dialog",
    context: "Confirm class transfer execution",
    content: "Xác nhận thực thi chuyển lớp cho học sinh {họ tên} sang lớp {tên lớp}? Hệ thống sẽ tự động gán lớp mới và hoàn tất hồ sơ.",
  },
  MSG245: {
    code: "MSG245",
    messageType: "Confirmation Dialog",
    context: "Confirm early class transfer before the effective date",
    content: "LƯU Ý NGÀY HIỆU LỰC: Đơn này có ngày hiệu lực mong muốn là ngày {ngày} (Chưa đến hạn). Bạn có chắc chắn muốn thực thi điều chuyển SỚM ngay hôm nay không?",
  },
  MSG246: {
    code: "MSG246",
    messageType: "Notification (In-app)",
    context: "Parent notified that the class transfer was executed",
    content: "Tiêu đề: Đã cập nhật chuyển lớp thành công / Nội dung: Học sinh {họ tên} đã được chuyển sang lớp {tên lớp} thành công. Vui lòng kiểm tra thời khóa biểu mới của con.",
  },
  MSG247: {
    code: "MSG247",
    messageType: "Toast (Success)",
    context: "Class transfer executed",
    content: "Đã áp dụng chuyển lớp thành công cho học sinh!",
  },
  MSG248: {
    code: "MSG248",
    messageType: "Toast (Error)",
    context: "Target class full at execution time",
    content: "Lớp {tên lớp} đã đủ sĩ số ({số hiện có}/{sĩ số tối đa}). Không thể thực thi chuyển lớp.",
  },
  MSG249: {
    code: "MSG249",
    messageType: "Toast (Error)",
    context: "Class transfer not yet approved by the Board",
    content: "Đơn chuyển lớp chưa được Ban Giám Hiệu phê duyệt.",
  },
  MSG250: {
    code: "MSG250",
    messageType: "Toast (Error)",
    context: "Class transfer already executed",
    content: "Đơn chuyển lớp này đã được thực thi trước đó.",
  },
  MSG251: {
    code: "MSG251",
    messageType: "Notification (In-app)",
    context: "Office staff notified of a document request",
    content: "Tiêu đề: Yêu cầu cấp giấy tờ / chứng nhận mới / Nội dung: Phụ huynh học sinh {họ tên} vừa nộp đơn xin cấp {loại giấy tờ} ({số lượng} bản).",
  },
  MSG252: {
    code: "MSG252",
    messageType: "Toast (Success)",
    context: "Document request submitted",
    content: "Đã gửi đơn xin cấp giấy tờ thành công!",
  },
  MSG253: {
    code: "MSG253",
    messageType: "Toast (Success)",
    context: "Other request submitted",
    content: "Đã gửi đơn thành công!",
  },
  MSG254: {
    code: "MSG254",
    messageType: "Notification (In-app)",
    context: "Office staff notified of another type of request",
    content: "Tiêu đề: Yêu cầu / Kiến nghị khác mới / Nội dung: Phụ huynh học sinh {họ tên} vừa nộp đơn mới: {tiêu đề đơn}.",
  },
  MSG255: {
    code: "MSG255",
    messageType: "Inline / Toast (Error)",
    context: "Document request: student, type or purpose missing",
    content: "Vui lòng chọn học sinh, loại giấy tờ và mục đích xin cấp.",
  },
  MSG256: {
    code: "MSG256",
    messageType: "Inline / Toast (Error)",
    context: "Document purpose too short",
    content: "Vui lòng nhập mục đích xin cấp giấy tờ (tối thiểu 5 ký tự).",
  },
  MSG257: {
    code: "MSG257",
    messageType: "Inline / Toast (Error)",
    context: "Document purpose length invalid",
    content: "Mục đích xin cấp giấy tờ phải có độ dài từ 5 đến 1000 ký tự.",
  },
  MSG258: {
    code: "MSG258",
    messageType: "Inline / Toast (Error)",
    context: "Number of copies out of range",
    content: "Số lượng bản sao phải từ 1 đến 10 bản (không chấp nhận số âm hoặc vượt quá 10 bản).",
  },
  MSG259: {
    code: "MSG259",
    messageType: "Inline / Toast (Error)",
    context: "Document type invalid",
    content: "Loại giấy tờ không hợp lệ (tối đa 150 ký tự).",
  },
  MSG260: {
    code: "MSG260",
    messageType: "Toast (Error)",
    context: "Same document request already in progress",
    content: "Học sinh hiện đang có đơn xin cấp '{loại giấy tờ}' đang trong quá trình xử lý. Quý phụ huynh vui lòng chờ kết quả đơn trước đó.",
  },
  MSG261: {
    code: "MSG261",
    messageType: "Inline / Toast (Error)",
    context: "Document file required before submitting to the Board",
    content: "Vui lòng tải lên tệp văn bản (PDF hoặc Ảnh) để Ban Giám Hiệu xem xét và ký số.",
  },
  MSG262: {
    code: "MSG262",
    messageType: "Inline / Toast (Error)",
    context: "Staff note required for document endorsement",
    content: "Vui lòng nhập ghi chú / ý kiến thẩm định của Giáo vụ (tối thiểu 5 ký tự).",
  },
  MSG263: {
    code: "MSG263",
    messageType: "Toast (Success)",
    context: "Document and attachment submitted to the School Board",
    content: "Đã gửi hồ sơ và tệp đính kèm lên Ban Giám Hiệu phê duyệt!",
  },
  MSG264: {
    code: "MSG264",
    messageType: "Notification (In-app)",
    context: "School Board notified of a document or other request awaiting approval",
    content: "Tiêu đề: Hồ sơ xin cấp giấy tờ chờ phê duyệt / Nội dung: Giáo vụ đã thẩm định và trình hồ sơ '{loại giấy tờ}' cho học sinh {họ tên} (Đơn {mã đơn}).",
  },
  MSG265: {
    code: "MSG265",
    messageType: "Toast (Success)",
    context: "Amendment request sent to the parent",
    content: "Đã gửi yêu cầu bổ sung thông tin tới phụ huynh!",
  },
  MSG266: {
    code: "MSG266",
    messageType: "Toast (Error)",
    context: "Document request awaiting parent amendment (modal)",
    content: "Hồ sơ đang chờ phụ huynh bổ sung. Chưa thể trình Ban Giám Hiệu.",
  },
  MSG267: {
    code: "MSG267",
    messageType: "Notification (In-app)",
    context: "Parent notified that a document was issued by office staff",
    content: "Tiêu đề: Giấy xác nhận đã được phát hành / Nội dung: Văn bản {loại giấy tờ} cho học sinh {họ tên} đã được Giáo vụ xử lý và phát hành chính thức (Số: {số văn bản}).",
  },
  MSG268: {
    code: "MSG268",
    messageType: "Toast (Success)",
    context: "Document issued directly by office staff",
    content: "Đã phát hành văn bản trực tiếp thành công!",
  },
  MSG269: {
    code: "MSG269",
    messageType: "Toast (Success)",
    context: "Official document downloaded",
    content: "Đã tải văn bản chính thức thành công!",
  },
  MSG270: {
    code: "MSG270",
    messageType: "Toast (Success)",
    context: "Request answered and completed",
    content: "Đã phản hồi & hoàn tất đơn thành công!",
  },
  MSG271: {
    code: "MSG271",
    messageType: "Notification (In-app)",
    context: "Parent notified that another request was resolved",
    content: "Tiêu đề: Đơn đề xuất / kiến nghị đã được giải quyết / Nội dung: Đơn \"{loại giấy tờ}\" cho học sinh {họ tên} đã được Giáo vụ xử lý và giải quyết (Mã: {số văn bản}).",
  },
  MSG272: {
    code: "MSG272",
    messageType: "Toast (Error)",
    context: "Document type reserved for the School Board",
    content: "Văn bản loại '{loại giấy tờ}' thuộc thẩm quyền quyết định của Ban Giám Hiệu (chính sách tài chính / chuyên môn khảo thí / chuyển trường). Giáo vụ vui lòng chọn tab 'Trình Ban Giám Hiệu xem xét'.",
  },
  MSG273: {
    code: "MSG273",
    messageType: "Toast (Error)",
    context: "Direct issue blocked for Board-authority document (UI)",
    content: "Loại văn bản này thuộc thẩm quyền của Ban Giám Hiệu. Giáo vụ không thể phát hành trực tiếp.",
  },
  MSG274: {
    code: "MSG274",
    messageType: "Inline / Toast (Error)",
    context: "Issue date in the future",
    content: "Ngày cấp / phản hồi văn bản không được là ngày trong tương lai.",
  },
  MSG275: {
    code: "MSG275",
    messageType: "Inline / Toast (Error)",
    context: "Issue date before the submission date",
    content: "Ngày cấp / phản hồi văn bản không thể trước ngày phụ huynh nộp đơn.",
  },
  MSG276: {
    code: "MSG276",
    messageType: "Inline / Toast (Error)",
    context: "Stamped document file required for direct issue",
    content: "Vui lòng tải lên tệp văn bản đã xác nhận/đóng dấu (PDF hoặc Ảnh) để phát hành cho Phụ huynh.",
  },
  MSG277: {
    code: "MSG277",
    messageType: "Toast (Error)",
    context: "Administrative request not found",
    content: "Không tìm thấy yêu cầu.",
  },
  MSG278: {
    code: "MSG278",
    messageType: "Confirmation Dialog",
    context: "Confirm cancelling an administrative request",
    content: "Bạn có chắc chắn muốn hủy đơn \"{mã đơn}\" không?",
  },
  MSG279: {
    code: "MSG279",
    messageType: "Notification (In-app)",
    context: "Office staff notified that the parent cancelled a request",
    content: "Tiêu đề: Phụ huynh đã hủy đơn / Nội dung: Phụ huynh đã hủy đơn {mã đơn} của học sinh {họ tên}.",
  },
  MSG280: {
    code: "MSG280",
    messageType: "Toast (Success)",
    context: "Request cancelled by the parent",
    content: "Đã hủy đơn thành công!",
  },
  MSG281: {
    code: "MSG281",
    messageType: "Toast (Error)",
    context: "Notification not found",
    content: "Không tìm thấy thông báo.",
  },
  MSG282: {
    code: "MSG282",
    messageType: "Empty-state message",
    context: "No open class in the grade",
    content: "Chưa có lớp nào mở trong khối này.",
  },
  MSG283: {
    code: "MSG283",
    messageType: "Inline / Toast (Error)",
    context: "Matrix view limited to 31 days",
    content: "Chế độ ma trận theo ngày hỗ trợ tối đa 31 ngày. Vui lòng thu hẹp khoảng thời gian.",
  },
  MSG284: {
    code: "MSG284",
    messageType: "Empty-state message",
    context: "No request matches the filter",
    content: "Không tìm thấy hồ sơ nào phù hợp",
  },
  MSG285: {
    code: "MSG285",
    messageType: "Toast (Error)",
    context: "Lunch configuration partially saved",
    content: "Đã lưu {số ngày thành công}/{tổng số ngày} ngày. {lỗi đầu tiên}",
  },
  MSG286: {
    code: "MSG286",
    messageType: "Toast (Error)",
    context: "Admin password reset does not meet password policy",
    content: "Mật khẩu mới chưa đáp ứng yêu cầu bảo mật (tối thiểu 8 ký tự, gồm hoa, thường, số, ký tự đặc biệt).",
  },
  // MSG287 is retired: Office Staff create Parent accounts directly, with no account request or approval (OVR-25). The id is not reused.
  // MSG288 is retired: Office Staff create Parent accounts directly, with no account request or approval (OVR-25). The id is not reused.
  // MSG289 is retired: Office Staff create Parent accounts directly, with no account request or approval (OVR-25). The id is not reused.
  // MSG290 is retired: Office Staff create Parent accounts directly, with no account request or approval (OVR-25). The id is not reused.
  MSG291: {
    code: "MSG291",
    messageType: "Toast (Error)",
    context: "Account could not be created for a row",
    content: "Không tạo được tài khoản (có thể email vừa được dùng cho tài khoản khác).",
  },
  MSG292: {
    code: "MSG292",
    messageType: "Toast (Error)",
    context: "Activation email could not be sent for a row",
    content: "Không gửi được email kích hoạt; Giáo vụ có thể gửi lại liên kết.",
  },
  MSG293: {
    code: "MSG293",
    messageType: "Notification (In-app)",
    context: "Parents notified of a new class post",
    content: "Tiêu đề: Thông báo mới từ lớp {tên lớp} / Nội dung: GVCN vừa đăng bài: \"{tiêu đề bài viết}\"",
  },
  MSG294: {
    code: "MSG294",
    messageType: "Toast (Success)",
    context: "Class post updated",
    content: "Cập nhật bài viết thành công.",
  },
  MSG295: {
    code: "MSG295",
    messageType: "Toast (Success)",
    context: "Post pin status updated",
    content: "Đã cập nhật trạng thái ghim.",
  },
  MSG296: {
    code: "MSG296",
    messageType: "Toast (Success)",
    context: "Comments enabled for a post",
    content: "Đã mở bình luận cho bài viết.",
  },
  MSG297: {
    code: "MSG297",
    messageType: "Toast (Success)",
    context: "Comments disabled for a post (by teacher)",
    content: "Đã khóa bình luận cho bài viết.",
  },
  MSG298: {
    code: "MSG298",
    messageType: "Toast (Success)",
    context: "Comment deleted",
    content: "Đã xóa bình luận.",
  },
  MSG299: {
    code: "MSG299",
    messageType: "Confirmation Dialog",
    context: "Confirm deleting a class post",
    content: "Bạn có chắc chắn muốn xóa bài viết này?",
  },
  MSG300: {
    code: "MSG300",
    messageType: "Toast (Success)",
    context: "Class post deleted",
    content: "Đã xóa bài viết.",
  },
  MSG301: {
    code: "MSG301",
    messageType: "Inline / Toast (Error)",
    context: "Post title or content blank",
    content: "Tiêu đề và nội dung bài viết không được để trống.",
  },
  MSG302: {
    code: "MSG302",
    messageType: "Inline / Toast (Error)",
    context: "Post title length invalid",
    content: "Tiêu đề bài viết phải từ 5 đến 200 ký tự.",
  },
  MSG303: {
    code: "MSG303",
    messageType: "Inline / Toast (Error)",
    context: "Post content length invalid",
    content: "Nội dung bài viết phải từ 10 đến 5000 ký tự.",
  },
  MSG304: {
    code: "MSG304",
    messageType: "Inline / Toast (Error)",
    context: "Post link invalid or unsafe",
    content: "Liên kết đính kèm không hợp lệ hoặc không an toàn.",
  },
  MSG305: {
    code: "MSG305",
    messageType: "Notification (In-app)",
    context: "Teacher/parent notified of a new comment",
    content: "Tiêu đề: Bình luận mới từ {vai trò} / Nội dung: {họ tên} vừa bình luận bài \"{tiêu đề bài viết}\": \"{nội dung bình luận}\"",
  },
  MSG306: {
    code: "MSG306",
    messageType: "Toast (Success)",
    context: "Comment posted",
    content: "Đã gửi bình luận",
  },
  MSG307: {
    code: "MSG307",
    messageType: "Inline / Toast (Error)",
    context: "Comment empty",
    content: "Vui lòng nhập nội dung bình luận.",
  },
  MSG308: {
    code: "MSG308",
    messageType: "Inline / Toast (Error)",
    context: "Comment too long",
    content: "Bình luận không được vượt quá 1000 ký tự.",
  },
  MSG309: {
    code: "MSG309",
    messageType: "Notification (In-app)",
    context: "Parent notified of a new weekly evaluation",
    content: "Tiêu đề: Phiếu nhận xét tuần {tuần} của em {họ tên} / Nội dung: GVCN đã gửi nhận xét nề nếp tuần {tuần}. Vui lòng xem và ký xác nhận.",
  },
  MSG310: {
    code: "MSG310",
    messageType: "Notification (In-app)",
    context: "Parent notified that the evaluation was updated",
    content: "Tiêu đề: Cập nhật phiếu nhận xét tuần {tuần} của em {họ tên} / Nội dung: GVCN đã cập nhật nhận xét nề nếp tuần {tuần}. Vui lòng xem lại và ký xác nhận.",
  },
  MSG311: {
    code: "MSG311",
    messageType: "Inline / Toast (Error)",
    context: "Conduct rating not selected",
    content: "Vui lòng chọn xếp loại nề nếp.",
  },
  MSG312: {
    code: "MSG312",
    messageType: "Inline / Toast (Error)",
    context: "Conduct rating invalid",
    content: "Xếp loại nề nếp không hợp lệ (chỉ chấp nhận Excellent, Good, NeedsAttention).",
  },
  MSG313: {
    code: "MSG313",
    messageType: "Inline / Toast (Error)",
    context: "Teacher comment length invalid",
    content: "Lời nhận xét của giáo viên phải từ 10 đến 1500 ký tự.",
  },
  MSG314: {
    code: "MSG314",
    messageType: "Inline / Toast (Error)",
    context: "Private note too long",
    content: "Dặn dò riêng tối đa 500 ký tự.",
  },
  MSG315: {
    code: "MSG315",
    messageType: "Inline / Toast (Error)",
    context: "Evaluation week outside the school year",
    content: "Tuần học phải nằm trong phạm vi năm học (từ tuần 1 đến tuần {số tuần}).",
  },
  MSG316: {
    code: "MSG316",
    messageType: "Inline / Toast (Error)",
    context: "Evaluation for a future week",
    content: "Không thể nhận xét cho tuần tương lai (hiện tại là tuần {tuần hiện tại}).",
  },
  MSG317: {
    code: "MSG317",
    messageType: "Notification (In-app)",
    context: "Teacher notified that the parent acknowledged an evaluation",
    content: "Tiêu đề: Phụ huynh đã ký nhận phiếu nhận xét / Nội dung: Phụ huynh em {họ tên} đã xác nhận phiếu tuần {tuần}. Phản hồi: \"{nội dung phản hồi}\"",
  },
  MSG318: {
    code: "MSG318",
    messageType: "Toast (Success)",
    context: "Evaluation acknowledged by parent",
    content: "Đã xác nhận phiếu nhận xét thành công.",
  },
  MSG319: {
    code: "MSG319",
    messageType: "Toast (Success)",
    context: "Contact note marked superseded",
    content: "Đã đánh dấu ghi chú liên hệ không còn hiệu lực.",
  },
  MSG324: {
    code: "MSG324",
    messageType: "Inline (Warning)",
    context: "Student younger than the standard age of the grade (BR-79)",
    content: `Học sinh nhỏ hơn độ tuổi chuẩn của Khối ${MSG324_PLACEHOLDER_GRADE} ${MSG324_PLACEHOLDER_YEARS} tuổi; chỉ có thể do học vượt lớp theo quyết định của Hiệu trưởng.`,
  },
  // Placeholders (ASCII keys, AGENTS.md): {count} = SRS {số lượng}
  MSG325: {
    code: "MSG325",
    messageType: "Confirmation Dialog",
    context: "Confirm creating Parent accounts",
    content: `Tạo ${MSG325_PLACEHOLDER_COUNT} tài khoản phụ huynh? Hãy đối chiếu email của từng người giám hộ với phiếu nhập học trước khi xác nhận.`,
  },
  // Placeholders (ASCII keys, AGENTS.md): {studentCode} = SRS {mã học sinh}; {studentName} = SRS {họ tên}
  MSG326: {
    code: "MSG326",
    messageType: "Confirmation Dialog",
    context: "Confirm deleting a student created by mistake (BR-81)",
    content: `Xóa hồ sơ học sinh ${MSG326_PLACEHOLDER_STUDENT_CODE} – ${MSG326_PLACEHOLDER_STUDENT_NAME}? Chỉ dùng cho hồ sơ tạo nhầm; thao tác này không thể hoàn tác.`,
  },
  // Placeholders (ASCII keys, AGENTS.md): {studentCode} = SRS {mã học sinh}
  MSG327: {
    code: "MSG327",
    messageType: "Toast (Success)",
    context: "Student deleted",
    content: `Đã xóa hồ sơ học sinh ${MSG327_PLACEHOLDER_STUDENT_CODE}.`,
  },
  // Placeholders (ASCII keys, AGENTS.md): {studentCode} = SRS {mã học sinh}; {history} = SRS {dữ liệu}
  MSG328: {
    code: "MSG328",
    messageType: "Toast (Error)",
    context: "Student has history and cannot be deleted (BR-81)",
    content: `Không thể xóa học sinh ${MSG328_PLACEHOLDER_STUDENT_CODE} vì đã có dữ liệu liên quan (${MSG328_PLACEHOLDER_HISTORY}). Hãy chuyển học sinh sang trạng thái ngừng theo học.`,
  },
  MSG332: {
    code: "MSG332",
    messageType: "Toast (Error)",
    context: "Too many failed sign-ins (BR-82)",
    content: "Bạn đã đăng nhập sai quá nhiều lần. Vui lòng thử lại sau ít phút.",
  },
  // Placeholders (ASCII keys, AGENTS.md): {guardianName} = SRS {họ tên}
  MSG338: {
    code: "MSG338",
    messageType: "Inline (Warning)",
    context: "Staff email used by a guardian record (UC-54 A6, BR-68)",
    content: `Email này đang là email của người giám hộ ${MSG338_PLACEHOLDER_GUARDIAN_NAME}; người này sẽ không nhận được tài khoản phụ huynh với email này.`,
  },
  MSG340: {
    code: "MSG340",
    messageType: "Email",
    context: "Notice to the old address after the school changed an account's email",
    content: "Tiêu đề: SAWP - Email đăng nhập đã được thay đổi<br>Nội dung: Xin chào {họ tên}, email đăng nhập của tài khoản SAWP của bạn đã được nhà trường thay đổi lúc {thời gian}. Từ nay bạn đăng nhập bằng email mới. Nếu bạn không yêu cầu thay đổi này, vui lòng liên hệ ngay với nhà trường.",
  },
  MSG341: {
    code: "MSG341",
    messageType: "Inline (Warning)",
    context: "Unlinking a guardian who has a Parent account (UC-11 A2)",
    // Placeholders: {guardianName} = SRS {họ tên người giám hộ}, {studentName} = SRS {họ tên học sinh}
    content: `Người giám hộ ${MSG341_PLACEHOLDER_GUARDIAN_NAME} có tài khoản phụ huynh. Sau khi gỡ liên kết, tài khoản này sẽ không còn xem được thông tin của học sinh ${MSG341_PLACEHOLDER_STUDENT_NAME}.`,
  },
  MSG342: {
    code: "MSG342",
    messageType: "Inline / Toast (Error)",
    context: "Staff code format invalid (BR-83)",
    content: "Mã nhân viên phải bắt đầu bằng chữ cái in hoa, chỉ gồm chữ cái in hoa không dấu, chữ số, dấu gạch ngang (-) và gạch dưới (_), từ 3 đến 30 ký tự.",
  },
  MSG343: {
    code: "MSG343",
    messageType: "Inline / Toast (Error)",
    context: "Teacher account without a staff code (BR-83)",
    content: "Tài khoản Giáo viên cần có mã nhân viên.",
  },
} as const;

export type SystemMessageCode = keyof typeof SYSTEM_MESSAGES;

export const getSystemMessage = (code: string): SystemMessage | undefined => {
  return (SYSTEM_MESSAGES as Record<string, SystemMessage>)[code];
};
