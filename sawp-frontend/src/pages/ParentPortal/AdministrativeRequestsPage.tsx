import { useState, useEffect, useCallback, useMemo } from 'react';
import { DateInput, type DateTextState } from '../../components/common/DateInput';
import { useConfirm } from '../../contexts/ConfirmContext';
import {
  AlertCircle,
  ArrowRight,
  CheckCircle2,
  Clock,
  Download,
  FileText,
  GraduationCap,
  History,
  Info,
  RefreshCw,
  Send,
  Trash2,
  XCircle,
} from 'lucide-react';
import toast from 'react-hot-toast';
import { useParentChild } from '../../contexts/ParentChildContext';
import { administrativeRequestApi } from '../../services/implementations/administrativeRequestApi';
import { classApi } from '../../services/implementations/classApi';
import { ResubmitModal } from '../../components/requests/ResubmitModal';
import { RequestHistoryModal } from '../../components/requests/RequestHistoryModal';
import { DirectFileUploader } from '../../components/common/DirectFileUploader';
import { AttachmentViewer } from '../../components/common/AttachmentViewer';
import { PaginationBar } from '../../components/common/PaginationBar';
import {
  formatDDMMYYYY,
  formatDDMMYYYYHHMM,
  getNextMondayIso,
  getTransferEffectiveDateBounds,
  todayIso,
  validateTransferEffectiveDateInput,
} from '../../utils/date';
import { containsUnsafeHtmlOrScript, normalizeWhitespace, validateFreeText } from '../../utils/textValidation';
import type { AdministrativeRequestSummary } from '../../types/request.types';
import type { ClassSummaryDto, SchoolYearDto } from '../../types/class.types';
import { CustomSelect } from '../../components/common/CustomSelect';

