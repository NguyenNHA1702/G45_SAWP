# Luồng Nghiệp Vụ Đơn Xin Nghỉ Học (Leave Request Flow)

Tài liệu mô tả đầy đủ vòng đời đơn xin nghỉ học trên hệ thống SAWP, bao gồm các tính năng bổ sung: **Chỉnh sửa đơn**, **Yêu cầu bổ sung thông tin**, **Thu hồi đơn đã duyệt** và **Lịch sử xử lý đơn**.

## 1. Vai trò tham gia
- **Phụ huynh (`Parent`)**: Tạo đơn, chỉnh sửa đơn đang chờ duyệt / yêu cầu bổ sung, hủy đơn chưa duyệt, thu hồi đơn đã duyệt trước giờ chốt, xem lịch sử xử lý.
- **Giáo viên chủ nhiệm (`Teacher`)**: Xem và xử lý đơn của lớp chủ nhiệm (phê duyệt/từ chối đơn ≤ 3 ngày học; xác nhận & chuyển Ban Giám Hiệu đơn > 3 ngày học; yêu cầu bổ sung thông tin).
- **Ban Giám Hiệu (`SchoolBoard`) / Quản trị (`Admin`)**: Xem toàn trường, phê duyệt/từ chối/yêu cầu bổ sung đơn chuyển cấp (> 3 ngày học) hoặc đơn cần can thiệp trực tiếp.

## 2. Trạng thái & Chuyển đổi trạng thái

```mermaid
stateDiagram-v2
    [*] --> Submitted: Phụ huynh gửi đơn
    Submitted --> NeedMoreInfo: GVCN / BGH yêu cầu bổ sung
    NeedMoreInfo --> Submitted: Phụ huynh cập nhật & gửi lại
    Submitted --> UnderReview: GVCN chuyển BGH (> 3 ngày học)
    UnderReview --> NeedMoreInfo: BGH yêu cầu bổ sung
    Submitted --> Approved: GVCN / BGH duyệt (≤ 3 ngày học)
    UnderReview --> Approved: BGH duyệt (> 3 ngày học)
    Submitted --> Rejected: GVCN / BGH từ chối
    UnderReview --> Rejected: BGH từ chối
    Submitted --> Cancelled: Phụ huynh hủy đơn ("Đã hủy")
    NeedMoreInfo --> Cancelled: Phụ huynh hủy đơn ("Đã hủy")
    Approved --> Cancelled: Phụ huynh thu hồi toàn phần ("Đã thu hồi", IsWithdrawn=true)
    Approved --> Approved: Phụ huynh thu hồi một phần ngày chưa qua giờ chốt
```

> **Phân biệt hủy và thu hồi**:
> - **Đã hủy** (`Status = Cancelled`, `IsWithdrawn = false`): Phụ huynh tự hủy khi đơn ở trạng thái `Submitted` hoặc `NeedMoreInfo`.
> - **Đã thu hồi** (`Status = Cancelled`, `IsWithdrawn = true`): Phụ huynh thu hồi đơn sau khi đã được phê duyệt (`Approved`) cho các ngày chưa qua giờ chốt.

## 3. Quy tắc kiểm tra dữ liệu đầu vào
- **Thời gian nghỉ**: `StartDate >= Today`, `EndDate >= StartDate`, tối đa `30` ngày lịch và tối đa `15` ngày học thực tế (tính qua `SchoolCalendarHelper.IsSchoolDay`, tôn trọng ngày lễ và ngày học bù). Không cho phép trùng đơn đang hoạt động (`Submitted`, `UnderReview`, `NeedMoreInfo`, `Approved`) cùng học sinh và trùng buổi.
- **Lý do xin nghỉ**: Bắt buộc từ **5 đến 500 ký tự**.
- **Lý do từ chối / yêu cầu bổ sung**: Bắt buộc từ **5 đến 500 ký tự**.
- **Tệp minh chứng**: Tối đa 5 tệp, mỗi tệp ≤ 10MB, chỉ chấp nhận `.pdf`, `.jpg`, `.jpeg`, `.png` (BR-50). Tải qua `/api/LeaveRequests/upload-attachment` và truy cập có kiểm tra quyền qua `/api/LeaveRequests/attachment-file`.

## 4. Các luồng mở rộng

