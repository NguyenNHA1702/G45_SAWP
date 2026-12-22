import { useState, useEffect, useMemo } from 'react';
import { DateInput, type DateTextState } from '../common/DateInput';
import { AlertCircle, ArrowRight, CheckCircle2, Send, Users, XCircle } from 'lucide-react';
import toast from 'react-hot-toast';
import { GeometricModal } from '../common/GeometricModal';
import { AttachmentViewer } from '../common/AttachmentViewer';
import { administrativeRequestApi } from '../../services/implementations/administrativeRequestApi';
import { classApi } from '../../services/implementations/classApi';
import {
  formatDDMMYYYY,
  getNextMondayIso,
  getTransferEffectiveDateBounds,
  todayIso as getTodayIso,
  toLocalDateIso,
  validateTransferEffectiveDateInput,
} from '../../utils/date';
import type { AdministrativeRequestSummary } from '../../types/request.types';
import type { SchoolYearDto } from '../../types/class.types';

interface StaffReviewTransferModalProps {
  open: boolean;
  onClose: () => void;
  request: AdministrativeRequestSummary | null;
  activeSchoolYear?: SchoolYearDto | null;
  onSuccess: () => void;
}

export function StaffReviewTransferModal({
  open,
  onClose,
  request,
  activeSchoolYear,
  onSuccess,
}: StaffReviewTransferModalProps) {
  const [activeAction, setActiveAction] = useState<'endorse' | 'amendment' | 'reject'>('endorse');
  const [recommendation, setRecommendation] = useState('');
  const [proposedEffectiveDate, setProposedEffectiveDate] = useState<string>(getNextMondayIso());
  const [dateTextState, setDateTextState] = useState<DateTextState>('valid');
  const [fallbackSchoolYear, setFallbackSchoolYear] = useState<SchoolYearDto | null>(null);
  const [amendmentNotes, setAmendmentNotes] = useState('');
  const [rejectReason, setRejectReason] = useState('');
  const [submitting, setSubmitting] = useState(false);
  const [fieldError, setFieldError] = useState<string | null>(null);
  const [initialValues, setInitialValues] = useState({
    recommendation: '',
    effectiveDate: getNextMondayIso(),
    amendmentNotes: '',
  });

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
    if (open && request?.classTransfer) {
      const initRecommendation =
        request.classTransfer.staffRecommendation ||
        `Đã rà soát học bạ và sĩ số lớp ${request.classTransfer.toClassName}. Đề xuất Ban Giám Hiệu xem xét phê duyệt điều chuyển lớp cho học sinh.`;
      const parentEff = toLocalDateIso(request.classTransfer.effectiveDate);
      const isParentEffValid = Boolean(
        parentEff &&
          !transferDateBounds.isSchoolYearEnded &&
          parentEff >= transferDateBounds.minDate &&
          (!transferDateBounds.maxDate || parentEff <= transferDateBounds.maxDate)
      );
      const initEffectiveDate = isParentEffValid ? parentEff : transferDateBounds.defaultDate;
      const initAmendmentNotes = request.amendmentNotes || '';

      setRecommendation(initRecommendation);
      setProposedEffectiveDate(initEffectiveDate);
      setDateTextState(initEffectiveDate ? 'valid' : 'empty');
      setAmendmentNotes(initAmendmentNotes);
      setRejectReason('');
      setFieldError(null);
      setInitialValues({
        recommendation: initRecommendation,
        effectiveDate: initEffectiveDate,
        amendmentNotes: initAmendmentNotes,
      });

      if (request.requiresAmendment) {
        setActiveAction('amendment');
      } else {
        setActiveAction('endorse');
      }
    }
  }, [open, request, transferDateBounds]);

  if (!request || request.requestType !== 'ClassTransfer' || !request.classTransfer) {
    return null;
  }

  const isAwaitingParent = !!request.requiresAmendment;
  const isReturnedByBoard = request.status === 'ReturnedToStaff' || request.status === 'NeedMoreInfo';
  const isAlreadyUnderReview = request.status === 'UnderReview';
  const isClosed = request.status === 'Approved' || request.status === 'Rejected' || request.status === 'Completed';

  const transfer = request.classTransfer;
  const currentCap = transfer.targetClassCapacity ?? 0;
  const maxCap = transfer.targetClassMaxCapacity ?? 35;
  const isFull = currentCap >= maxCap;

  const handleEndorse = async (e: React.FormEvent) => {
    e.preventDefault();
    if (isAwaitingParent) {
      toast.error('Đơn đang chờ phụ huynh bổ sung hồ sơ. Chưa thể trình Ban Giám Hiệu.');
      return;
    }
    if (isAlreadyUnderReview) {
      toast.error('Đơn này đã được trình Ban Giám Hiệu xem xét.');
      return;
    }
    if (isClosed) {
      toast.error('Đơn này đã hoàn tất xử lý.');
      return;
    }
    if (!recommendation.trim() || recommendation.trim().length < 5) {
      const msg = 'Vui lòng nhập ý kiến đề xuất chuyên môn của giáo vụ (tối thiểu 5 ký tự).';
      setFieldError(msg);
      toast.error(msg);
      return;
    }
    const effectiveDateError = validateTransferEffectiveDateInput(
      proposedEffectiveDate,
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
    setFieldError(null);

    try {
      setSubmitting(true);
      const res = await administrativeRequestApi.endorseTransfer(request.id, {
        staffRecommendation: recommendation.trim(),
        effectiveDate: proposedEffectiveDate || undefined,
      });

      if (res.success) {
        toast.success('Đã gửi đề xuất chuyển lớp lên Ban Giám Hiệu phê duyệt!');
        onSuccess();
        onClose();
      } else {
        toast.error(res.errors?.[0] || res.message || 'Không thể gửi đề xuất');
      }
    } catch (err: any) {
      const errorMsg =
        err?.response?.data?.errors?.[0] ||
        err?.response?.data?.message ||
        err?.message ||
        'Đã xảy ra lỗi khi gửi đề xuất lên BGH.';
      toast.error(errorMsg);
    } finally {
      setSubmitting(false);
    }
  };

  const handleRequestAmendment = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!amendmentNotes.trim() || amendmentNotes.trim().length < 5) {
      const msg = 'Vui lòng nhập nội dung yêu cầu phụ huynh bổ sung (tối thiểu 5 ký tự).';
      setFieldError(msg);
      toast.error(msg);
      return;
    }
    setFieldError(null);

    try {
      setSubmitting(true);
      const res = await administrativeRequestApi.requestAmendment(request.id, {
        amendmentNotes: amendmentNotes.trim(),
      });

      if (res.success) {
        toast.success('Đã gửi yêu cầu bổ sung hồ sơ tới phụ huynh!');
        onSuccess();
        onClose();
      } else {
        toast.error(res.errors?.[0] || res.message || 'Không thể gửi yêu cầu');
      }
    } catch (err: any) {
      const errorMsg =
        err?.response?.data?.errors?.[0] ||
        err?.response?.data?.message ||
        err?.message ||
        'Đã xảy ra lỗi khi gửi yêu cầu bổ sung.';
      toast.error(errorMsg);
    } finally {
      setSubmitting(false);
    }
  };

  const handleReject = async (e: React.FormEvent) => {
    e.preventDefault();
    if (isClosed) {
      toast.error('Đơn này đã hoàn tất xử lý.');
      return;
    }
    if (!rejectReason.trim() || rejectReason.trim().length < 5) {
      const msg = 'Vui lòng nhập lý do từ chối đơn (tối thiểu 5 ký tự).';
      setFieldError(msg);
      toast.error(msg);
      return;
    }
    setFieldError(null);

    try {
      setSubmitting(true);
      const res = await administrativeRequestApi.staffReject(request.id, rejectReason.trim());

      if (res.success) {
        toast.success(res.message || 'Đã từ chối tiếp nhận đơn thành công!');
        onSuccess();
        onClose();
      } else {
        toast.error(res.errors?.[0] || res.message || 'Không thể từ chối đơn');
      }
    } catch (err: any) {
      const errorMsg =
        err?.response?.data?.errors?.[0] ||
        err?.response?.data?.message ||
        err?.message ||
        'Đã xảy ra lỗi khi từ chối tiếp nhận đơn.';
      toast.error(errorMsg);
    } finally {
      setSubmitting(false);
    }
  };

  const hasUnsavedInput =
    !isClosed &&
    !isAlreadyUnderReview &&
    (recommendation.trim() !== initialValues.recommendation.trim() ||
      proposedEffectiveDate !== initialValues.effectiveDate ||
      amendmentNotes.trim() !== initialValues.amendmentNotes.trim() ||
      rejectReason.trim().length > 0);

  return (
    <GeometricModal
      open={open}
      onClose={onClose}
      hasUnsavedInput={hasUnsavedInput}
      title="Thẩm định Đơn Xin Chuyển Lớp"
      badgeText={request.requestNumber}
      badgeColor="mint"
      maxWidth="full"
    >
      <div style={{ display: 'flex', flexDirection: 'column', gap: 18 }}>
        {/* Thông tin học sinh & Lộ trình chuyển */}
        <div
          style={{
            backgroundColor: '#F8FAFC',
            border: 'var(--border-subtle)',
            borderRadius: 14,
            padding: 16,
            display: 'grid',
            gridTemplateColumns: 'repeat(auto-fit, minmax(260px, 1fr))',
            gap: 16,
          }}
        >
          <div>
            <div style={{ fontSize: 'var(--type-helper)', fontWeight: 800, color: 'var(--text-secondary)' }}>HỌC SINH ĐỀ NGHỊ:</div>
            <div style={{ fontSize: 'var(--type-body)', fontWeight: 800, color: 'var(--text-primary)', marginTop: 2 }}>
              {request.studentName} ({request.studentCode})
            </div>
            <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', marginTop: 4 }}>
              Phụ huynh nộp: <strong>{request.requesterName}</strong>
            </div>
            <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', marginTop: 2 }}>
              Ngày nộp: {formatDDMMYYYY(request.submissionDate)}
            </div>
          </div>

          <div>
            <div style={{ fontSize: 'var(--type-helper)', fontWeight: 800, color: 'var(--text-secondary)' }}>LỘ TRÌNH ĐIỀU CHUYỂN:</div>
            <div style={{ display: 'flex', alignItems: 'center', gap: 10, marginTop: 4 }}>
              <span
                style={{
                  padding: '4px 10px',
                  backgroundColor: '#E2E8F0',
                  color: 'var(--text-primary)',
                  borderRadius: 8,
                  fontWeight: 700,
                  fontSize: 'var(--type-helper)',
                }}
              >
                Lớp cũ: {transfer.fromClassName}
              </span>
              <ArrowRight size={18} color="#64748B" />
              <span
                style={{
                  padding: '4px 10px',
                  backgroundColor: '#D1FAE5',
                  color: 'var(--text-success)',
                  borderRadius: 8,
                  fontWeight: 800,
                  fontSize: 'var(--type-helper)',
                  border: '1.5px solid #059669',
                }}
              >
                Lớp mới: {transfer.toClassName}
              </span>
            </div>

            {/* Widget kiểm tra sức chứa lớp đích */}
            <div
              style={{
                marginTop: 10,
                display: 'inline-flex',
                alignItems: 'center',
                gap: 8,
                padding: '4px 10px',
                borderRadius: 8,
                backgroundColor: isFull ? '#FEE2E2' : '#DCFCE7',
                border: isFull ? '1.5px solid #EF4444' : '1.5px solid #22C55E',
                fontSize: 'var(--type-helper)',
                fontWeight: 700,
                color: isFull ? 'var(--text-error)' : 'var(--text-success)',
              }}
            >
              <Users size={14} />
              Sĩ số lớp đích: {currentCap}/{maxCap} học sinh {isFull ? '(ĐÃ ĐỦ SĨ SỐ)' : `(Còn ${maxCap - currentCap} chỗ trống)`}
            </div>

            {transfer.effectiveDate && (
              <div style={{ marginTop: 8, fontSize: 'var(--type-helper)', color: 'var(--text-primary)' }}>
                📅 <strong>Thời điểm phụ huynh mong muốn:</strong>{' '}
                <span style={{ padding: '2px 8px', backgroundColor: '#FEF3C7', color: 'var(--text-warning)', borderRadius: 6, fontWeight: 700 }}>
                  {formatDDMMYYYY(transfer.effectiveDate)}
                </span>
              </div>
            )}
          </div>
        </div>

        {/* Lý do phụ huynh & Tệp đính kèm */}
        <div
          style={{
            backgroundColor: '#FFFFFF',
            border: 'var(--border-subtle)',
            borderRadius: 12,
            padding: 14,
          }}
        >
          <div style={{ fontSize: 'var(--type-helper)', fontWeight: 700, color: 'var(--text-primary)', marginBottom: 4 }}>
            Lý do phụ huynh trình bày:
          </div>
          <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-primary)', lineHeight: 1.5 }}>
            "{transfer.transferReason}"
          </div>
          <AttachmentViewer url={request.attachmentUrl} />
        </div>

        {/* Cảnh báo BGH yêu cầu Giáo vụ chỉnh sửa / trình lại */}
        {isReturnedByBoard && request.schoolBoardNotes && (
          <div
            style={{
              backgroundColor: '#FFF7ED',
              border: '1.5px solid #FDBA74',
              borderRadius: 12,
              padding: '12px 16px',
              display: 'flex',
              alignItems: 'flex-start',
              gap: 12,
            }}
          >
            <AlertCircle size={22} color="#EA580C" style={{ flexShrink: 0, marginTop: 2 }} />
            <div>
              <div style={{ fontWeight: 800, color: 'var(--text-warning)', fontSize: 'var(--type-helper)' }}>
                BAN GIÁM HIỆU YÊU CẦU GIÁO VỤ CHỈNH SỬA & TRÌNH LẠI
              </div>
              <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-warning)', marginTop: 4 }}>
                &quot;{request.schoolBoardNotes}&quot;
              </div>
            </div>
          </div>
        )}

        {/* Cảnh báo trạng thái bổ sung hồ sơ */}
        {isAwaitingParent && (
          <div
            style={{
              backgroundColor: '#FFFBEB',
              border: '1.5px solid #F59E0B',
              borderRadius: 12,
              padding: '12px 16px',
              display: 'flex',
              alignItems: 'center',
              gap: 12,
            }}
          >
            <AlertCircle size={22} color="#D97706" style={{ flexShrink: 0 }} />
            <div>
              <div style={{ fontWeight: 800, color: 'var(--text-warning)', fontSize: 'var(--type-helper)' }}>
                HỒ SƠ ĐANG CHỜ PHỤ HUYNH BỔ SUNG
              </div>
              <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-warning)', marginTop: 2 }}>
                Giáo vụ đã gửi yêu cầu bổ sung thông tin. Phụ huynh chưa nộp lại nên bạn <strong>không thể gửi lên Ban Giám Hiệu</strong> lúc này để tránh ghi đè quy trình.
              </div>
            </div>
          </div>
        )}

        {/* Segmented Buttons chọn hành động: Đề xuất BGH vs Yêu cầu bổ sung */}
        <div style={{ display: 'flex', gap: 10, borderBottom: '1.5px solid var(--color-border)', paddingBottom: 12, flexWrap: 'wrap' }}>
          <button
            type="button"
            disabled={isAwaitingParent || isAlreadyUnderReview || isClosed}
            onClick={() => {
              setActiveAction('endorse');
              setFieldError(null);
            }}
            title={isAwaitingParent ? 'Hồ sơ đang chờ phụ huynh bổ sung, chưa thể trình BGH' : undefined}
            style={{
              padding: '8px 16px',
              borderRadius: 10,
              fontWeight: 700,
              fontSize: 'var(--type-helper)',
              cursor: isAwaitingParent || isAlreadyUnderReview || isClosed ? 'not-allowed' : 'pointer',
              opacity: isAwaitingParent || isAlreadyUnderReview || isClosed ? 0.5 : 1,
              border: activeAction === 'endorse' ? '1.5px solid #059669' : '1.5px solid transparent',
              backgroundColor: activeAction === 'endorse' ? '#DCFCE7' : '#F1F5F9',
              color: activeAction === 'endorse' ? 'var(--text-success)' : 'var(--text-secondary)',
              boxShadow: activeAction === 'endorse' ? 'var(--shadow-soft)' : 'none',
              display: 'inline-flex',
              alignItems: 'center',
              gap: 6,
            }}
          >
            <CheckCircle2 size={16} /> Hồ sơ hợp lệ & Trình BGH duyệt
          </button>

          <button
            type="button"
            disabled={isAlreadyUnderReview || isClosed}
            onClick={() => {
              setActiveAction('amendment');
              setFieldError(null);
            }}
            style={{
              padding: '8px 16px',
              borderRadius: 10,
              fontWeight: 700,
              fontSize: 'var(--type-helper)',
              cursor: isAlreadyUnderReview || isClosed ? 'not-allowed' : 'pointer',
              opacity: isAlreadyUnderReview || isClosed ? 0.5 : 1,
              border: activeAction === 'amendment' ? '1.5px solid #D97706' : '1.5px solid transparent',
              backgroundColor: activeAction === 'amendment' ? '#FEF3C7' : '#F1F5F9',
              color: activeAction === 'amendment' ? 'var(--text-warning)' : 'var(--text-secondary)',
              boxShadow: activeAction === 'amendment' ? 'var(--shadow-soft)' : 'none',
              display: 'inline-flex',
              alignItems: 'center',
              gap: 6,
            }}
          >
            <AlertCircle size={16} /> {isAwaitingParent ? 'Xem / Cập nhật yêu cầu bổ sung' : 'Hồ sơ chưa đủ / Yêu cầu bổ sung'}
          </button>

          <button
            type="button"
            disabled={isAlreadyUnderReview || isClosed}
            onClick={() => {
              setActiveAction('reject');
              setFieldError(null);
            }}
            style={{
              padding: '8px 16px',
              borderRadius: 10,
              fontWeight: 700,
              fontSize: 'var(--type-helper)',
              cursor: isAlreadyUnderReview || isClosed ? 'not-allowed' : 'pointer',
              opacity: isAlreadyUnderReview || isClosed ? 0.5 : 1,
              border: activeAction === 'reject' ? '1.5px solid #DC2626' : '1.5px solid transparent',
              backgroundColor: activeAction === 'reject' ? '#FEE2E2' : '#F1F5F9',
              color: activeAction === 'reject' ? 'var(--text-error)' : 'var(--text-secondary)',
              boxShadow: activeAction === 'reject' ? 'var(--shadow-soft)' : 'none',
              display: 'inline-flex',
              alignItems: 'center',
              gap: 6,
            }}
          >
            <XCircle size={16} /> Từ chối tiếp nhận (Không hợp lệ)
          </button>
        </div>

        {/* Form hành động 1: Trình BGH */}
        {activeAction === 'endorse' && (
          <form noValidate onSubmit={handleEndorse} style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
            <div>
              <label style={{ display: 'block', fontWeight: 700, fontSize: 'var(--type-helper)', marginBottom: 6 }}>
                Ngày đề xuất chuyển lớp (có hiệu lực): <span style={{ color: 'var(--text-error)' }}>*</span>
              </label>
              <DateInput
                id="proposed-effective-date"
                inputStyle={{ width: '100%', borderRadius: 10, padding: '10px 12px', fontSize: 'var(--type-helper)' }}
                value={proposedEffectiveDate}
                onChange={(isoDate) => setProposedEffectiveDate(isoDate)}
                onTextStateChange={setDateTextState}
                min={transferDateBounds.minDate}
                max={transferDateBounds.maxDate}
                required
                showError
              />
              <div style={{ fontSize: 'var(--type-helper)', color: transferDateBounds.isSchoolYearEnded ? 'var(--text-error)' : 'var(--text-secondary)', marginTop: 4 }}>
                {transferDateBounds.isSchoolYearEnded ? (
                  <>Năm học{transferDateBounds.schoolYearName ? ` ${transferDateBounds.schoolYearName}` : ''} đã kết thúc vào ngày {formatDDMMYYYY(transferDateBounds.schoolYearEndDate!)}. Vui lòng kích hoạt năm học mới trước khi đặt ngày hiệu lực.</>
                ) : (
                  <>
                    Mặc định gợi ý là {transferDateBounds.defaultDate ? formatDDMMYYYY(transferDateBounds.defaultDate) : formatDDMMYYYY(getNextMondayIso())} để thuận tiện chốt suất ăn bán trú và bàn giao học bạ giữa 2 GVCN
                    {transferDateBounds.schoolYearStartDate && transferDateBounds.schoolYearEndDate
                      ? ` (phải nằm trong năm học hiện tại: ${formatDDMMYYYY(transferDateBounds.schoolYearStartDate)} - ${formatDDMMYYYY(transferDateBounds.schoolYearEndDate)}).`
                      : '.'}
                  </>
                )}
              </div>
            </div>

            <div>
              <label style={{ display: 'block', fontWeight: 700, fontSize: 'var(--type-helper)', marginBottom: 6 }}>
                Ý kiến thẩm định & Đề xuất chuyên môn gửi Ban Giám Hiệu: <span style={{ color: 'var(--text-error)' }}>*</span>
              </label>
              <textarea
                data-dev-fill="Học sinh học lực khá, lớp đích còn 2 chỗ; đề nghị Ban Giám hiệu đồng ý chuyển lớp từ thứ Hai tuần sau"
                className="input"
                style={{ width: '100%', minHeight: 90, borderRadius: 10, padding: '10px 12px', borderColor: fieldError ? 'var(--text-error)' : undefined }}
                value={recommendation}
                onChange={(e) => {
                  setRecommendation(e.target.value);
                  if (fieldError) setFieldError(null);
                }}
                placeholder="Nhập nhận xét về tình hình học tập, sĩ số lớp đích và đề xuất..."
                required
              />
              {fieldError && (
                <div role="alert" style={{ marginTop: 6, fontSize: 'var(--type-helper)', fontWeight: 600, color: 'var(--text-error)' }}>
                  {fieldError}
                </div>
              )}
            </div>

            <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 10, marginTop: 6 }}>
              <button
                type="button"
                className="btn btn--outline"
                onClick={onClose}
                disabled={submitting}
              >
                Đóng
              </button>
              <button
                type="submit"
                className="btn btn--primary"
                disabled={submitting || isFull}
                style={{
                  backgroundColor: isFull ? '#94A3B8' : '#059669',
                  borderColor: '#1E293B',
                  display: 'inline-flex',
                  alignItems: 'center',
                  gap: 6,
                }}
              >
                <Send size={16} /> {submitting ? 'Đang gửi...' : 'Gửi đề xuất lên Ban Giám Hiệu'}
              </button>
            </div>
          </form>
        )}

        {/* Form hành động 2: Yêu cầu bổ sung */}
        {activeAction === 'amendment' && (
          <form noValidate onSubmit={handleRequestAmendment} style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
            <div>
              <label style={{ display: 'block', fontWeight: 700, fontSize: 'var(--type-helper)', marginBottom: 6 }}>
                Nội dung yêu cầu phụ huynh bổ sung / giải trình thêm: <span style={{ color: 'var(--text-error)' }}>*</span>
              </label>
              <textarea
                className="input"
                style={{ width: '100%', minHeight: 90, borderRadius: 10, padding: '10px 12px', borderColor: fieldError ? 'var(--text-error)' : undefined }}
                value={amendmentNotes}
                onChange={(e) => {
                  setAmendmentNotes(e.target.value);
                  if (fieldError) setFieldError(null);
                }}
                placeholder="Ví dụ: Cần bổ sung giấy xác nhận thay đổi hộ khẩu/nơi ở mới, hoặc giải trình rõ hơn về điều kiện sức khỏe..."
                required
              />
              {fieldError && (
                <div role="alert" style={{ marginTop: 6, fontSize: 'var(--type-helper)', fontWeight: 600, color: 'var(--text-error)' }}>
                  {fieldError}
                </div>
              )}
            </div>

            <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 10, marginTop: 6 }}>
              <button
                type="button"
                className="btn btn--outline"
                onClick={onClose}
                disabled={submitting}
              >
                Đóng
              </button>
              <button
                type="submit"
                className="btn btn--primary"
                disabled={submitting}
                style={{
                  backgroundColor: '#D97706',
                  borderColor: '#1E293B',
                  display: 'inline-flex',
                  alignItems: 'center',
                  gap: 6,
                }}
              >
                <Send size={16} /> {submitting ? 'Đang gửi...' : 'Gửi thông báo yêu cầu bổ sung'}
              </button>
            </div>
          </form>
        )}

        {/* Form hành động 3: Từ chối tiếp nhận (Không hợp lệ) */}
        {activeAction === 'reject' && (
          <form noValidate onSubmit={handleReject} style={{ display: 'flex', flexDirection: 'column', gap: 14 }}>
            <div>
              <label style={{ display: 'block', fontWeight: 700, fontSize: 'var(--type-helper)', marginBottom: 6 }}>
                Lý do từ chối tiếp nhận đơn chuyển lớp: <span style={{ color: 'var(--text-error)' }}>*</span>
              </label>
              <textarea
                className="input"
                style={{ width: '100%', minHeight: 90, borderRadius: 10, padding: '10px 12px', borderColor: fieldError ? 'var(--text-error)' : undefined }}
                value={rejectReason}
                onChange={(e) => {
                  setRejectReason(e.target.value);
                  if (fieldError) setFieldError(null);
                }}
                placeholder="Ví dụ: Đơn trùng lặp với đơn trước đó, không đủ điều kiện chuyển lớp, học sinh đã rút hồ sơ..."
                required
              />
              {fieldError && (
                <div role="alert" style={{ marginTop: 6, fontSize: 'var(--type-helper)', fontWeight: 600, color: 'var(--text-error)' }}>
                  {fieldError}
                </div>
              )}
            </div>

            <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 10, marginTop: 6 }}>
              <button
                type="button"
                className="btn btn--outline"
                onClick={onClose}
                disabled={submitting}
              >
                Đóng
              </button>
              <button
                type="submit"
                className="btn btn--primary"
                disabled={submitting}
                style={{
                  backgroundColor: '#EF4444',
                  borderColor: '#1E293B',
                  display: 'inline-flex',
                  alignItems: 'center',
                  gap: 6,
                }}
              >
                <XCircle size={16} /> {submitting ? 'Đang xử lý...' : 'Xác nhận từ chối đơn'}
              </button>
            </div>
          </form>
        )}
      </div>
    </GeometricModal>
  );
}