export default function AdministrativeRequestsPage() {
  // The app's confirmation dialog, in place of the browser's window.confirm
  const confirm = useConfirm();
  const { activeChild } = useParentChild();

  const [activeTab, setActiveTab] = useState<'list' | 'transfer' | 'document' | 'other'>('list');
  const [requests, setRequests] = useState<AdministrativeRequestSummary[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [pageIndex, setPageIndex] = useState(1);
  const [pageSize, setPageSize] = useState(15);
  const [serverHasPendingTransfer, setServerHasPendingTransfer] = useState(false);
  const [serverPendingDocTypes, setServerPendingDocTypes] = useState<string[]>([]);
  const [classes, setClasses] = useState<ClassSummaryDto[]>([]);
  const [loading, setLoading] = useState(false);
  const [submitting, setSubmitting] = useState(false);
  const [cancellingId, setCancellingId] = useState<number | null>(null);

  // Form Chuyển lớp
  const [targetClassId, setTargetClassId] = useState<number | ''>('');
  const [transferReason, setTransferReason] = useState('');
  const [effectiveDate, setEffectiveDate] = useState<string>(() => getNextMondayIso());
  const [effectiveDateTextState, setEffectiveDateTextState] = useState<DateTextState>('valid');
  const [activeSchoolYear, setActiveSchoolYear] = useState<SchoolYearDto | null>(null);
  const [transferAttachment, setTransferAttachment] = useState('');

  // Form Giấy tờ
  const [documentType, setDocumentType] = useState('Giấy xác nhận học sinh đang theo học');
  const [documentPurpose, setDocumentPurpose] = useState('');
  const [documentAttachment, setDocumentAttachment] = useState('');

  // Form Loại đơn khác
  const [otherTitle, setOtherTitle] = useState('');
  const [otherContent, setOtherContent] = useState('');
  const [otherAttachment, setOtherAttachment] = useState('');

  // Inline validation errors (Vietnamese, shown under fields instead of browser tooltips)
  const [fieldErrors, setFieldErrors] = useState<{
    targetClassId?: string;
    transferReason?: string;
    documentPurpose?: string;
    otherTitle?: string;
    otherContent?: string;
  }>({});

  // History timeline modal
  const [historyModalOpen, setHistoryModalOpen] = useState(false);
  const [selectedHistoryRequest, setSelectedHistoryRequest] = useState<{ id: number; requestNumber: string } | null>(null);

  // Modal nộp lại khi có Amendment
  const [selectedRequestForResubmit, setSelectedRequestForResubmit] = useState<AdministrativeRequestSummary | null>(null);
  const [resubmitOpen, setResubmitOpen] = useState(false);

  // Lấy danh sách đơn của con (phân trang)
  const fetchMyRequests = useCallback(async () => {
    if (!activeChild?.studentId) return;
    try {
      setLoading(true);
      const res = await administrativeRequestApi.getMyRequestsPaged({
        studentId: activeChild.studentId,
        pageIndex,
        pageSize,
      });
      if (res.success && res.data) {
        setRequests(res.data.items);
        setTotalCount(res.data.totalCount);
        setServerHasPendingTransfer(Boolean(res.data.hasPendingTransfer));
        setServerPendingDocTypes(res.data.pendingDocumentTypes ?? []);
      }
    } catch {
      toast.error('Không thể tải danh sách đơn hành chính.');
    } finally {
      setLoading(false);
    }
  }, [activeChild?.studentId, pageIndex, pageSize]);

  // Lấy danh sách lớp để chọn khi xin chuyển lớp
  const fetchClasses = useCallback(async () => {
    try {
      const res = await classApi.getClasses(undefined, undefined, 'Active');
      if (res.success && Array.isArray(res.data)) {
        setClasses(res.data);
      }
    } catch {
      toast.error('Không thể tải danh sách lớp khả dụng.');
    }
  }, []);

  useEffect(() => {
    fetchMyRequests();
  }, [fetchMyRequests]);

  useEffect(() => {
    let cancelled = false;
    classApi
      .getActiveSchoolYear()
      .then((res) => {
        if (!cancelled && res.success && res.data) {
          setActiveSchoolYear(res.data);
        }
      })
      .catch(() => {
        // Keep today-based bounds when active school year is unavailable
      });
    return () => {
      cancelled = true;
    };
  }, []);

  const currentTodayIso = todayIso();
  const transferDateBounds = useMemo(
    () => getTransferEffectiveDateBounds(currentTodayIso, activeSchoolYear),
    [currentTodayIso, activeSchoolYear]
  );

  useEffect(() => {
    if (!activeSchoolYear) return;
    setEffectiveDate((prev) => {
      if (!prev) return prev;
      const outOfBounds =
        transferDateBounds.isSchoolYearEnded ||
        prev < transferDateBounds.minDate ||
        Boolean(transferDateBounds.maxDate && prev > transferDateBounds.maxDate);
      return outOfBounds ? transferDateBounds.defaultDate : prev;
    });
  }, [activeSchoolYear, transferDateBounds]);

  useEffect(() => {
    if (activeTab === 'transfer' && classes.length === 0) {
      fetchClasses();
    }
  }, [activeTab, classes.length, fetchClasses]);

  // Xử lý nộp đơn chuyển lớp
  const handleSubmitTransfer = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!activeChild?.studentId) {
      toast.error('Vui lòng chọn học sinh trước khi nộp đơn.');
      return;
    }
    const nextErrors: { targetClassId?: string; transferReason?: string } = {};
    if (!targetClassId) {
      nextErrors.targetClassId = 'Vui lòng chọn lớp muốn chuyển tới.';
    }
    const transferReasonError = validateFreeText(transferReason, 'lý do xin chuyển lớp', 5, 1000);
    if (transferReasonError) {
      nextErrors.transferReason = transferReasonError;
    }
    if (nextErrors.targetClassId || nextErrors.transferReason) {
      setFieldErrors((prev) => ({ ...prev, ...nextErrors }));
      toast.error(nextErrors.targetClassId || nextErrors.transferReason!);
      return;
    }
    setFieldErrors((prev) => ({ ...prev, targetClassId: undefined, transferReason: undefined }));

    const effectiveDateError = validateTransferEffectiveDateInput(
      effectiveDate,
      effectiveDateTextState,
      currentTodayIso,
      transferDateBounds,
      false,
      'Thời điểm mong muốn chuyển'
    );
    if (effectiveDateError) {
      toast.error(effectiveDateError);
      return;
    }

    try {
      setSubmitting(true);
      const target = classes.find((c) => c.id === Number(targetClassId));
      const targetEnrolled = target?.enrolledStudentsCount ?? target?.enrolledCount ?? 0;
      if (target && targetEnrolled >= target.capacity) {
        toast.error(`Lớp ${target.className} hiện đã đủ sĩ số (${targetEnrolled}/${target.capacity}). Vui lòng chọn lớp khác.`);
        setSubmitting(false);
        return;
      }

      const res = await administrativeRequestApi.submitClassTransfer({
        studentId: activeChild.studentId,
        targetClassId: Number(targetClassId),
        transferReason: transferReason.trim(),
        effectiveDate: effectiveDate || undefined,
        attachmentUrl: transferAttachment.trim() || undefined,
      });

      if (res.success) {
        toast.success(res.message || 'Đã gửi đơn xin chuyển lớp thành công!');
        setTransferReason('');
        setEffectiveDate(transferDateBounds.defaultDate);
        setEffectiveDateTextState(transferDateBounds.defaultDate ? 'valid' : 'empty');
        setTransferAttachment('');
        setTargetClassId('');
        setFieldErrors({});
        setActiveTab('list');
        fetchMyRequests();
      } else {
        toast.error(res.errors?.[0] || res.message || 'Không thể gửi đơn chuyển lớp');
      }
    } catch (err: any) {
      const errorMsg =
        err?.response?.data?.errors?.[0] ||
        err?.response?.data?.message ||
        err?.message ||
        'Đã xảy ra lỗi khi gửi đơn chuyển lớp.';
      toast.error(errorMsg);
    } finally {
      setSubmitting(false);
    }
  };

  // Xử lý nộp đơn xin giấy tờ
  const handleSubmitDocument = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!activeChild?.studentId) {
      toast.error('Vui lòng chọn học sinh trước khi nộp đơn.');
      return;
    }
    if (containsUnsafeHtmlOrScript(documentType)) {
      toast.error("Loại giấy tờ không được chứa thẻ HTML, ký tự '<', '>' hoặc mã kịch bản.");
      return;
    }
    const purposeError = validateFreeText(documentPurpose, 'mục đích xin cấp giấy tờ', 5, 1000);
    if (purposeError) {
      setFieldErrors((prev) => ({ ...prev, documentPurpose: purposeError }));
      toast.error(purposeError);
      return;
    }
    setFieldErrors((prev) => ({ ...prev, documentPurpose: undefined }));

    try {
      setSubmitting(true);
      const res = await administrativeRequestApi.submitDocument({
        studentId: activeChild.studentId,
        documentType: documentType.trim(),
        numberOfCopies: 1,
        purpose: documentPurpose.trim(),
        isPaperCopyRequested: false,
        attachmentUrl: documentAttachment.trim() || undefined,
      });

      if (res.success) {
        toast.success(res.message || 'Đã gửi đơn xin cấp giấy tờ thành công!');
        setDocumentPurpose('');
        setDocumentAttachment('');
        setFieldErrors({});
        setActiveTab('list');
        fetchMyRequests();
      } else {
        toast.error(res.errors?.[0] || res.message || 'Không thể gửi đơn xin cấp giấy tờ');
      }
    } catch (err: any) {
      const errorMsg =
        err?.response?.data?.errors?.[0] ||
        err?.response?.data?.message ||
        err?.message ||
        'Đã xảy ra lỗi khi gửi đơn xin cấp giấy tờ.';
      toast.error(errorMsg);
    } finally {
      setSubmitting(false);
    }
  };

  // Xử lý nộp loại đơn khác
  const handleSubmitOther = async (e: React.FormEvent) => {
    e.preventDefault();
    if (!activeChild?.studentId) {
      toast.error('Vui lòng chọn học sinh trước khi nộp đơn.');
      return;
    }
    const cleanTitle = normalizeWhitespace(otherTitle);
    const titleError = validateFreeText(otherTitle, 'tiêu đề loại đơn khác', 5, 150);
    const cleanContent = normalizeWhitespace(otherContent);
    const contentError = validateFreeText(otherContent, 'nội dung chi tiết đơn', 5, 1000);
    if (titleError || contentError) {
      setFieldErrors((prev) => ({
        ...prev,
        otherTitle: titleError || undefined,
        otherContent: contentError || undefined,
      }));
      toast.error(titleError || contentError!);
      return;
    }
    setFieldErrors((prev) => ({ ...prev, otherTitle: undefined, otherContent: undefined }));

    try {
      setSubmitting(true);
      const res = await administrativeRequestApi.submitOther({
        studentId: activeChild.studentId,
        title: cleanTitle,
        content: cleanContent,
        attachmentUrl: otherAttachment.trim() || undefined,
      });

      if (res.success) {
        toast.success(res.message || 'Đã gửi đơn thành công!');
        setOtherTitle('');
        setOtherContent('');
        setOtherAttachment('');
        setFieldErrors({});
        setActiveTab('list');
        fetchMyRequests();
      } else {
        toast.error(res.errors?.[0] || res.message || 'Không thể gửi đơn.');
      }
    } catch (err: any) {
      const errorMsg =
        err?.response?.data?.errors?.[0] ||
        err?.response?.data?.message ||
        err?.message ||
        'Đã xảy ra lỗi khi gửi đơn.';
      toast.error(errorMsg);
    } finally {
      setSubmitting(false);
    }
  };

  // Hủy đơn hành chính khi còn ở Submitted (BUG6)
  const handleCancelRequest = async (req: AdministrativeRequestSummary) => {
    const confirmed = await confirm({ title: 'Hủy đơn', body: `Bạn có chắc chắn muốn hủy đơn "${req.requestNumber}" không?`, confirmText: 'Hủy đơn', cancelText: 'Không' });
    if (!confirmed) return;

    try {
      setCancellingId(req.id);
      const res = await administrativeRequestApi.cancelRequest(req.id);
      if (res.success) {
        toast.success('Đã hủy đơn thành công!');
        fetchMyRequests();
      } else {
        toast.error(res.message || 'Không thể hủy đơn.');
      }
    } catch (err: any) {
      const errorMsg =
        err?.response?.data?.message ||
        err?.response?.data?.errors?.[0] ||
        err?.message ||
        'Đã xảy ra lỗi khi hủy đơn.';
      toast.error(errorMsg);
    } finally {
      setCancellingId(null);
    }
  };

  // Tải văn bản đã phát hành
  const handleDownload = async (req: AdministrativeRequestSummary) => {
    try {
      const fileName = `Giay_Xac_Nhan_${req.studentCode || 'HS'}_${req.requestNumber}.doc`;
      await administrativeRequestApi.downloadIssuedDocument(req.id, fileName);
      toast.success('Đã tải văn bản chính thức thành công!');
    } catch (err: any) {
      const errorMsg =
        err?.response?.data?.message ||
        err?.response?.data?.errors?.[0] ||
        err?.message ||
        'Không thể tải văn bản. Vui lòng thử lại sau.';
      toast.error(errorMsg);
    }
  };

  // Kiểm tra học sinh có đang có đơn chuyển lớp đang xử lý không (BUG7 / UC-37 E1)
  const hasPendingTransfer = useMemo(() => {
    if (serverHasPendingTransfer) return true;
    return requests.some(
      (r) =>
        r.requestType === 'ClassTransfer' &&
        (activeChild?.studentId ? r.studentId === activeChild.studentId : true) &&
        (r.status === 'Submitted' || r.status === 'UnderReview' || (r.status === 'Approved' && !r.classTransfer?.isExecuted))
    );
  }, [serverHasPendingTransfer, requests, activeChild]);

  // Kiểm tra học sinh có đang có đơn xin cấp cùng loại giấy tờ đang xử lý không
  const hasPendingDocument = useMemo(() => {
    const normalizedType = documentType.trim().toLowerCase();
    if (serverPendingDocTypes.some((t) => t.trim().toLowerCase() === normalizedType)) {
      return true;
    }
    return requests.some(
      (r) =>
        r.requestType === 'Document' &&
        (activeChild?.studentId ? r.studentId === activeChild.studentId : true) &&
        (r.status === 'Submitted' || r.status === 'UnderReview') &&
        r.documentRequest?.documentType?.trim().toLowerCase() === normalizedType
    );
  }, [serverPendingDocTypes, requests, activeChild, documentType]);

  // Xác định khối hiện tại của học sinh đang chọn
  const currentChildGrade = useMemo(() => {
    if (activeChild?.grade) return activeChild.grade;
    const matchClass = classes.find(
      (c) => c.className === activeChild?.currentClassName || (activeChild?.currentClassId && c.id === activeChild.currentClassId)
    );
    return matchClass?.grade ?? null;
  }, [activeChild, classes]);

  // Lọc các lớp đích phù hợp (CHỈ TRONG CÙNG KHỐI và khác lớp hiện tại của con)
  const availableTargetClasses = useMemo(() => {
    return classes.filter((c) => {
      const isNotCurrent = c.className !== activeChild?.currentClassName && (activeChild?.currentClassId ? c.id !== activeChild.currentClassId : true);
      const isActive = c.status === 'Active';
      const isSameGrade = currentChildGrade != null ? c.grade === currentChildGrade : true;
      return isNotCurrent && isActive && isSameGrade;
    });
  }, [classes, activeChild, currentChildGrade]);

  return (
    <div style={{ maxWidth: 1100, margin: '0 auto', padding: '16px 20px 48px' }}>
      {/* Header bar */}
      <div
        style={{
          display: 'flex',
          justifyContent: 'space-between',
          alignItems: 'center',
          flexWrap: 'wrap',
          gap: 16,
          marginBottom: 24,
        }}
      >
        <div>
          <h1
            style={{
              fontSize: 'var(--type-display)',
              fontWeight: 800,
              color: 'var(--text-primary)',
              margin: '0 0 6px',
              display: 'flex',
              alignItems: 'center',
              gap: 10,
            }}
          >
            <span
              style={{
                display: 'inline-flex',
                alignItems: 'center',
                justifyContent: 'center',
                width: 40,
                height: 40,
                backgroundColor: '#E0E7FF',
                color: 'var(--text-link)',
                borderRadius: 12,
                border: 'var(--border-subtle)',
                boxShadow: 'var(--shadow-soft)',
              }}
            >
              📄
            </span>
            Đơn Hành Chính & Giấy Tờ Học Sinh
          </h1>
          <p style={{ margin: 0, color: 'var(--text-secondary)', fontSize: 'var(--type-helper)' }}>
            Gửi yêu cầu xin chuyển lớp hoặc xin cấp các loại giấy xác nhận, chứng nhận điện tử từ Nhà trường.
          </p>
        </div>
      </div>

      {/* Tab bar (Segmented controls Playful Geometric) */}
      <div
        style={{
          display: 'flex',
          gap: 8,
          backgroundColor: '#F1F5F9',
          padding: 6,
          borderRadius: 16,
          border: 'var(--border-subtle)',
          boxShadow: 'var(--shadow-soft)',
          marginBottom: 24,
          flexWrap: 'wrap',
        }}
      >
        <button
          type="button"
          aria-pressed={activeTab === 'list'}
          onClick={() => setActiveTab('list')}
          style={{
            flex: '1 1 auto',
            minWidth: 180,
            padding: '10px 16px',
            borderRadius: 12,
            border: activeTab === 'list' ? 'var(--border-subtle)' : '1.5px solid transparent',
            backgroundColor: activeTab === 'list' ? '#FFFFFF' : 'transparent',
            boxShadow: activeTab === 'list' ? 'var(--shadow-soft)' : 'none',
            fontWeight: 700,
            fontSize: 'var(--type-helper)',
            cursor: 'pointer',
            display: 'inline-flex',
            alignItems: 'center',
            justifyContent: 'center',
            gap: 8,
            color: activeTab === 'list' ? 'var(--text-primary)' : 'var(--text-secondary)',
            transition: 'all 0.15s ease',
          }}
        >
          <History size={18} />
          Danh sách đơn đã gửi
          {totalCount > 0 && (
            <span
              style={{
                // The theme accent keeps white text readable (5.7:1); the former #6366F1 gave only 4.46:1 (WCAG 1.4.3 needs 4.5:1)
                backgroundColor: 'var(--color-accent)',
                color: 'var(--color-accent-fg)',
                borderRadius: 20,
                padding: '2px 8px',
                fontSize: 'var(--type-helper)',
                fontWeight: 800,
              }}
            >
              {totalCount}
            </span>
          )}
        </button>

        <button
          type="button"
          aria-pressed={activeTab === 'transfer'}
          onClick={() => setActiveTab('transfer')}
          style={{
            flex: '1 1 auto',
            minWidth: 180,
            padding: '10px 16px',
            borderRadius: 12,
            border: activeTab === 'transfer' ? 'var(--border-subtle)' : '1.5px solid transparent',
            backgroundColor: activeTab === 'transfer' ? '#ECFDF5' : 'transparent',
            boxShadow: activeTab === 'transfer' ? 'var(--shadow-soft)' : 'none',
            fontWeight: 700,
            fontSize: 'var(--type-helper)',
            cursor: 'pointer',
            display: 'inline-flex',
            alignItems: 'center',
            justifyContent: 'center',
            gap: 8,
            color: activeTab === 'transfer' ? 'var(--text-success)' : 'var(--text-secondary)',
            transition: 'all 0.15s ease',
          }}
        >
          <GraduationCap size={18} />
          Xin Chuyển Lớp
        </button>

        <button
          type="button"
          aria-pressed={activeTab === 'document'}
          onClick={() => setActiveTab('document')}
          style={{
            flex: '1 1 auto',
            minWidth: 180,
            padding: '10px 16px',
            borderRadius: 12,
            border: activeTab === 'document' ? 'var(--border-subtle)' : '1.5px solid transparent',
            backgroundColor: activeTab === 'document' ? '#FDF2F8' : 'transparent',
            boxShadow: activeTab === 'document' ? 'var(--shadow-soft)' : 'none',
            fontWeight: 700,
            fontSize: 'var(--type-helper)',
            cursor: 'pointer',
            display: 'inline-flex',
            alignItems: 'center',
            justifyContent: 'center',
            gap: 8,
            color: activeTab === 'document' ? 'var(--text-on-fill)' : 'var(--text-secondary)',
            transition: 'all 0.15s ease',
          }}
        >
          <FileText size={18} />
          Xin Cấp Giấy Tờ / Chứng Nhận
        </button>

        <button
          type="button"
          aria-pressed={activeTab === 'other'}
          onClick={() => setActiveTab('other')}
          style={{
            flex: '1 1 auto',
            minWidth: 160,
            padding: '10px 16px',
            borderRadius: 12,
            border: activeTab === 'other' ? 'var(--border-subtle)' : '1.5px solid transparent',
            backgroundColor: activeTab === 'other' ? '#EDE9FE' : 'transparent',
            boxShadow: activeTab === 'other' ? 'var(--shadow-soft)' : 'none',
            fontWeight: 700,
            fontSize: 'var(--type-helper)',
            cursor: 'pointer',
            display: 'inline-flex',
            alignItems: 'center',
            justifyContent: 'center',
            gap: 8,
            color: activeTab === 'other' ? 'var(--text-link)' : 'var(--text-secondary)',
            transition: 'all 0.15s ease',
          }}
        >
          <Send size={17} />
          Loại Đơn Khác
        </button>
      </div>

      {/* ======================================================== */}
      {/* TAB 1: DANH SÁCH ĐƠN ĐÃ GỬI                              */}
      {/* ======================================================== */}
      {activeTab === 'list' && (
        <div>
          <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 16 }}>
            <h2 style={{ fontSize: 'var(--type-heading-2)', fontWeight: 800, color: 'var(--text-primary)', margin: 0 }}>
              Tiến trình giải quyết hồ sơ ({requests.length})
            </h2>
            <button
              type="button"
              className="btn btn--outline"
              onClick={fetchMyRequests}
              disabled={loading}
              style={{ fontSize: 'var(--type-helper)', padding: '6px 12px', display: 'inline-flex', alignItems: 'center', gap: 6 }}
            >
              <RefreshCw size={14} className={loading ? 'animate-spin' : ''} /> Làm mới
            </button>
          </div>

          {loading ? (
            <div
              style={{
                backgroundColor: '#FFFFFF',
                borderRadius: 16,
                border: 'var(--border-subtle)',
                boxShadow: 'var(--shadow-soft)',
                padding: '48px 24px',
                textAlign: 'center',
                color: 'var(--text-secondary)',
                fontWeight: 600,
              }}
            >
              ⏳ Đang tải dữ liệu hồ sơ của con...
            </div>
          ) : requests.length === 0 ? (
            <div
              style={{
                backgroundColor: '#FFFFFF',
                borderRadius: 16,
                border: '1.5px dashed var(--color-input-border)',
                padding: '48px 24px',
                textAlign: 'center',
              }}
            >
              <div style={{ fontSize: 'var(--type-display)', marginBottom: 12 }}>📭</div>
              <h3 style={{ fontSize: 'var(--type-body)', fontWeight: 700, color: 'var(--text-primary)', margin: '0 0 6px' }}>
                Chưa có yêu cầu hành chính nào
              </h3>
              <p style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', maxWidth: 440, margin: '0 auto 20px' }}>
                Học sinh chưa có đơn xin chuyển lớp hoặc đơn xin cấp giấy tờ nào được ghi nhận. Phụ huynh có thể tạo đơn mới ngay phía trên!
              </p>
              <div style={{ display: 'flex', gap: 12, justifyContent: 'center' }}>
                <button
                  type="button"
                  className="btn btn--primary"
                  onClick={() => setActiveTab('transfer')}
                  style={{ display: 'inline-flex', alignItems: 'center', gap: 6 }}
                >
                  <GraduationCap size={16} /> Tạo đơn chuyển lớp
                </button>
                <button
                  type="button"
                  className="btn btn--outline"
                  onClick={() => setActiveTab('document')}
                  style={{ display: 'inline-flex', alignItems: 'center', gap: 6 }}
                >
                  <FileText size={16} /> Xin cấp giấy tờ
                </button>
              </div>
            </div>
          ) : (
            <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
              {requests.map((req) => {
                const isTransfer = req.requestType === 'ClassTransfer';

                return (
                  <div
                    key={req.id}
                    className="request-card-hover"
                    style={{
                      backgroundColor: '#FFFFFF',
                      borderRadius: 16,
                      border: 'var(--border-subtle)',
                      boxShadow: 'var(--shadow-soft)',
                      padding: 20,
                      position: 'relative',
                    }}
                  >
                    {/* Header đơn */}
                    <div
                      style={{
                        display: 'flex',
                        justifyContent: 'space-between',
                        alignItems: 'flex-start',
                        flexWrap: 'wrap',
                        gap: 12,
                        paddingBottom: 12,
                        borderBottom: '1px dashed var(--color-border)',
                        marginBottom: 14,
                      }}
                    >
                      <div style={{ display: 'flex', alignItems: 'center', gap: 10 }}>
                        <span
                          style={{
                            padding: '4px 10px',
                            borderRadius: 8,
                            fontSize: 'var(--type-helper)',
                            fontWeight: 800,
                            border: '1px solid var(--color-input-border)',
                            backgroundColor: isTransfer ? '#D1FAE5' : req.requestType === 'Other' ? '#EDE9FE' : '#FCE7F3',
                            color: isTransfer ? 'var(--text-success)' : req.requestType === 'Other' ? 'var(--text-link)' : 'var(--text-on-fill)',
                          }}
                        >
                          {isTransfer ? 'Chuyển Lớp' : req.requestType === 'Other' ? 'Loại Đơn Khác' : 'Cấp Giấy Tờ'}
                        </span>
                        <span style={{ fontWeight: 800, fontSize: 'var(--type-body)', color: 'var(--text-primary)' }}>
                          Mã đơn: {req.requestNumber}
                        </span>
                        <span style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
                          (Học sinh: <strong>{req.studentName}</strong>)
                        </span>
                      </div>

                      {/* Badge trạng thái & Hành động */}
                      <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
                        <button
                          type="button"
                          onClick={() => {
                            setSelectedHistoryRequest({ id: req.id, requestNumber: req.requestNumber });
                            setHistoryModalOpen(true);
                          }}
                          style={{
                            padding: '4px 10px',
                            borderRadius: 8,
                            border: 'var(--border-subtle)',
                            backgroundColor: '#FFFFFF',
                            color: 'var(--text-primary)',
                            fontSize: 'var(--type-helper)',
                            fontWeight: 700,
                            cursor: 'pointer',
                            display: 'inline-flex',
                            alignItems: 'center',
                            gap: 4,
                          }}
                          title="Xem toàn bộ lịch sử tiến trình xử lý đơn này"
                        >
                          <History size={13} /> Lịch sử
                        </button>

                        {(req.status === 'Submitted' || req.status === 'NeedMoreInfo') && (
                          <button
                            type="button"
                            onClick={() => handleCancelRequest(req)}
                            disabled={cancellingId === req.id}
                            style={{
                              padding: '4px 10px',
                              borderRadius: 8,
                              border: '1px solid #FCA5A5',
                              backgroundColor: '#FEF2F2',
                              color: 'var(--text-error)',
                              fontSize: 'var(--type-helper)',
                              fontWeight: 700,
                              cursor: 'pointer',
                              display: 'inline-flex',
                              alignItems: 'center',
                              gap: 4,
                            }}
                            title="Hủy đơn này khi Giáo vụ chưa trình BGH"
                          >
                            <Trash2 size={13} /> {cancellingId === req.id ? 'Đang hủy...' : 'Hủy đơn'}
                          </button>
                        )}

                        {req.requiresAmendment || req.status === 'NeedMoreInfo' ? (
                          <span
                            style={{
                              backgroundColor: '#FEF3C7',
                              color: 'var(--text-warning)',
                              border: '1px solid #F59E0B',
                              borderRadius: 20,
                              padding: '4px 12px',
                              fontSize: 'var(--type-helper)',
                              fontWeight: 800,
                              display: 'inline-flex',
                              alignItems: 'center',
                              gap: 6,
                            }}
                          >
                            <AlertCircle size={14} color="#D97706" />
                            CẦN BỔ SUNG HỒ SƠ
                          </span>
                        ) : req.status === 'Submitted' ? (
                          <span
                            style={{
                              backgroundColor: '#E0E7FF',
                              color: 'var(--text-link)',
                              border: '1px solid #A5B4FC',
                              borderRadius: 20,
                              padding: '4px 12px',
                              fontSize: 'var(--type-helper)',
                              fontWeight: 700,
                              display: 'inline-flex',
                              alignItems: 'center',
                              gap: 6,
                            }}
                          >
                            <Clock size={14} /> Chờ giáo vụ tiếp nhận
                          </span>
                        ) : req.status === 'UnderReview' || req.status === 'ReturnedToStaff' ? (
                          <span
                            style={{
                              backgroundColor: '#F3E8FF',
                              color: 'var(--text-link)',
                              border: '1px solid #D8B4FE',
                              borderRadius: 20,
                              padding: '4px 12px',
                              fontSize: 'var(--type-helper)',
                              fontWeight: 700,
                              display: 'inline-flex',
                              alignItems: 'center',
                              gap: 6,
                            }}
                          >
                            <Info size={14} /> Đang trình BGH xem xét
                          </span>
                        ) : req.status === 'Completed' || (req.status === 'Approved' && (!isTransfer || req.classTransfer?.isExecuted)) ? (
                          <span
                            style={{
                              backgroundColor: '#DCFCE7',
                              color: 'var(--text-success)',
                              border: '1px solid #86EFAC',
                              borderRadius: 20,
                              padding: '4px 12px',
                              fontSize: 'var(--type-helper)',
                              fontWeight: 800,
                              display: 'inline-flex',
                              alignItems: 'center',
                              gap: 6,
                            }}
                          >
                            <CheckCircle2 size={14} />{' '}
                            {isTransfer
                              ? 'Đã hoàn tất chuyển lớp'
                              : req.requestType === 'Other'
                                ? 'Đã tiếp nhận & giải quyết'
                                : 'Đã phát hành văn bản'}
                          </span>
                        ) : req.status === 'Approved' ? (
                          <span
                            style={{
                              backgroundColor: '#E0E7FF',
                              color: 'var(--text-link)',
                              border: '1px solid #A5B4FC',
                              borderRadius: 20,
                              padding: '4px 12px',
                              fontSize: 'var(--type-helper)',
                              fontWeight: 800,
                              display: 'inline-flex',
                              alignItems: 'center',
                              gap: 6,
                            }}
                          >
                            <CheckCircle2 size={14} /> BGH đã duyệt - Chờ điều chuyển
                          </span>
                        ) : req.status === 'Cancelled' ? (
                          <span
                            style={{
                              backgroundColor: '#F1F5F9',
                              color: 'var(--text-secondary)',
                              border: '1px solid var(--color-input-border)',
                              borderRadius: 20,
                              padding: '4px 12px',
                              fontSize: 'var(--type-helper)',
                              fontWeight: 700,
                              display: 'inline-flex',
                              alignItems: 'center',
                              gap: 6,
                            }}
                          >
                            <XCircle size={14} /> Đã hủy đơn
                          </span>
                        ) : (
                          <span
                            style={{
                              backgroundColor: '#FEE2E2',
                              color: 'var(--text-error)',
                              border: '1px solid #FCA5A5',
                              borderRadius: 20,
                              padding: '4px 12px',
                              fontSize: 'var(--type-helper)',
                              fontWeight: 800,
                              display: 'inline-flex',
                              alignItems: 'center',
                              gap: 6,
                            }}
                          >
                            <XCircle size={14} /> Không được chấp thuận
                          </span>
                        )}
                      </div>
                    </div>

                    {/* Nội dung chi tiết đơn */}
                    <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(280px, 1fr))', gap: 16 }}>
                      {isTransfer && req.classTransfer && (
                        <div>
                          <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', marginBottom: 4 }}>Lộ trình chuyển lớp:</div>
                          <div style={{ display: 'flex', alignItems: 'center', gap: 8, fontWeight: 700, fontSize: 'var(--type-helper)' }}>
                            <span style={{ padding: '3px 8px', backgroundColor: '#F1F5F9', borderRadius: 6 }}>
                              Lớp hiện tại: {req.classTransfer.fromClassName}
                            </span>
                            <ArrowRight size={16} color="#64748B" />
                            <span style={{ padding: '3px 8px', backgroundColor: '#E0E7FF', color: 'var(--text-link)', borderRadius: 6 }}>
                              Lớp xin chuyển: {req.classTransfer.toClassName}
                            </span>
                          </div>
                          <div style={{ marginTop: 8, fontSize: 'var(--type-helper)', color: 'var(--text-primary)' }}>
                            <strong>Lý do:</strong> {req.classTransfer.transferReason}
                          </div>
                        </div>
                      )}

                      {!isTransfer && req.documentRequest && (
                        <div>
                          <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', marginBottom: 4 }}>
                            {req.requestType === 'Other' ? 'Tiêu đề / Kiến nghị:' : 'Loại tài liệu yêu cầu:'}
                          </div>
                          <div style={{ fontWeight: 800, fontSize: 'var(--type-helper)', color: 'var(--text-primary)' }}>
                            {req.documentRequest.documentType}
                          </div>
                          <div style={{ marginTop: 6, fontSize: 'var(--type-helper)', color: 'var(--text-primary)' }}>
                            <strong>{req.requestType === 'Other' ? 'Nội dung trình bày:' : 'Mục đích:'}</strong>{' '}
                            {req.documentRequest.purpose}
                          </div>
                        </div>
                      )}

                      <div>
                        <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', marginBottom: 4 }}>Thông tin thời gian:</div>
                        <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-primary)' }}>
                          Ngày nộp: <strong>{formatDDMMYYYYHHMM(req.submissionDate)}</strong>
                        </div>
                        {req.processedDate && (
                          <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-primary)', marginTop: 4 }}>
                            Ngày xử lý: <strong>{formatDDMMYYYYHHMM(req.processedDate)}</strong>
                          </div>
                        )}
                        <AttachmentViewer url={req.attachmentUrl} compact />
                      </div>
                    </div>

                    {/* Hộp thông báo Bổ sung hồ sơ (Nếu có yêu cầu Amendment) */}
                    {req.requiresAmendment && (
                      <div
                        style={{
                          marginTop: 16,
                          backgroundColor: '#FFFBEB',
                          border: '1.5px solid #F59E0B',
                          borderRadius: 12,
                          padding: 14,
                          display: 'flex',
                          justifyContent: 'space-between',
                          alignItems: 'center',
                          flexWrap: 'wrap',
                          gap: 12,
                        }}
                      >
                        <div style={{ display: 'flex', alignItems: 'flex-start', gap: 10 }}>
                          <AlertCircle size={20} color="#D97706" style={{ flexShrink: 0, marginTop: 2 }} />
                          <div>
                            <div style={{ fontWeight: 800, color: 'var(--text-warning)', fontSize: 'var(--type-helper)' }}>
                              GIÁO VỤ YÊU CẦU BỔ SUNG:
                            </div>
                            <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-warning)', marginTop: 2 }}>
                              {req.amendmentNotes || 'Vui lòng bổ sung hồ sơ và gửi lại theo yêu cầu.'}
                            </div>
                          </div>
                        </div>
                        <button
                          type="button"
                          className="btn btn--primary"
                          onClick={() => {
                            setSelectedRequestForResubmit(req);
                            setResubmitOpen(true);
                          }}
                          style={{
                            fontSize: 'var(--type-helper)',
                            padding: '8px 14px',
                            backgroundColor: '#F59E0B',
                            borderColor: '#1E293B',
                            display: 'inline-flex',
                            alignItems: 'center',
                            gap: 6,
                          }}
                        >
                          <Send size={15} /> Bổ sung hồ sơ & Gửi lại
                        </button>
                      </div>
                    )}

                    {/* Hộp Thông báo khi BGH đã duyệt đơn chuyển lớp nhưng CHƯA áp dụng (chờ ngày hiệu lực) */}
                    {isTransfer && req.status === 'Approved' && !req.classTransfer?.isExecuted && (
                      <div
                        style={{
                          marginTop: 16,
                          backgroundColor: '#EFF6FF',
                          border: '1.5px solid #93C5FD',
                          borderRadius: 12,
                          padding: 14,
                          display: 'flex',
                          alignItems: 'center',
                          gap: 12,
                        }}
                      >
                        <Clock size={22} color="#2563EB" style={{ flexShrink: 0 }} />
                        <div>
                          <div style={{ fontWeight: 800, color: 'var(--text-link)', fontSize: 'var(--type-helper)' }}>
                            BAN GIÁM HIỆU ĐÃ PHÊ DUYỆT ĐƠN CHUYỂN LỚP — CHỜ NHÀ TRƯỜNG ĐIỀU CHUYỂN
                          </div>
                          <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-link)', marginTop: 2 }}>
                            Ban Giám Hiệu đã đồng ý điều chuyển học sinh sang Lớp {req.classTransfer?.toClassName}. Nhà trường / Văn phòng Giáo vụ sẽ thực hiện thao tác chuyển lớp theo ngày hiệu lực {req.classTransfer?.effectiveDate ? `(${formatDDMMYYYY(req.classTransfer.effectiveDate)})` : ''}.
                          </div>
                        </div>
                      </div>
                    )}

                    {/* Hộp kết quả Thành công: Chuyển lớp ĐÃ ÁP DỤNG THÀNH CÔNG */}
                    {isTransfer && (req.status === 'Completed' || (req.status === 'Approved' && req.classTransfer?.isExecuted)) && (
                      <div
                        style={{
                          marginTop: 16,
                          backgroundColor: '#F0FDF4',
                          border: '1.5px solid #86EFAC',
                          borderRadius: 12,
                          padding: 14,
                          display: 'flex',
                          alignItems: 'center',
                          gap: 12,
                        }}
                      >
                        <CheckCircle2 size={22} color="#16A34A" style={{ flexShrink: 0 }} />
                        <div>
                          <div style={{ fontWeight: 800, color: 'var(--text-success)', fontSize: 'var(--type-helper)' }}>
                            CHÚC MỪNG: HỌC SINH ĐÃ ĐƯỢC CHUYỂN LỚP THÀNH CÔNG!
                          </div>
                          <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-success)', marginTop: 2 }}>
                            Học sinh đã chính thức được chuyển sang Lớp {req.classTransfer?.toClassName}. Quý phụ huynh vui lòng theo dõi thời khóa biểu mới của con.
                          </div>
                        </div>
                      </div>
                    )}

                    {/* Hộp kết quả Giấy tờ / Đơn khác ĐÃ PHÁT HÀNH / PHÊ DUYỆT */}
                    {!isTransfer && (req.status === 'Approved' || req.status === 'Completed') && (
                      <div
                        style={{
                          marginTop: 16,
                          backgroundColor: '#F0FDF4',
                          border: '1.5px solid #86EFAC',
                          borderRadius: 12,
                          padding: 14,
                          display: 'flex',
                          flexDirection: 'column',
                          gap: 10,
                        }}
                      >
                        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 12 }}>
                          <div style={{ display: 'flex', alignItems: 'center', gap: 10 }}>
                            <CheckCircle2 size={22} color="#16A34A" style={{ flexShrink: 0 }} />
                            <div>
                              <div style={{ fontWeight: 800, color: 'var(--text-success)', fontSize: 'var(--type-helper)' }}>
                                {req.requestType === 'Other'
                                  ? 'ĐƠN YÊU CẦU ĐÃ ĐƯỢC NHÀ TRƯỜNG GIẢI QUYẾT / PHÊ DUYỆT!'
                                  : req.documentRequest?.issuedDocumentUrl
                                    ? 'VĂN BẢN ĐÃ ĐƯỢC KÝ DUYỆT & PHÁT HÀNH CHÍNH THỨC!'
                                    : 'ĐƠN ĐÃ ĐƯỢC PHÊ DUYỆT (CHƯA CÓ TỆP ĐÍNH KÈM)'}
                              </div>
                              <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-success)', marginTop: 2 }}>
                                {req.schoolBoardNotes || req.documentRequest?.staffEndorsement || req.documentRequest?.digitalSignatureInfo || 'Đã hoàn tất xử lý.'}
                              </div>
                            </div>
                          </div>

                          {req.documentRequest?.issuedDocumentUrl?.includes('/download-document') && (
                            <button
                              type="button"
                              className="btn btn--primary"
                              onClick={() => handleDownload(req)}
                              style={{
                                fontSize: 'var(--type-helper)',
                                padding: '8px 14px',
                                backgroundColor: '#16A34A',
                                borderColor: '#1E293B',
                                display: 'inline-flex',
                                alignItems: 'center',
                                gap: 6,
                              }}
                            >
                              <Download size={15} /> Tải văn bản điện tử
                            </button>
                          )}
                        </div>

                        {req.documentRequest?.issuedDocumentUrl && !req.documentRequest.issuedDocumentUrl.includes('/download-document') && (
                          <div>
                            <div style={{ fontSize: 'var(--type-helper)', fontWeight: 800, color: 'var(--text-success)', marginBottom: 4 }}>
                              Tệp văn bản chính thức / kết quả từ Nhà trường:
                            </div>
                            <AttachmentViewer url={req.documentRequest.issuedDocumentUrl} />
                          </div>
                        )}
                      </div>
                    )}

                    {/* Hộp lý do Từ chối */}
                    {req.status === 'Rejected' && (
                      <div
                        style={{
                          marginTop: 16,
                          backgroundColor: '#FEF2F2',
                          border: '1.5px solid #FCA5A5',
                          borderRadius: 12,
                          padding: 14,
                        }}
                      >
                        <div style={{ fontWeight: 800, color: 'var(--text-error)', fontSize: 'var(--type-helper)', marginBottom: 2 }}>
                          LÝ DO KHÔNG ĐƯỢC PHÊ DUYỆT:
                        </div>
                        <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-error)' }}>
                          {req.schoolBoardNotes || req.reviewerNotes || 'Hồ sơ chưa đáp ứng tiêu chí xét duyệt của Ban Giám Hiệu.'}
                        </div>
                      </div>
                    )}
                  </div>
                );
              })}
            </div>
          )}

          <PaginationBar
            pageIndex={pageIndex}
            pageSize={pageSize}
            totalCount={totalCount}
            onPageChange={setPageIndex}
            onPageSizeChange={(s) => {
              setPageSize(s);
              setPageIndex(1);
            }}
            itemLabel="đơn đã gửi"
          />
        </div>
      )}

      {/* ======================================================== */}
      {/* TAB 2: TẠO ĐƠN XIN CHUYỂN LỚP                            */}
      {/* ======================================================== */}
      {activeTab === 'transfer' && (
        <div
          style={{
            backgroundColor: '#FFFFFF',
            borderRadius: 16,
            border: 'var(--border-subtle)',
            boxShadow: 'var(--shadow-soft)',
            padding: 28,
          }}
        >
          <div style={{ display: 'flex', alignItems: 'center', gap: 10, marginBottom: 18 }}>
            <span style={{ fontSize: 'var(--type-display)' }}>🏫</span>
            <div>
              <h2 style={{ fontSize: 'var(--type-heading-2)', fontWeight: 800, color: 'var(--text-primary)', margin: 0 }}>
                Lập đơn xin chuyển lớp học
              </h2>
              <p style={{ margin: 0, color: 'var(--text-secondary)', fontSize: 'var(--type-helper)' }}>
                Đơn sẽ được bộ phận Giáo vụ kiểm tra sĩ số, điều kiện lớp học và trình Ban Giám Hiệu phê duyệt.
              </p>
            </div>
          </div>

          {/* Cảnh báo nếu đã có đơn chuyển lớp đang chờ xử lý */}
          {hasPendingTransfer && (
            <div
              style={{
                backgroundColor: '#FEF2F2',
                border: '1.5px solid #FCA5A5',
                borderRadius: 12,
                padding: '14px 18px',
                marginBottom: 20,
              }}
            >
              <div style={{ fontWeight: 800, color: 'var(--text-error)', fontSize: 'var(--type-helper)', display: 'flex', alignItems: 'center', gap: 8 }}>
                <AlertCircle size={18} /> Đang có đơn xin chuyển lớp chờ xử lý
              </div>
              <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-error)', marginTop: 4 }}>
                Học sinh này hiện đang có 1 đơn xin chuyển lớp đang trong quá trình xét duyệt. Theo quy định, mỗi học sinh chỉ được có 1 yêu cầu chuyển lớp hoạt động tại một thời điểm. Quý phụ huynh vui lòng chờ đơn hiện tại được giải quyết xong hoặc hủy đơn trước khi nộp đơn mới.
              </div>
            </div>
          )}

          {/* Card học sinh đang chọn */}
          <div
            style={{
              backgroundColor: '#ECFDF5',
              border: '1.5px solid #86EFAC',
              borderRadius: 12,
              padding: '12px 18px',
              display: 'flex',
              justifyContent: 'space-between',
              alignItems: 'center',
              flexWrap: 'wrap',
              gap: 12,
              marginBottom: 20,
            }}
          >
            <div>
              <span style={{ fontSize: 'var(--type-helper)', fontWeight: 800, color: 'var(--text-success)' }}>HỌC SINH ĐANG CHỌN:</span>
              <div style={{ fontWeight: 800, fontSize: 'var(--type-body)', color: 'var(--text-success)' }}>
                {activeChild?.fullName || 'Chưa chọn học sinh'} (Mã: {activeChild?.studentCode})
              </div>
            </div>
            <div style={{ textAlign: 'right' }}>
              <span style={{ fontSize: 'var(--type-helper)', fontWeight: 800, color: 'var(--text-success)' }}>LỚP HIỆN TẠI:</span>
              <div style={{ fontWeight: 800, fontSize: 'var(--type-body)', color: 'var(--text-success)' }}>
                {activeChild?.currentClassName || 'Chưa phân lớp'}
              </div>
            </div>
          </div>

          <form noValidate onSubmit={handleSubmitTransfer} style={{ display: 'flex', flexDirection: 'column', gap: 18 }}>
            <div>
              <label style={{ display: 'block', fontWeight: 700, fontSize: 'var(--type-helper)', marginBottom: 6 }}>
                Chọn lớp muốn chuyển tới: <span style={{ color: 'var(--text-error)' }}>*</span>
              </label>
              <CustomSelect
                className="input"
                style={{
                  width: '100%',
                  borderRadius: 10,
                  padding: '10px 14px',
                  fontSize: 'var(--type-helper)',
                  fontWeight: 600,
                  borderColor: fieldErrors.targetClassId ? 'var(--text-error)' : undefined,
                }}
                value={targetClassId}
                onChange={(e) => {
                  setTargetClassId(Number(e.target.value));
                  if (fieldErrors.targetClassId) setFieldErrors((prev) => ({ ...prev, targetClassId: undefined }));
                }}
                aria-invalid={Boolean(fieldErrors.targetClassId)}
                required
                disabled={hasPendingTransfer}
              >
                <option value="">-- Chọn lớp mục tiêu (Cùng Khối) --</option>
                {availableTargetClasses.map((c) => {
                  const enrolled = c.enrolledStudentsCount ?? c.enrolledCount ?? 0;
                  const isFull = enrolled >= c.capacity;
                  return (
                    <option key={c.id} value={c.id} disabled={isFull}>
                      {c.className} — Khối {c.grade} ({enrolled}/{c.capacity} học sinh){isFull ? ' - [ĐÃ ĐỦ SĨ SỐ - KHÔNG THỂ CHỌN]' : ` (Còn ${c.capacity - enrolled} chỗ)`}
                    </option>
                  );
                })}
              </CustomSelect>
              {fieldErrors.targetClassId && (
                <div role="alert" style={{ marginTop: 6, fontSize: 'var(--type-helper)', fontWeight: 600, color: 'var(--text-error)' }}>
                  {fieldErrors.targetClassId}
                </div>
              )}
              <div style={{ display: 'flex', alignItems: 'center', gap: 6, marginTop: 6, fontSize: 'var(--type-helper)', color: 'var(--text-link)' }}>
                <span>ℹ️</span>
                <span>
                  Quy định chuyển lớp: <strong>Chỉ chuyển trong cùng khối {currentChildGrade ? `(Khối ${currentChildGrade})` : ''}</strong>. Hệ thống đã tự động lọc các lớp phù hợp và sẽ kiểm tra sĩ số lớp tiếp nhận.
                </span>
              </div>
              {availableTargetClasses.length === 0 && (
                <div style={{ marginTop: 6, fontSize: 'var(--type-helper)', color: 'var(--text-error)', fontWeight: 600 }}>
                  ⚠️ Hiện không có lớp học nào khác cùng Khối {currentChildGrade ?? ''} để tiếp nhận chuyển lớp.
                </div>
              )}
            </div>

            <div>
              <label style={{ display: 'block', fontWeight: 700, fontSize: 'var(--type-helper)', marginBottom: 6 }}>
                Thời điểm mong muốn chuyển (nếu có):
              </label>
              <DateInput
                id="transfer-effective-date"
                inputStyle={{ width: '100%', borderRadius: 10, padding: '10px 14px', fontSize: 'var(--type-helper)' }}
                value={effectiveDate}
                onChange={(isoDate) => setEffectiveDate(isoDate)}
                onTextStateChange={setEffectiveDateTextState}
                min={transferDateBounds.minDate}
                max={transferDateBounds.maxDate}
                disabled={hasPendingTransfer}
                showError
              />
              <div style={{ fontSize: 'var(--type-helper)', color: transferDateBounds.isSchoolYearEnded ? 'var(--text-error)' : 'var(--text-secondary)', marginTop: 4 }}>
                {transferDateBounds.isSchoolYearEnded ? (
                  <>Năm học{transferDateBounds.schoolYearName ? ` ${transferDateBounds.schoolYearName}` : ''} đã kết thúc vào ngày {formatDDMMYYYY(transferDateBounds.schoolYearEndDate!)}. Vui lòng để trống ô này hoặc liên hệ Giáo vụ khi năm học mới được kích hoạt.</>
                ) : (
                  <>
                    (Mặc định là {transferDateBounds.defaultDate ? formatDDMMYYYY(transferDateBounds.defaultDate) : formatDDMMYYYY(getNextMondayIso())}
                    {transferDateBounds.schoolYearStartDate && transferDateBounds.schoolYearEndDate
                      ? `, chỉ được chọn trong năm học hiện tại (${formatDDMMYYYY(transferDateBounds.schoolYearStartDate)} - ${formatDDMMYYYY(transferDateBounds.schoolYearEndDate)})`
                      : ''}. Phụ huynh có thể thay đổi ngày khác hoặc bỏ trống nếu không yêu cầu ngày cụ thể; ngày chuyển chính thức sẽ do Ban Giám Hiệu ấn định).
                  </>
                )}
              </div>
            </div>

            <div>
              <label style={{ display: 'block', fontWeight: 700, fontSize: 'var(--type-helper)', marginBottom: 6 }}>
                Lý do xin chuyển lớp: <span style={{ color: 'var(--text-error)' }}>*</span>
              </label>
              <textarea
                data-dev-fill="Gia đình chuyển nơi ở sang quận khác, xin chuyển lớp để con được đưa đón cùng anh trai học cùng khối"
                className="input"
                style={{
                  width: '100%',
                  minHeight: 110,
                  borderRadius: 10,
                  padding: '12px 14px',
                  borderColor: fieldErrors.transferReason ? 'var(--text-error)' : undefined,
                }}
                value={transferReason}
                onChange={(e) => {
                  setTransferReason(e.target.value);
                  if (fieldErrors.transferReason) setFieldErrors((prev) => ({ ...prev, transferReason: undefined }));
                }}
                aria-invalid={Boolean(fieldErrors.transferReason)}
                placeholder="Vui lòng trình bày rõ lý do (ví dụ: thuận tiện đưa đón cùng anh/chị, chuyển đổi nơi cư trú, phù hợp định hướng phát triển của con...)"
                required
                disabled={hasPendingTransfer}
              />
              {fieldErrors.transferReason && (
                <div role="alert" style={{ marginTop: 6, fontSize: 'var(--type-helper)', fontWeight: 600, color: 'var(--text-error)' }}>
                  {fieldErrors.transferReason}
                </div>
              )}
            </div>

            <DirectFileUploader
              value={transferAttachment}
              onChange={setTransferAttachment}
              label="Tệp minh chứng đính kèm (nếu có):"
              hint="Tải ảnh giấy xác nhận nơi cư trú, đơn viết tay hoặc giấy tờ minh chứng để Giáo vụ thẩm định nhanh hơn."
            />

            <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 12, marginTop: 10 }}>
              <button
                type="button"
                className="btn btn--outline"
                onClick={() => setActiveTab('list')}
                disabled={submitting}
              >
                Quay lại
              </button>
              <button
                type="submit"
                className="btn btn--primary"
                disabled={submitting || hasPendingTransfer}
                style={{ display: 'inline-flex', alignItems: 'center', gap: 8, padding: '10px 24px', opacity: hasPendingTransfer ? 0.6 : 1 }}
              >
                <Send size={18} /> {submitting ? 'Đang gửi...' : 'Gửi đơn xin chuyển lớp'}
              </button>
            </div>
          </form>
        </div>
      )}

      {/* ======================================================== */}
      {/* TAB 3: TẠO ĐƠN XIN CẤP GIẤY TỜ                           */}
      {/* ======================================================== */}
      {activeTab === 'document' && (
        <div
          style={{
            backgroundColor: '#FFFFFF',
            borderRadius: 16,
            border: 'var(--border-subtle)',
            boxShadow: 'var(--shadow-soft)',
            padding: 28,
          }}
        >
          <div style={{ display: 'flex', alignItems: 'center', gap: 10, marginBottom: 18 }}>
            <span style={{ fontSize: 'var(--type-display)' }}>📑</span>
            <div>
              <h2 style={{ fontSize: 'var(--type-heading-2)', fontWeight: 800, color: 'var(--text-primary)', margin: 0 }}>
                Xin cấp giấy xác nhận / chứng nhận học sinh
              </h2>
              <p style={{ margin: 0, color: 'var(--text-secondary)', fontSize: 'var(--type-helper)' }}>
                Sau khi được Ban Giám Hiệu phê duyệt, văn bản sẽ được ký số điện tử và có thể tải trực tiếp về máy.
              </p>
            </div>
          </div>

          {/* Card học sinh */}
          <div
            style={{
              backgroundColor: '#FDF2F8',
              border: '1.5px solid #F9A8D4',
              borderRadius: 12,
              padding: '12px 18px',
              display: 'flex',
              justifyContent: 'space-between',
              alignItems: 'center',
              flexWrap: 'wrap',
              gap: 12,
              marginBottom: 20,
            }}
          >
            <div>
              <span style={{ fontSize: 'var(--type-helper)', fontWeight: 800, color: 'var(--text-on-fill)' }}>HỌC SINH ĐANG CHỌN:</span>
              <div style={{ fontWeight: 800, fontSize: 'var(--type-body)', color: 'var(--text-on-fill)' }}>
                {activeChild?.fullName || 'Chưa chọn học sinh'} (Mã: {activeChild?.studentCode})
              </div>
            </div>
            <div style={{ textAlign: 'right' }}>
              <span style={{ fontSize: 'var(--type-helper)', fontWeight: 800, color: 'var(--text-on-fill)' }}>LỚP HIỆN TẠI:</span>
              <div style={{ fontWeight: 800, fontSize: 'var(--type-body)', color: 'var(--text-on-fill)' }}>
                {activeChild?.currentClassName || 'Chưa phân lớp'}
              </div>
            </div>
          </div>

          {/* Cảnh báo nếu đã có đơn cùng loại đang chờ xử lý */}
          {hasPendingDocument && (
            <div
              style={{
                backgroundColor: '#FEF2F2',
                border: '1.5px solid #FCA5A5',
                borderRadius: 12,
                padding: '14px 18px',
                marginBottom: 20,
              }}
            >
              <div style={{ fontWeight: 800, color: 'var(--text-error)', fontSize: 'var(--type-helper)', display: 'flex', alignItems: 'center', gap: 8 }}>
                <AlertCircle size={18} /> Đang có đơn xin cấp cùng loại giấy tờ chờ xử lý
              </div>
              <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-error)', marginTop: 4 }}>
                Học sinh này hiện đang có đơn xin cấp "<strong>{documentType}</strong>" đang trong quá trình xét duyệt. Quý phụ huynh vui lòng chờ kết quả đơn trước đó hoặc chọn loại giấy tờ khác cần cấp.
              </div>
            </div>
          )}

          <form noValidate onSubmit={handleSubmitDocument} style={{ display: 'flex', flexDirection: 'column', gap: 18 }}>
            <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(280px, 1fr))', gap: 16 }}>
              <div>
                <label style={{ display: 'block', fontWeight: 700, fontSize: 'var(--type-helper)', marginBottom: 6 }}>
                  Loại giấy tờ / chứng nhận cần cấp: <span style={{ color: 'var(--text-error)' }}>*</span>
                </label>
                <CustomSelect
                  className="input"
                  style={{ width: '100%', borderRadius: 10, padding: '10px 14px', fontSize: 'var(--type-helper)', fontWeight: 600 }}
                  value={documentType}
                  onChange={(e) => setDocumentType(e.target.value)}
                  required
                >
                  <optgroup label="Thủ tục Giáo vụ tiếp nhận & phát hành trực tiếp">
                    <option value="Giấy xác nhận học sinh đang theo học">Giấy xác nhận học sinh đang theo học</option>
                    <option value="Bảng điểm rèn luyện & học tập">Bảng điểm rèn luyện & học tập</option>
                  </optgroup>
                  <optgroup label="Thủ tục Ban Giám Hiệu phê duyệt & ký số điện tử">
                    <option value="Bản sao Học bạ Tiểu học (có đóng dấu xác nhận của trường)">Bản sao Học bạ Tiểu học (có đóng dấu xác nhận của trường)</option>
                    <option value="Giấy xác nhận hoàn thành chương trình">Giấy xác nhận hoàn thành chương trình</option>
                    <option value="Đơn xin cấp lại / trích lục hồ sơ học tập">Đơn xin cấp lại / trích lục hồ sơ học tập</option>
                    <option value="Đơn xin phúc khảo bài kiểm tra định kỳ">Đơn xin phúc khảo bài kiểm tra định kỳ</option>
                    <option value="Đơn xin miễn, giảm các khoản đóng góp / hỗ trợ chi phí học tập">Đơn xin miễn, giảm các khoản đóng góp / hỗ trợ chi phí học tập</option>
                    <option value="Giấy xác nhận thuộc đối tượng miễn, giảm học phí / hỗ trợ chi phí học tập">Giấy xác nhận thuộc đối tượng miễn, giảm học phí / hỗ trợ chi phí học tập</option>
                  </optgroup>
                </CustomSelect>
              </div>
            </div>

            <div>
              <label style={{ display: 'block', fontWeight: 700, fontSize: 'var(--type-helper)', marginBottom: 6 }}>
                Mục đích sử dụng văn bản: <span style={{ color: 'var(--text-error)' }}>*</span>
              </label>
              <textarea
                className="input"
                style={{
                  width: '100%',
                  minHeight: 90,
                  borderRadius: 10,
                  padding: '12px 14px',
                  borderColor: fieldErrors.documentPurpose ? 'var(--text-error)' : undefined,
                }}
                value={documentPurpose}
                onChange={(e) => {
                  setDocumentPurpose(e.target.value);
                  if (fieldErrors.documentPurpose) setFieldErrors((prev) => ({ ...prev, documentPurpose: undefined }));
                }}
                aria-invalid={Boolean(fieldErrors.documentPurpose)}
                placeholder="Ví dụ: Bổ sung hồ sơ xin trợ cấp phúc lợi tại cơ quan phụ huynh, làm thẻ xe buýt học sinh..."
                required
              />
              {fieldErrors.documentPurpose && (
                <div role="alert" style={{ marginTop: 6, fontSize: 'var(--type-helper)', fontWeight: 600, color: 'var(--text-error)' }}>
                  {fieldErrors.documentPurpose}
                </div>
              )}
            </div>

            <DirectFileUploader
              value={documentAttachment}
              onChange={setDocumentAttachment}
              label="Tệp đính kèm liên quan (Ảnh mẫu giấy tờ/Tài liệu tham chiếu nếu có):"
              hint="Tải biểu mẫu yêu cầu của cơ quan công tác hoặc tài liệu cần nhà trường xác nhận đóng dấu."
            />

            <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 12, marginTop: 10 }}>
              <button
                type="button"
                className="btn btn--outline"
                onClick={() => setActiveTab('list')}
                disabled={submitting}
              >
                Quay lại
              </button>
              <button
                type="submit"
                className="btn btn--primary"
                disabled={submitting || hasPendingDocument}
                style={{
                  display: 'inline-flex',
                  alignItems: 'center',
                  gap: 8,
                  padding: '10px 24px',
                  opacity: hasPendingDocument ? 0.6 : 1,
                }}
              >
                <Send size={18} /> {submitting ? 'Đang gửi...' : 'Gửi đơn xin cấp giấy tờ'}
              </button>
            </div>
          </form>
        </div>
      )}

      {/* ======================================================== */}
      {/* TAB 4: TẠO LOẠI ĐƠN KHÁC / KIẾN NGHỊ                      */}
      {/* ======================================================== */}
      {activeTab === 'other' && (
        <div
          style={{
            backgroundColor: '#FFFFFF',
            borderRadius: 16,
            border: 'var(--border-subtle)',
            boxShadow: 'var(--shadow-soft)',
            padding: 28,
          }}
        >
          <div style={{ display: 'flex', alignItems: 'center', gap: 10, marginBottom: 18 }}>
            <span style={{ fontSize: 'var(--type-display)' }}>📝</span>
            <div>
              <h2 style={{ fontSize: 'var(--type-heading-2)', fontWeight: 800, color: 'var(--text-primary)', margin: 0 }}>
                Gửi Loại Đơn Khác / Kiến Nghị
              </h2>
              <p style={{ margin: 0, color: 'var(--text-secondary)', fontSize: 'var(--type-helper)' }}>
                Dành cho các đề xuất, kiến nghị hoặc thủ tục ngoài danh mục chuyển lớp và cấp giấy tờ thông thường. Giáo vụ sẽ tiếp nhận phân loại và giải quyết trực tiếp hoặc trình Ban Giám Hiệu xem xét.
              </p>
            </div>
          </div>

          <div
            style={{
              backgroundColor: '#EDE9FE',
              border: '1.5px solid #C4B5FD',
              borderRadius: 12,
              padding: '12px 18px',
              display: 'flex',
              justifyContent: 'space-between',
              alignItems: 'center',
              flexWrap: 'wrap',
              gap: 12,
              marginBottom: 20,
            }}
          >
            <div>
              <span style={{ fontSize: 'var(--type-helper)', fontWeight: 800, color: 'var(--text-link)' }}>HỌC SINH ĐANG CHỌN:</span>
              <div style={{ fontWeight: 800, fontSize: 'var(--type-body)', color: 'var(--text-link)' }}>
                {activeChild?.fullName || 'Chưa chọn học sinh'} (Mã: {activeChild?.studentCode})
              </div>
            </div>
            <div style={{ textAlign: 'right' }}>
              <span style={{ fontSize: 'var(--type-helper)', fontWeight: 800, color: 'var(--text-link)' }}>LỚP HIỆN TẠI:</span>
              <div style={{ fontWeight: 800, fontSize: 'var(--type-body)', color: 'var(--text-link)' }}>
                {activeChild?.currentClassName || 'Chưa phân lớp'}
              </div>
            </div>
          </div>

          <form noValidate onSubmit={handleSubmitOther} style={{ display: 'flex', flexDirection: 'column', gap: 18 }}>
            <div>
              <label style={{ display: 'block', fontWeight: 700, fontSize: 'var(--type-helper)', marginBottom: 6 }}>
                Tiêu đề / Tên loại đơn: <span style={{ color: 'var(--text-error)' }}>*</span>
              </label>
              <input
                type="text"
                className="input"
                style={{
                  width: '100%',
                  borderRadius: 10,
                  padding: '10px 14px',
                  fontSize: 'var(--type-helper)',
                  borderColor: fieldErrors.otherTitle ? 'var(--text-error)' : undefined,
                }}
                value={otherTitle}
                onChange={(e) => {
                  setOtherTitle(e.target.value);
                  if (fieldErrors.otherTitle) setFieldErrors((prev) => ({ ...prev, otherTitle: undefined }));
                }}
                aria-invalid={Boolean(fieldErrors.otherTitle)}
                placeholder="Ví dụ: Đơn xin bảo lưu kết quả học tập, Đơn xin đón muộn định kỳ, Kiến nghị..."
                maxLength={150}
                required
              />
              {fieldErrors.otherTitle && (
                <div role="alert" style={{ marginTop: 6, fontSize: 'var(--type-helper)', fontWeight: 600, color: 'var(--text-error)' }}>
                  {fieldErrors.otherTitle}
                </div>
              )}
            </div>

            <div>
              <label style={{ display: 'block', fontWeight: 700, fontSize: 'var(--type-helper)', marginBottom: 6 }}>
                Nội dung chi tiết / Lý do trình bày: <span style={{ color: 'var(--text-error)' }}>*</span>
              </label>
              <textarea
                data-dev-fill="Gia đình đề nghị nhà trường cho phép đón con muộn 30 phút vào thứ Năm hằng tuần do lịch làm việc của bố mẹ"
                className="input"
                style={{
                  width: '100%',
                  minHeight: 110,
                  borderRadius: 10,
                  padding: '12px 14px',
                  borderColor: fieldErrors.otherContent ? 'var(--text-error)' : undefined,
                }}
                value={otherContent}
                onChange={(e) => {
                  setOtherContent(e.target.value);
                  if (fieldErrors.otherContent) setFieldErrors((prev) => ({ ...prev, otherContent: undefined }));
                }}
                aria-invalid={Boolean(fieldErrors.otherContent)}
                placeholder="Trình bày cụ thể nội dung đề nghị của gia đình (tối thiểu 5 ký tự)..."
                maxLength={1000}
                required
              />
              {fieldErrors.otherContent && (
                <div role="alert" style={{ marginTop: 6, fontSize: 'var(--type-helper)', fontWeight: 600, color: 'var(--text-error)' }}>
                  {fieldErrors.otherContent}
                </div>
              )}
            </div>

            <DirectFileUploader
              value={otherAttachment}
              onChange={setOtherAttachment}
              label="Tệp minh chứng / Đơn viết tay đính kèm (nếu có):"
              hint="Định dạng hỗ trợ: PDF, JPG, PNG (tối đa 10MB)."
            />

            <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 12, marginTop: 10 }}>
              <button type="button" className="btn btn--outline" onClick={() => setActiveTab('list')} disabled={submitting}>
                Quay lại
              </button>
              <button
                type="submit"
                className="btn btn--primary"
                disabled={submitting}
                style={{ display: 'inline-flex', alignItems: 'center', gap: 8, padding: '10px 24px' }}
              >
                <Send size={18} /> {submitting ? 'Đang gửi...' : 'Gửi đơn khác'}
              </button>
            </div>
          </form>
        </div>
      )}

      {/* Modal nộp lại hồ sơ khi có yêu cầu Amendment */}
      <ResubmitModal
        open={resubmitOpen}
        onClose={() => setResubmitOpen(false)}
        request={selectedRequestForResubmit}
        onSuccess={fetchMyRequests}
      />

      {/* Modal xem lịch sử tiến trình đơn */}
      <RequestHistoryModal
        isOpen={historyModalOpen}
        onClose={() => setHistoryModalOpen(false)}
        requestId={selectedHistoryRequest?.id ?? 0}
        requestNumber={selectedHistoryRequest?.requestNumber ?? ''}
      />
    </div>
  );
}