### 4.1. Chỉnh sửa đơn & Yêu cầu bổ sung thông tin (`PUT /api/LeaveRequests/{id}`)
- Phụ huynh được chỉnh sửa đơn khi `Status` là `Submitted` hoặc `NeedMoreInfo`.
- Khi `Status == NeedMoreInfo`:
  - Phụ huynh phải có ít nhất một thay đổi thực tế trước khi gửi lại.
  - Nếu ghi chú yêu cầu bổ sung từ GVCN/BGH nhắc đến giấy khám/minh chứng/đính kèm thì bắt buộc phải có tệp đính kèm hợp lệ trước khi gửi lại.
- Sau khi cập nhật thành công, đơn quay về `Submitted` và gửi thông báo tới GVCN.

### 4.2. Thu hồi đơn đã duyệt (`POST /api/LeaveRequests/{id}/withdraw`)
- Chỉ áp dụng cho đơn `Approved` còn ít nhất 1 ngày học chưa qua giờ chốt:
  - Buổi sáng / Cả ngày: trước giờ chốt bếp (`LunchServiceDay.CutoffTime`, mặc định `08:15`) và ngày bếp chưa khóa (`!IsLocked`).
  - Buổi chiều: trước `AfternoonCutoffTime` (mặc định `13:00`).
- Hệ thống tự động:
  1. Xóa bản ghi `AttendanceRecord` trạng thái `ExcusedAbsence` sinh tự động từ đơn đó cho các ngày thu hồi.
  2. Khôi phục suất ăn bán trú (`LunchRegistration`) nếu suất ăn đã bị hủy do đơn nghỉ (`CancellationSource == Leave`).
  3. **Thu hồi toàn phần** (tất cả ngày học đều chưa qua giờ chốt): chuyển đơn sang `Cancelled` với cờ `IsWithdrawn = true` (`StatusName = "Đã thu hồi"`).
  4. **Thu hồi một phần** (một số ngày đầu đã qua giờ chốt): rút ngắn `EndDate` về ngày cuối cùng đã qua giờ chốt và ghi nhật ký các ngày đã thu hồi.
  5. Ghi `AuditLog` (`LEAVE_REQUEST_WITHDRAW`) và thông báo tới GVCN.

### 4.3. Attendance and lunch: a request takes effect when it is sent (OVR-74, 15/12/2026)

- **Lunch, when the Parent sends the request** (no waiting for a review): the meal of each school day of the request is
  cancelled for a morning or full-day leave when:
  - `KeepLunchService == false`;
  - the student has an active lunch registration;
  - that day's cutoff has not passed and the kitchen day is not locked.

  See `LeaveRequestService.SubmitLeaveRequestAsync`. [Vẫn giữ suất ăn bán trú] is offered only for a morning leave, and
  only when the student has lunch on the leave days. An afternoon leave keeps the lunch.
- **Attendance, a suggestion on the attendance sheet:** no `AttendanceRecord` is written before the Teacher saves the
  sheet (BR-26).
  - A waiting request (`Submitted`, `UnderReview`, `NeedMoreInfo`) or a rejected one is suggested as **Vắng không phép**.
  - An approved request is suggested as **Vắng có phép**.
  - The Teacher can still change it before saving, for example to Có mặt when the child came. No remark is filled in.
- **Approval:** the days become Vắng có phép.
  - The meals were already cancelled when the request was sent; approval cancels only those of a request sent before
    OVR-74.
  - A status the Teacher already saved (`Present`, `Late`) is not overwritten; the Teacher gets a conflict warning
    instead.
- **Rejection:** the days stay Vắng không phép, and the cancelled meals stay cancelled.
- **Cancelling a waiting request, or editing it:**
  - The meals the request cancelled come back for the days whose cutoff has not passed.
  - An edit then cancels the meals of the new days.
- **Attendance sheet (phone):**
  - In the remark's place, a student with a request shows a button "Phụ huynh xin nghỉ – Chưa xem xét" (or another state
    of the request). It opens the request on the same page.
  - [Xử lý đơn] opens the request's own page, `/teacher/leave-requests/:requestId`.
  - Statuses chosen but not saved are kept in the browser (per class, date and session). They are restored when the
    Teacher comes back to the page and removed when the sheet is saved.

### 4.4. Lịch sử xử lý (`StatusHistory`)
- Tổng hợp trực tiếp từ `AuditLogs` của `AdministrativeRequest` theo thứ tự thời gian, hiển thị chính xác vai trò người thao tác (`Ban Giám Hiệu` vs `GVCN` vs `Phụ huynh`), thời gian (`dd-MM-yyyy`) và ghi chú từng bước.
