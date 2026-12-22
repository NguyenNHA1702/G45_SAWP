import { useState, useEffect, useMemo } from 'react';
import { DateInput, type DateTextState } from '../common/DateInput';
import { ArrowRight, CheckCircle2, FileText, RotateCcw, Send, Users, XCircle } from 'lucide-react';
import toast from 'react-hot-toast';
import { GeometricModal } from '../common/GeometricModal';
import { AttachmentViewer } from '../common/AttachmentViewer';
import { DirectFileUploader } from '../common/DirectFileUploader';
import { administrativeRequestApi } from '../../services/implementations/administrativeRequestApi';
import { classApi } from '../../services/implementations/classApi';
import {
  formatDDMMYYYY,
  formatDDMMYYYYHHMM,
  getTransferEffectiveDateBounds,
  todayIso as getTodayIso,
  validateTransferEffectiveDateInput,
} from '../../utils/date';
import type { AdministrativeRequestSummary } from '../../types/request.types';
import type { SchoolYearDto } from '../../types/class.types';

interface BoardDecisionModalProps {
  open: boolean;
  onClose: () => void;
  request: AdministrativeRequestSummary | null;
  activeSchoolYear?: SchoolYearDto | null;
  onSuccess: () => void;
}

export function BoardDecisionModal({
  open,
  onClose,
  request,
  activeSchoolYear,
  onSuccess,
}: BoardDecisionModalProps) {
  const [decision, setDecision] = useState<'approve' | 'return_to_staff' | 'reject'>('approve');
  const [notes, setNotes] = useState('');
  const [signedDocumentUrl, setSignedDocumentUrl] = useState('');
  const [officialEffectiveDate, setOfficialEffectiveDate] = useState<string>('');
  const [dateTextState, setDateTextState] = useState<DateTextState>('valid');
  const [fallbackSchoolYear, setFallbackSchoolYear] = useState<SchoolYearDto | null>(null);
  const [initialEffectiveDate, setInitialEffectiveDate] = useState<string>('');
  const [submitting, setSubmitting] = useState(false);
  const [notesError, setNotesError] = useState<string | null>(null);

  const todayIso = getTodayIso();
  const effectiveSchoolYear = activeSchoolYear ?? fallbackSchoolYear;
  const transferDateBounds = useMemo(
    () => getTransferEffectiveDateBounds(todayIso, effectiveSchoolYear),
    [todayIso, effectiveSchoolYear]
  );

  useEffect(() => {
    if (!open || activeSchoolYear !== undefined) return;
    let cancelled = false;
    classApi
      .getActiveSchoolYear()
      .then((res) => {
        if (!cancelled && res.success && res.data) {
          setFallbackSchoolYear(res.data);
        }
      })
      .catch(() => {
        // Keep today-based bounds when active school year is unavailable
      });
    return () => {
      cancelled = true;
    };
  }, [open, activeSchoolYear]);

  useEffect(() => {
    if (open && request) {
      setDecision('approve');
      setNotes('');
      setSignedDocumentUrl('');
      const rawEff = request.classTransfer?.effectiveDate ? request.classTransfer.effectiveDate.slice(0, 10) : '';
      const effInBounds = Boolean(
        rawEff &&
          !transferDateBounds.isSchoolYearEnded &&
          rawEff >= transferDateBounds.minDate &&
          (!transferDateBounds.maxDate || rawEff <= transferDateBounds.maxDate)
      );
      const initEff = effInBounds ? rawEff : transferDateBounds.defaultDate;
      setOfficialEffectiveDate(initEff);
      setDateTextState(initEff ? 'valid' : 'empty');
      setInitialEffectiveDate(initEff);
      setNotesError(null);
    }
  }, [open, request, transferDateBounds]);

  if (!request) return null;

  const isTransfer = request.requestType === 'ClassTransfer';
  const isOther = request.requestType === 'Other';
  const transfer = request.classTransfer;
  const doc = request.documentRequest;
  const isReturnedByBoard = request.status === 'ReturnedToStaff' || request.status === 'NeedMoreInfo';
  const isAlreadyProcessed =
    request.status === 'Approved' ||
    request.status === 'Rejected' ||
    request.status === 'Completed' ||
    isReturnedByBoard ||
    request.schoolBoardApprovedAt != null;

  const staffUploadedDocUrl =
    doc?.issuedDocumentUrl && !doc.issuedDocumentUrl.includes('/download-document')
      ? doc.issuedDocumentUrl
      : undefined;

  const handleSubmit = async (e: React.FormEvent) => {
    e.preventDefault();

    if (decision === 'reject' && (!notes.trim() || notes.trim().length < 5)) {
      const msg = 'Bắt buộc phải nhập lý do từ chối (tối thiểu 5 ký tự) để thông báo tới phụ huynh.';
      setNotesError(msg);
      toast.error(msg);
      return;
    }

    if (decision === 'return_to_staff' && (!notes.trim() || notes.trim().length < 5)) {
      const msg = 'Vui lòng nhập nội dung yêu cầu Giáo vụ chỉnh sửa / gửi lại (tối thiểu 5 ký tự).';
      setNotesError(msg);
      toast.error(msg);
      return;
    }
    setNotesError(null);

    if (decision === 'approve' && !isTransfer && !isOther && !signedDocumentUrl.trim()) {
      toast.error('Vui lòng tải lên tệp văn bản đã gắn chữ ký số / đóng dấu (PDF hoặc Ảnh) trước khi phê duyệt phát hành.');
      return;
    }

    if (decision === 'approve' && isTransfer) {
      const effectiveDateError = validateTransferEffectiveDateInput(
        officialEffectiveDate,
        dateTextState,
        todayIso,
        transferDateBounds,
        true,
        'Ngày có hiệu lực chuyển lớp'
      );
      if (effectiveDateError) {
        toast.error(effectiveDateError);
        return;
      }
    }

    try {
      setSubmitting(true);
      const isApproved = decision === 'approve';
      const returnToStaff = decision === 'return_to_staff';

      const res = await administrativeRequestApi.processBoardDecision(request.id, {
        isApproved,
        returnToStaff,
        decisionNotes: notes.trim() || undefined,
        signedDocumentUrl: isApproved && !isTransfer ? signedDocumentUrl.trim() || undefined : undefined,
        effectiveDate: isApproved && isTransfer ? officialEffectiveDate || undefined : undefined,
      });

      if (res.success) {
        if (returnToStaff) {
          toast.success('Đã trả hồ sơ về cho bộ phận Giáo vụ chỉnh sửa và trình lại!');
        } else if (isApproved) {
          toast.success(
            isTransfer
              ? 'Đã duyệt đơn chuyển lớp! Hồ sơ đã được chuyển tới Giáo vụ để thực thi phân lớp.'
              : isOther
                ? 'Đã phê duyệt đơn kiến nghị / yêu cầu khác!'
                : 'Đã phê duyệt và phát hành văn bản chính thức!'
          );
        } else {
          toast.success('Đã từ chối đơn yêu cầu và lưu vào nhật ký hệ thống.');
        }
        onSuccess();
        onClose();
      } else {
        toast.error(res.errors?.[0] || res.message || 'Không thể xử lý quyết định');
      }
    } catch (err: any) {
      const errorMsg =
        err?.response?.data?.errors?.[0] ||
        err?.response?.data?.message ||
        err?.message ||
        'Đã xảy ra lỗi khi gửi quyết định.';
      toast.error(errorMsg);
    } finally {
      setSubmitting(false);
    }
  };

  const hasUnsavedInput =
    !isAlreadyProcessed &&
    (notes.trim().length > 0 ||
      signedDocumentUrl.trim().length > 0 ||
      (isTransfer && decision === 'approve' && officialEffectiveDate !== initialEffectiveDate));

  return (
    <GeometricModal
      open={open}
      onClose={onClose}
      hasUnsavedInput={hasUnsavedInput}
      title={
        isTransfer
          ? 'Ban Giám Hiệu Xét Duyệt Chuyển Lớp'
          : isOther
            ? 'Ban Giám Hiệu Xét Duyệt Loại Đơn Khác'
            : 'Ban Giám Hiệu Phê Duyệt Cấp Văn Bản'
      }
      badgeText={request.requestNumber}
      badgeColor={isTransfer ? 'mint' : 'violet'}
      maxWidth="lg"
    >
      <div style={{ display: 'flex', flexDirection: 'column', gap: 18 }}>
        {/* Thông tin học sinh & Phụ huynh */}
        <div
          style={{
            backgroundColor: '#F8FAFC',
            border: 'var(--border-subtle)',
            borderRadius: 14,
            padding: 16,
            display: 'grid',
            gridTemplateColumns: 'repeat(auto-fit, minmax(min(100%, 260px), 1fr))',
            gap: 16,
          }}
        >
          <div>
            <div style={{ fontSize: 'var(--type-helper)', fontWeight: 800, color: 'var(--text-secondary)' }}>HỌC SINH ĐỀ NGHỊ:</div>
            <div style={{ fontSize: 'var(--type-body)', fontWeight: 800, color: 'var(--text-primary)', marginTop: 2 }}>
              {request.studentName} ({request.studentCode})
            </div>
            <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', marginTop: 4 }}>
              Lớp hiện tại: <strong>{request.currentClassName || 'Chưa xếp lớp'}</strong>
            </div>
            <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', marginTop: 2 }}>
              Phụ huynh nộp: <strong>{request.requesterName}</strong>
            </div>
          </div>

          <div>
            <div style={{ fontSize: 'var(--type-helper)', fontWeight: 800, color: 'var(--text-secondary)' }}>
              {isTransfer ? 'LỘ TRÌNH CHUYỂN LỚP:' : isOther ? 'TIÊU ĐỀ ĐƠN KHÁC:' : 'LOẠI VĂN BẢN ĐỀ NGHỊ:'}
            </div>

            {isTransfer && transfer && (
              <div>
                <div style={{ display: 'flex', alignItems: 'center', gap: 8, marginTop: 4 }}>
                  <span style={{ padding: '3px 8px', backgroundColor: '#E2E8F0', borderRadius: 6, fontWeight: 700, fontSize: 'var(--type-helper)' }}>
                    Lớp cũ: {transfer.fromClassName}
                  </span>
                  <ArrowRight size={16} color="#64748B" />
                  <span style={{ padding: '3px 8px', backgroundColor: '#D1FAE5', color: 'var(--text-success)', borderRadius: 6, fontWeight: 800, fontSize: 'var(--type-helper)', border: '1px solid #059669' }}>
                    Lớp mới: {transfer.toClassName}
                  </span>
                </div>
                <div style={{ marginTop: 6, display: 'inline-flex', alignItems: 'center', gap: 6, fontSize: 'var(--type-helper)', fontWeight: 700, color: 'var(--text-success)' }}>
                  <Users size={14} /> Sĩ số hiện tại: {transfer.targetClassCapacity ?? 0}/{transfer.targetClassMaxCapacity ?? 35} học sinh
                </div>
                {transfer.effectiveDate && (
                  <div style={{ marginTop: 6, fontSize: 'var(--type-helper)', color: 'var(--text-primary)' }}>
                    📅 <strong>Ngày Giáo vụ đề xuất hiệu lực:</strong>{' '}
                    <span style={{ padding: '2px 8px', backgroundColor: '#FEF3C7', color: 'var(--text-warning)', borderRadius: 6, fontWeight: 700 }}>
                      {formatDDMMYYYY(transfer.effectiveDate)}
                    </span>
                  </div>
                )}
              </div>
            )}

            {!isTransfer && doc && (
              <div>
                <div style={{ fontSize: 'var(--type-body)', fontWeight: 800, color: 'var(--text-link)', marginTop: 4 }}>
                  {doc.documentType}
                </div>
                <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-primary)', marginTop: 2 }}>
                  <strong>{isOther ? 'Nội dung:' : 'Mục đích:'}</strong> {doc.purpose}
                </div>
              </div>
            )}
          </div>

          {isTransfer && transfer?.transferReason && (
            <div
              style={{
                gridColumn: '1 / -1',
                borderTop: '1px dashed var(--color-border)',
                paddingTop: 12,
              }}
            >
              <div style={{ fontSize: 'var(--type-helper)', fontWeight: 800, color: 'var(--text-secondary)', marginBottom: 4 }}>
                LÝ DO PHỤ HUYNH TRÌNH BÀY:
              </div>
              <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-primary)', lineHeight: 1.5 }}>
                &quot;{transfer.transferReason}&quot;
              </div>
            </div>
          )}
        </div>

        {/* Ý kiến thẩm định của Giáo vụ + Tệp minh chứng Phụ huynh */}
        <div
          style={{
            backgroundColor: '#EFF6FF',
            border: '1.5px solid #93C5FD',
            borderRadius: 12,
            padding: 14,
          }}
        >
          <div style={{ fontSize: 'var(--type-helper)', fontWeight: 800, color: 'var(--text-link)', marginBottom: 4 }}>
            GHI CHÚ & Ý KIẾN THẨM ĐỊNH CỦA BỘ PHẬN GIÁO VỤ:
          </div>
          <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-link)', lineHeight: 1.5, fontStyle: 'italic' }}>
            &quot;{isTransfer ? transfer?.staffRecommendation || 'Hồ sơ đầy đủ, đủ điều kiện chuyển lớp.' : doc?.staffEndorsement || 'Hồ sơ xác thực hợp lệ.'}&quot;
          </div>
          <AttachmentViewer url={request.attachmentUrl} />
        </div>

        {/* Tệp PDF/Ảnh Giáo vụ tải lên để BGH tải về & ký số */}
        {!isTransfer && doc && (
          <div
            style={{
              backgroundColor: '#FFFFFF',
              border: 'var(--border-subtle)',
              borderRadius: 12,
              padding: 16,
            }}
          >
            <div style={{ fontSize: 'var(--type-helper)', fontWeight: 800, color: 'var(--text-primary)', marginBottom: 8, display: 'flex', alignItems: 'center', gap: 6 }}>
              <FileText size={15} color="#4F46E5" /> TỆP VĂN BẢN / TÀI LIỆU DO GIÁO VỤ GỬI LÊN (TẢI VỀ ĐỂ KÝ SỐ):
            </div>
            {staffUploadedDocUrl ? (
              <AttachmentViewer url={staffUploadedDocUrl} />
            ) : (
              <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', fontStyle: 'italic' }}>
                Giáo vụ chưa đính kèm tệp văn bản PDF/ảnh nào cho đơn này. Nếu cần Giáo vụ gửi bổ sung tệp văn bản, BGH có thể chọn &quot;Yêu cầu Giáo vụ trình lại&quot; bên dưới.
              </div>
            )}
          </div>
        )}

        {/* Quyết định / Chỉ đạo của BGH */}
        {isAlreadyProcessed ? (
          <div style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
            <div
              style={{
                backgroundColor:
                  request.status === 'Approved' || request.status === 'Completed'
                    ? '#ECFDF5'
                    : isReturnedByBoard
                      ? '#FFF7ED'
                      : '#FEF2F2',
                border: `1.5px solid ${
                  request.status === 'Approved' || request.status === 'Completed'
                    ? '#86EFAC'
                    : isReturnedByBoard
                      ? '#FDBA74'
                      : '#FCA5A5'
                }`,
                borderRadius: 12,
                padding: '14px 16px',
              }}
            >
              <div
                style={{
                  fontSize: 'var(--type-helper)',
                  fontWeight: 800,
                  color: request.status === 'Approved' || request.status === 'Completed'
                      ? 'var(--text-success)'
                      : isReturnedByBoard
                        ? 'var(--text-warning)'
                        : 'var(--text-error)',
                  marginBottom: 4,
                }}
              >
                {request.status === 'Approved' || request.status === 'Completed'
                  ? 'KẾT QUẢ: BAN GIÁM HIỆU ĐÃ PHÊ DUYỆT'
                  : isReturnedByBoard
                    ? 'TRẠNG THÁI: ĐÃ YÊU CẦU GIÁO VỤ CHỈNH SỬA & TRÌNH LẠI'
                    : 'KẾT QUẢ: BAN GIÁM HIỆU ĐÃ TỪ CHỐI'}
              </div>
              <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-primary)', fontWeight: 600, lineHeight: 1.5 }}>
                &quot;{request.schoolBoardNotes || request.reviewerNotes || 'Đã xử lý.'}&quot;
              </div>
              {request.schoolBoardApprovedAt && (
                <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', marginTop: 6 }}>
                  Thời gian phê duyệt: {formatDDMMYYYYHHMM(request.schoolBoardApprovedAt)}
                </div>
              )}
            </div>

            <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 10, marginTop: 6, flexWrap: 'wrap' }}>
              <button type="button" className="btn btn--outline" onClick={onClose}>
                Đóng
              </button>
            </div>
          </div>
        ) : (
          <form noValidate onSubmit={handleSubmit} style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
            <div>
              <div style={{ fontSize: 'var(--type-helper)', fontWeight: 800, color: 'var(--text-primary)', marginBottom: 8 }}>
                QUYẾT ĐỊNH CỦA BAN GIÁM HIỆU: <span style={{ color: 'var(--text-error)' }}>*</span>
              </div>

              <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(min(100%, 180px), 1fr))', gap: 10 }}>
                <label
                  style={{
                    display: 'flex',
                    alignItems: 'center',
                    gap: 8,
                    padding: '11px 14px',
                    borderRadius: 12,
                    border: decision === 'approve' ? '1.5px solid #16A34A' : 'var(--border-subtle)',
                    backgroundColor: decision === 'approve' ? '#F0FDF4' : '#FFFFFF',
                    boxShadow: decision === 'approve' ? 'var(--shadow-soft)' : 'none',
                    cursor: 'pointer',
                    fontWeight: 800,
                    fontSize: 'var(--type-helper)',
                    color: decision === 'approve' ? 'var(--text-success)' : 'var(--text-secondary)',
                  }}
                >
                  <input
                    type="radio"
                    name="decision"
                    checked={decision === 'approve'}
                    onChange={() => {
                      setDecision('approve');
                      setNotesError(null);
                    }}
                    style={{ width: 16, height: 16, accentColor: '#16A34A' }}
                  />
                  <CheckCircle2 size={18} color="#16A34A" />
                  PHÊ DUYỆT
                </label>

                {!isTransfer && (
                  <label
                    style={{
                      display: 'flex',
                      alignItems: 'center',
                      gap: 8,
                      padding: '11px 14px',
                      borderRadius: 12,
                      border: decision === 'return_to_staff' ? '1.5px solid #EA580C' : 'var(--border-subtle)',
                      backgroundColor: decision === 'return_to_staff' ? '#FFF7ED' : '#FFFFFF',
                      boxShadow: decision === 'return_to_staff' ? 'var(--shadow-soft)' : 'none',
                      cursor: 'pointer',
                      fontWeight: 800,
                      fontSize: 'var(--type-helper)',
                      color: decision === 'return_to_staff' ? 'var(--text-warning)' : 'var(--text-secondary)',
                    }}
                  >
                    <input
                      type="radio"
                      name="decision"
                      checked={decision === 'return_to_staff'}
                      onChange={() => {
                        setDecision('return_to_staff');
                        setNotesError(null);
                      }}
                      style={{ width: 16, height: 16, accentColor: '#EA580C' }}
                    />
                    <RotateCcw size={18} color="#EA580C" />
                    YÊU CẦU GIÁO VỤ TRÌNH LẠI
                  </label>
                )}

                <label
                  style={{
                    display: 'flex',
                    alignItems: 'center',
                    gap: 8,
                    padding: '11px 14px',
                    borderRadius: 12,
                    border: decision === 'reject' ? '1.5px solid #EF4444' : 'var(--border-subtle)',
                    backgroundColor: decision === 'reject' ? '#FEF2F2' : '#FFFFFF',
                    boxShadow: decision === 'reject' ? 'var(--shadow-soft)' : 'none',
                    cursor: 'pointer',
                    fontWeight: 800,
                    fontSize: 'var(--type-helper)',
                    color: decision === 'reject' ? 'var(--text-error)' : 'var(--text-secondary)',
                  }}
                >
                  <input
                    type="radio"
                    name="decision"
                    checked={decision === 'reject'}
                    onChange={() => {
                      setDecision('reject');
                      setNotesError(null);
                    }}
                    style={{ width: 16, height: 16, accentColor: '#EF4444' }}
                  />
                  <XCircle size={18} color="#EF4444" />
                  TỪ CHỐI
                </label>
              </div>
            </div>

            {decision === 'approve' && isTransfer && (
              <div>
                <label style={{ display: 'block', fontWeight: 700, fontSize: 'var(--type-helper)', marginBottom: 6 }}>
                  Ngày có hiệu lực chính thức: <span style={{ color: 'var(--text-error)' }}>*</span>
                </label>
                <DateInput
                  id="board-effective-date"
                  inputStyle={{ width: '100%', borderRadius: 10, padding: '10px 12px', fontSize: 'var(--type-helper)' }}
                  value={officialEffectiveDate}
                  onChange={(isoDate) => setOfficialEffectiveDate(isoDate)}
                  onTextStateChange={setDateTextState}
                  min={transferDateBounds.minDate}
                  max={transferDateBounds.maxDate}
                  required
                  showError
                />
                <div style={{ fontSize: 'var(--type-helper)', color: transferDateBounds.isSchoolYearEnded ? 'var(--text-error)' : 'var(--text-secondary)', marginTop: 4 }}>
                  {transferDateBounds.isSchoolYearEnded ? (
                    <>Năm học{transferDateBounds.schoolYearName ? ` ${transferDateBounds.schoolYearName}` : ''} đã kết thúc vào ngày {formatDDMMYYYY(transferDateBounds.schoolYearEndDate!)}. Không thể ấn định ngày hiệu lực mới.</>
                  ) : (
                    <>
                      {transfer?.effectiveDate
                        ? !transferDateBounds.isSchoolYearEnded &&
                          transfer.effectiveDate.slice(0, 10) >= transferDateBounds.minDate &&
                          (!transferDateBounds.maxDate || transfer.effectiveDate.slice(0, 10) <= transferDateBounds.maxDate)
                          ? `Mặc định theo ngày đề xuất của Giáo vụ (${formatDDMMYYYY(transfer.effectiveDate)}).`
                          : `Ngày đề xuất của Giáo vụ (${formatDDMMYYYY(transfer.effectiveDate)}) không hợp lệ hoặc nằm ngoài năm học nên mặc định chọn ${formatDDMMYYYY(initialEffectiveDate)}.`
                        : `Mặc định gợi ý (${formatDDMMYYYY(initialEffectiveDate)}).`}{' '}
                      Ban Giám Hiệu có thể điều chỉnh ngày bắt đầu có hiệu lực
                      {transferDateBounds.schoolYearStartDate && transferDateBounds.schoolYearEndDate
                        ? ` trong năm học hiện tại (${formatDDMMYYYY(transferDateBounds.schoolYearStartDate)} - ${formatDDMMYYYY(transferDateBounds.schoolYearEndDate)}).`
                        : ' (không được chọn ngày quá khứ).'}
                    </>
                  )}
                </div>
              </div>
            )}

            {decision === 'approve' && !isTransfer && (
              <DirectFileUploader
                value={signedDocumentUrl}
                onChange={setSignedDocumentUrl}
                label={
                  isOther
                    ? 'Tải lên tệp kết quả / văn bản phản hồi đã ký (Tùy chọn):'
                    : 'Tải lên bản văn bản đã gắn chữ ký số / đóng dấu để phát hành (* Bắt buộc):'
                }
                hint={
                  isOther
                    ? 'Tùy chọn đính kèm tệp PDF/Ảnh phản hồi nếu cần gửi phụ huynh.'
                    : 'Bắt buộc tải lên tệp văn bản chính thức đã ký số (PDF/Ảnh). Phụ huynh sẽ nhận đúng tệp này sau khi phê duyệt.'
                }
              />
            )}

            <div>
              <label style={{ display: 'block', fontWeight: 700, fontSize: 'var(--type-helper)', marginBottom: 6 }}>
                {decision === 'approve'
                  ? 'Ý kiến chỉ đạo / Ghi chú phê duyệt (tùy chọn):'
                  : decision === 'return_to_staff'
                    ? 'Nội dung yêu cầu Giáo vụ chỉnh sửa / gửi lại:'
                    : 'Lý do từ chối yêu cầu:'}{' '}
                {decision !== 'approve' && <span style={{ color: 'var(--text-error)' }}>*</span>}
              </label>
              <textarea
                data-dev-fill="Đồng ý theo đề xuất của phòng Giáo vụ"
                className="input"
                style={{ width: '100%', minHeight: 85, borderRadius: 10, padding: '10px 12px', borderColor: notesError ? 'var(--text-error)' : undefined }}
                value={notes}
                onChange={(e) => {
                  setNotes(e.target.value);
                  if (notesError) setNotesError(null);
                }}
                placeholder={
                  decision === 'approve'
                    ? 'Nhập ý kiến chỉ đạo hoặc lời nhắn kèm theo...'
                    : decision === 'return_to_staff'
                      ? 'Nêu rõ sai sót hoặc thông tin/tệp tin Giáo vụ cần chỉnh sửa lại trước khi trình lại BGH (tối thiểu 5 ký tự)...'
                      : 'Nêu rõ lý do từ chối để thông báo cho phụ huynh (tối thiểu 5 ký tự)...'
                }
                required={decision !== 'approve'}
              />
              {notesError && (
                <div role="alert" style={{ marginTop: 6, fontSize: 'var(--type-helper)', fontWeight: 600, color: 'var(--text-error)' }}>
                  {notesError}
                </div>
              )}
            </div>

            <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 10, marginTop: 6, flexWrap: 'wrap' }}>
              <button type="button" className="btn btn--outline" onClick={onClose} disabled={submitting}>
                Hủy
              </button>
              <button
                type="submit"
                className="btn btn--primary"
                disabled={submitting}
                style={{
                  backgroundColor:
                    decision === 'approve'
                      ? '#047857'
                      : decision === 'return_to_staff'
                        ? '#C2410C'
                        : '#B91C1C',
                  borderColor: '#1E293B',
                  display: 'inline-flex',
                  alignItems: 'center',
                  gap: 6,
                }}
              >
                <Send size={15} />
                {submitting
                  ? 'Đang xử lý...'
                  : decision === 'approve'
                    ? 'Xác nhận Phê duyệt'
                    : decision === 'return_to_staff'
                      ? 'Trả về Giáo vụ chỉnh sửa'
                      : 'Xác nhận Từ chối'}
              </button>
            </div>
          </form>
        )}
      </div>
    </GeometricModal>
  );
}
