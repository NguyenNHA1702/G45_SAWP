import { useState, useEffect, useCallback } from 'react';
import { useConfirm } from '../../contexts/ConfirmContext';
import {
  AlertCircle,
  CheckCircle2,
  Clock,
  Download,
  FileCheck,
  History,
  Info,
  RefreshCw,
  Search,
  UserCheck,
  XCircle,
} from 'lucide-react';
import toast from 'react-hot-toast';
import { administrativeRequestApi } from '../../services/implementations/administrativeRequestApi';
import { classApi } from '../../services/implementations/classApi';
import { StaffReviewTransferModal } from '../../components/requests/StaffReviewTransferModal';
import { StaffReviewDocumentModal } from '../../components/requests/StaffReviewDocumentModal';
import { RequestHistoryModal } from '../../components/requests/RequestHistoryModal';
import { PaginationBar } from '../../components/common/PaginationBar';
import { openProtectedFile } from '../../utils/fileViewer';
import { formatDDMMYYYY, formatDDMMYYYYHHMM, schoolNow } from '../../utils/date';
import type { AdministrativeRequestStats, AdministrativeRequestSummary } from '../../types/request.types';
import type { SchoolYearDto } from '../../types/class.types';
import { CustomSelect } from '../../components/common/CustomSelect';

/** Cuts a long text after three lines (the whole text is in the cell's tooltip and in the review dialog). */
const THREE_LINES_STYLE = {
  display: '-webkit-box',
  WebkitLineClamp: 3,
  WebkitBoxOrient: 'vertical' as const,
  overflow: 'hidden',
};

export default function AdminRequestsManagementPage() {
  // The app's confirmation dialog, in place of the browser's window.confirm
  const confirm = useConfirm();
  const [requests, setRequests] = useState<AdministrativeRequestSummary[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [pageIndex, setPageIndex] = useState(1);
  const [pageSize, setPageSize] = useState(15);
  const [serverStats, setServerStats] = useState<AdministrativeRequestStats | null>(null);
  const [loading, setLoading] = useState(false);
  const [executingId, setExecutingId] = useState<number | null>(null);

  // Filters
  const [searchTerm, setSearchTerm] = useState('');
  const [debouncedSearch, setDebouncedSearch] = useState('');
  const [typeFilter, setTypeFilter] = useState<string>('ALL');
  const [statusFilter, setStatusFilter] = useState<string>('ALL');

  // Modals
  const [selectedTransferReq, setSelectedTransferReq] = useState<AdministrativeRequestSummary | null>(null);
  const [transferModalOpen, setTransferModalOpen] = useState(false);

  const [selectedDocReq, setSelectedDocReq] = useState<AdministrativeRequestSummary | null>(null);
  const [docModalOpen, setDocModalOpen] = useState(false);

  const [selectedHistoryRequest, setSelectedHistoryRequest] = useState<{ id: number; requestNumber: string } | null>(null);
  const [historyModalOpen, setHistoryModalOpen] = useState(false);
  const [activeSchoolYear, setActiveSchoolYear] = useState<SchoolYearDto | null>(null);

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

  useEffect(() => {
    const timer = window.setTimeout(() => {
      setDebouncedSearch(searchTerm);
      setPageIndex(1);
    }, 300);
    return () => window.clearTimeout(timer);
  }, [searchTerm]);

  const fetchRequests = useCallback(async () => {
    try {
      setLoading(true);
      const res = await administrativeRequestApi.getOfficeRequestsPaged({
        requestType: typeFilter,
        status: statusFilter,
        search: debouncedSearch || undefined,
        pageIndex,
        pageSize,
      });
      if (res.success && res.data) {
        setRequests(res.data.items);
        setTotalCount(res.data.totalCount);
        setServerStats(res.data.stats);
      }
    } catch {
      toast.error('Không thể tải danh sách đơn hành chính.');
    } finally {
      setLoading(false);
    }
  }, [typeFilter, statusFilter, debouncedSearch, pageIndex, pageSize]);

  useEffect(() => {
    fetchRequests();
  }, [fetchRequests]);

  const isBeforeEffectiveDate = (effectiveDate?: string): boolean => {
    if (!effectiveDate) return false;
    const effDay = effectiveDate.slice(0, 10);
    const now = schoolNow();
    const todayStr = `${now.getFullYear()}-${String(now.getMonth() + 1).padStart(2, '0')}-${String(now.getDate()).padStart(2, '0')}`;
    return effDay > todayStr;
  };

  // Thực thi chuyển lớp (chỉ cho phép khi đã đến ngày hiệu lực)
  const handleExecuteTransfer = async (req: AdministrativeRequestSummary) => {
    if (isBeforeEffectiveDate(req.classTransfer?.effectiveDate)) {
      const effDateStr = req.classTransfer?.effectiveDate
        ? formatDDMMYYYY(req.classTransfer.effectiveDate)
        : '';
      toast.error(`Chưa đến ngày hiệu lực chuyển lớp (${effDateStr}).`);
      return;
    }

    const confirmMsg = `Xác nhận thực thi chuyển lớp cho học sinh ${req.studentName} sang lớp ${req.classTransfer?.toClassName}? Hệ thống sẽ tự động gán lớp mới và hoàn tất hồ sơ.`;
    if (!(await confirm({ title: 'Thực thi chuyển lớp', body: confirmMsg, confirmText: 'Thực thi chuyển lớp' }))) {
      return;
    }

    try {
      setExecutingId(req.id);
      const res = await administrativeRequestApi.executeClassTransfer(req.id);
      if (res.success) {
        toast.success(res.message || 'Đã áp dụng chuyển lớp thành công cho học sinh!');
        fetchRequests();
      } else {
        toast.error(res.errors?.[0] || res.message || 'Không thể thực thi chuyển lớp');
      }
    } catch (err: any) {
      const errorMsg =
        err?.response?.data?.errors?.[0] ||
        err?.response?.data?.message ||
        err?.message ||
        'Đã xảy ra lỗi khi thực thi chuyển lớp.';
      toast.error(errorMsg);
    } finally {
      setExecutingId(null);
    }
  };

  /** Nút thực thi chuyển lớp (khóa với trạng thái chờ hiệu lực nếu chưa đến ngày hiệu lực). */
  const renderExecuteTransferButton = (req: AdministrativeRequestSummary, compact = false) => {
    const lockedByEffectiveDate = isBeforeEffectiveDate(req.classTransfer?.effectiveDate);
    const sharedLayoutStyle = {
      fontSize: 'var(--type-helper)',
      fontWeight: 700,
      padding: compact ? '6px 12px' : '6px 11px',
      borderRadius: compact ? undefined : 8,
      boxShadow: 'none',
      display: 'inline-flex',
      alignItems: 'center',
      justifyContent: 'center',
      gap: 5,
      whiteSpace: 'normal' as const,
      maxWidth: '100%',
      textAlign: 'center' as const,
      lineHeight: 1.3,
    };

    return (
      <button
        type="button"
        className={`${lockedByEffectiveDate ? 'btn btn--outline' : 'btn btn--primary'}${compact ? ' btn--sm' : ''}`}
        disabled={executingId === req.id || lockedByEffectiveDate}
        onClick={() => handleExecuteTransfer(req)}
        title={
          lockedByEffectiveDate
            ? `Chỉ được áp dụng chuyển lớp từ ngày hiệu lực ${formatDDMMYYYY(req.classTransfer?.effectiveDate)}`
            : undefined
        }
        style={
          lockedByEffectiveDate
            ? {
                ...sharedLayoutStyle,
                backgroundColor: '#F1F5F9',
                borderColor: 'var(--color-input-border)',
                color: 'var(--text-secondary)',
                cursor: 'not-allowed',
                opacity: 1,
              }
            : {
                ...sharedLayoutStyle,
                backgroundColor: '#15803D',
                borderColor: '#166534',
                cursor: executingId === req.id ? 'not-allowed' : 'pointer',
              }
        }
      >
        {lockedByEffectiveDate ? (
          <Clock size={13} style={{ flexShrink: 0 }} />
        ) : (
          <UserCheck size={13} style={{ flexShrink: 0 }} />
        )}
        <span>
          {executingId === req.id
            ? 'Đang thực thi...'
            : lockedByEffectiveDate
              ? `Chờ hiệu lực (${formatDDMMYYYY(req.classTransfer?.effectiveDate)})`
              : 'Áp dụng chuyển lớp'}
        </span>
      </button>
    );
  };

  // Tải văn bản phát hành
  const handleDownloadDoc = async (req: AdministrativeRequestSummary) => {
    const issuedUrl = req.documentRequest?.issuedDocumentUrl;
    if (!issuedUrl) {
      toast.error('Đơn này chưa có tệp văn bản đính kèm.');
      return;
    }
    if (!issuedUrl.includes('/download-document')) {
      const ok = await openProtectedFile(issuedUrl, true);
      if (ok) {
        toast.success('Đã tải văn bản chính thức thành công!');
      }
      return;
    }
    try {
      const fileName = `Giay_Xac_Nhan_${req.studentCode || 'HS'}_${req.requestNumber}.doc`;
      await administrativeRequestApi.downloadIssuedDocument(req.id, fileName);
      toast.success('Đã tải văn bản chính thức thành công!');
    } catch {
      toast.error('Không thể tải văn bản. Vui lòng thử lại sau.');
    }
  };

  // Thống kê nhanh (server-aggregated across all pages)
  const stats = {
    total: serverStats?.totalCount ?? totalCount,
    submitted: serverStats?.submittedCount ?? 0,
    amendment: serverStats?.needMoreInfoCount ?? 0,
    underReview: serverStats?.underReviewCount ?? 0,
    pendingExecution: serverStats?.pendingExecutionCount ?? 0,
    completed: (serverStats?.completedCount ?? 0) + Math.max(0, (serverStats?.approvedCount ?? 0) - (serverStats?.pendingExecutionCount ?? 0)),
  };

  const filteredRequests = requests;

  return (
    <div style={{ maxWidth: 1200, margin: '0 auto', padding: '16px 20px 48px' }}>
      {/* Header bar */}
      <div
        style={{
          display: 'flex',
          justifyContent: 'space-between',
          alignItems: 'center',
          flexWrap: 'wrap',
          gap: 16,
          marginBottom: 20,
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
                backgroundColor: '#DCFCE7',
                color: 'var(--text-success)',
                borderRadius: 12,
                border: 'var(--border-subtle)',
                boxShadow: 'var(--shadow-soft)',
              }}
            >
              📑
            </span>
            Xử Lý Đơn Hành Chính (Giáo Vụ)
          </h1>
          <p style={{ margin: 0, color: 'var(--text-secondary)', fontSize: 'var(--type-helper)' }}>
            Thẩm định hồ sơ học sinh, kiểm tra sĩ số, soạn dự thảo văn bản và đề xuất Ban Giám Hiệu phê duyệt.
          </p>
        </div>

        <button
          type="button"
          className="btn btn--outline"
          onClick={fetchRequests}
          disabled={loading}
          style={{ display: 'inline-flex', alignItems: 'center', gap: 6, padding: '8px 16px' }}
        >
          <RefreshCw size={15} className={loading ? 'animate-spin' : ''} /> Tải lại dữ liệu
        </button>
      </div>

      {/* Stats Widgets */}
      <div
        style={{
          display: 'grid',
          gridTemplateColumns: 'repeat(auto-fit, minmax(170px, 1fr))',
          gap: 12,
          marginBottom: 24,
        }}
      >
        <div
          style={{
            backgroundColor: '#FFFFFF',
            border: 'var(--border-subtle)',
            borderRadius: 14,
            padding: 14,
            boxShadow: 'var(--shadow-soft)',
          }}
        >
          <div style={{ fontSize: 'var(--type-helper)', fontWeight: 700, color: 'var(--text-secondary)' }}>TỔNG SỐ ĐƠN</div>
          <div style={{ fontSize: 'var(--type-display)', fontWeight: 900, color: 'var(--text-primary)', marginTop: 2 }}>
            {stats.total}
          </div>
        </div>

        <div
          style={{
            backgroundColor: '#EFF6FF',
            border: 'var(--border-subtle)',
            borderRadius: 14,
            padding: 14,
            boxShadow: 'var(--shadow-soft)',
          }}
        >
          <div style={{ fontSize: 'var(--type-helper)', fontWeight: 700, color: 'var(--text-link)' }}>CHỜ THẨM ĐỊNH</div>
          <div style={{ fontSize: 'var(--type-display)', fontWeight: 900, color: 'var(--text-link)', marginTop: 2 }}>
            {stats.submitted}
          </div>
        </div>

        <div
          style={{
            backgroundColor: '#FEF3C7',
            border: 'var(--border-subtle)',
            borderRadius: 14,
            padding: 14,
            boxShadow: 'var(--shadow-soft)',
          }}
        >
          <div style={{ fontSize: 'var(--type-helper)', fontWeight: 700, color: 'var(--text-warning)' }}>CẦN BỔ SUNG</div>
          <div style={{ fontSize: 'var(--type-display)', fontWeight: 900, color: 'var(--text-warning)', marginTop: 2 }}>
            {stats.amendment}
          </div>
        </div>

        <div
          style={{
            backgroundColor: '#F3E8FF',
            border: 'var(--border-subtle)',
            borderRadius: 14,
            padding: 14,
            boxShadow: 'var(--shadow-soft)',
          }}
        >
          <div style={{ fontSize: 'var(--type-helper)', fontWeight: 700, color: 'var(--text-link)' }}>ĐANG TRÌNH BGH</div>
          <div style={{ fontSize: 'var(--type-display)', fontWeight: 900, color: 'var(--text-link)', marginTop: 2 }}>
            {stats.underReview}
          </div>
        </div>

        <div
          style={{
            backgroundColor: '#D1FAE5',
            border: 'var(--border-subtle)',
            borderRadius: 14,
            padding: 14,
            boxShadow: 'var(--shadow-soft)',
          }}
        >
          <div style={{ fontSize: 'var(--type-helper)', fontWeight: 700, color: 'var(--text-success)' }}>CHỜ THỰC THI CHUYỂN</div>
          <div style={{ fontSize: 'var(--type-display)', fontWeight: 900, color: 'var(--text-success)', marginTop: 2 }}>
            {stats.pendingExecution}
          </div>
        </div>
      </div>

      {/* Filter and Search Bar */}
      <div
        style={{
          backgroundColor: '#FFFFFF',
          borderRadius: 16,
          border: 'var(--border-subtle)',
          boxShadow: 'var(--shadow-soft)',
          padding: 16,
          marginBottom: 20,
          display: 'flex',
          flexWrap: 'wrap',
          gap: 12,
          alignItems: 'center',
        }}
      >
        {/* Search */}
        <div style={{ flex: '1 1 280px', position: 'relative' }}>
          <input
            type="text"
            className="input"
            style={{ width: '100%', borderRadius: 10, padding: '10px 12px 10px 38px', fontSize: 'var(--type-helper)' }}
            placeholder="Tìm theo tên học sinh, mã đơn, phụ huynh..."
            value={searchTerm}
            onChange={(e) => setSearchTerm(e.target.value)}
          />
          <Search size={16} color="#64748B" style={{ position: 'absolute', left: 12, top: 12 }} />
        </div>

        {/* Filter Type */}
        <div style={{ minWidth: 160 }}>
          <CustomSelect
            className="input"
            style={{ width: '100%', borderRadius: 10, padding: '9px 12px', fontSize: 'var(--type-helper)', fontWeight: 600 }}
            value={typeFilter}
            onChange={(e) => setTypeFilter(e.target.value)}
          >
            <option value="ALL">Tất cả loại đơn</option>
            <option value="ClassTransfer">Đơn xin chuyển lớp</option>
            <option value="Document">Đơn xin cấp giấy tờ</option>
            <option value="Other">Loại đơn khác</option>
          </CustomSelect>
        </div>

        {/* Filter Status */}
        <div style={{ minWidth: 190 }}>
          <CustomSelect
            className="input"
            style={{ width: '100%', borderRadius: 10, padding: '9px 12px', fontSize: 'var(--type-helper)', fontWeight: 600 }}
            value={statusFilter}
            onChange={(e) => setStatusFilter(e.target.value)}
          >
            <option value="ALL">Tất cả trạng thái</option>
            <option value="Submitted">Chờ thẩm định</option>
            <option value="ReturnedToStaff">BGH yêu cầu trình lại</option>
            <option value="AMENDMENT">Yêu cầu bổ sung hồ sơ</option>
            <option value="UnderReview">Đang trình BGH duyệt</option>
            <option value="PENDING_EXECUTION">BGH đã duyệt (Chờ thực thi)</option>
            <option value="Approved">Đã hoàn tất</option>
            <option value="Rejected">Không phê duyệt</option>
          </CustomSelect>
        </div>
      </div>

      {/* Mobile Card List (<= 768px) */}
      <div className="mobile-card-list" style={{ marginBottom: 14 }}>
        {loading ? (
          <div className="mobile-item-card" style={{ textAlign: 'center', color: 'var(--text-secondary)', fontWeight: 600 }}>
            ⏳ Đang tải danh sách đơn hành chính...
          </div>
        ) : filteredRequests.length === 0 ? (
          <div className="mobile-item-card" style={{ textAlign: 'center', color: 'var(--text-secondary)' }}>
            Không có đơn hành chính nào phù hợp với bộ lọc hiện tại.
          </div>
        ) : (
          filteredRequests.map((req) => {
            const isTransfer = req.requestType === 'ClassTransfer';
            const isOther = req.requestType === 'Other';
            const isPendingExecution =
              isTransfer && !!req.schoolBoardApprovedAt && !req.classTransfer?.isExecuted;
            return (
              <div
                key={req.id}
                className="mobile-item-card request-card-hover"
                style={{ backgroundColor: isPendingExecution ? '#F0FDF4' : '#FFFFFF' }}
              >
                <div className="mobile-item-card__head">
                  <div style={{ minWidth: 0 }}>
                    <div style={{ fontWeight: 800, fontSize: 'var(--type-helper)', color: 'var(--text-primary)' }}>{req.requestNumber}</div>
                    <div style={{ fontWeight: 800, fontSize: 'var(--type-body)', color: 'var(--text-primary)' }}>{req.studentName}</div>
                  </div>
                  <span
                    style={{
                      padding: '2px 8px',
                      borderRadius: 6,
                      fontSize: 'var(--type-helper)',
                      fontWeight: 800,
                      backgroundColor: isTransfer ? '#D1FAE5' : isOther ? '#FEF3C7' : '#FCE7F3',
                      color: isTransfer ? 'var(--text-success)' : isOther ? 'var(--text-warning)' : 'var(--text-on-fill)',
                      border: '1px solid var(--color-input-border)',
                      flexShrink: 0,
                    }}
                  >
                    {isTransfer ? 'Chuyển Lớp' : isOther ? 'Loại Đơn Khác' : 'Cấp Giấy Tờ'}
                  </span>
                </div>
                <div className="mobile-item-card__meta">
                  <span>{formatDDMMYYYYHHMM(req.submissionDate)}</span>
                  <span>•</span>
                  <span>Mã: <strong>{req.studentCode}</strong></span>
                  <span>•</span>
                  <span>Lớp: <strong>{req.currentClassName || 'Chưa xếp'}</strong></span>
                </div>
                <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
                  PH: <strong>{req.requesterName}</strong>
                </div>
                {isTransfer && req.classTransfer && (
                  <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-primary)' }}>
                    Xin chuyển sang: <strong style={{ color: 'var(--text-success)' }}>{req.classTransfer.toClassName}</strong>
                    {req.classTransfer.effectiveDate && (
                      <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-warning)', fontWeight: 700 }}>
                        Hiệu lực: {formatDDMMYYYY(req.classTransfer.effectiveDate)}
                      </div>
                    )}
                    <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>Lý do: &quot;{req.classTransfer.transferReason}&quot;</div>
                  </div>
                )}
                {!isTransfer && req.documentRequest && (
                  <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-primary)' }}>
                    <strong>{req.documentRequest.documentType}</strong>
                    <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
                      {isOther ? 'Nội dung:' : 'Mục đích:'} &quot;{req.documentRequest.purpose}&quot;
                    </div>
                  </div>
                )}
                <div className="mobile-item-card__foot">
                  <button
                    type="button"
                    className="btn btn--secondary btn--sm"
                    onClick={() => {
                      setSelectedHistoryRequest({ id: req.id, requestNumber: req.requestNumber });
                      setHistoryModalOpen(true);
                    }}
                  >
                    <History size={13} /> Lịch sử
                  </button>
                  {isPendingExecution ? (
                    renderExecuteTransferButton(req, true)
                  ) : req.status === 'Submitted' || req.status === 'ReturnedToStaff' || req.status === 'NeedMoreInfo' || req.requiresAmendment ? (
                    <button
                      type="button"
                      className="btn btn--primary btn--sm"
                      onClick={() => {
                        if (isTransfer) {
                          setSelectedTransferReq(req);
                          setTransferModalOpen(true);
                        } else {
                          setSelectedDocReq(req);
                          setDocModalOpen(true);
                        }
                      }}
                    >
                      <FileCheck size={13} /> {req.requiresAmendment ? 'Chờ bổ sung' : req.status === 'ReturnedToStaff' || req.status === 'NeedMoreInfo' ? 'Sửa & Trình lại' : 'Thẩm định hồ sơ'}
                    </button>
                  ) : (req.status === 'Approved' || req.status === 'Completed') && !isTransfer && !!req.documentRequest?.issuedDocumentUrl ? (
                    <button type="button" className="btn btn--outline btn--sm" onClick={() => handleDownloadDoc(req)}>
                      <Download size={13} /> Tải văn bản
                    </button>
                  ) : req.status === 'UnderReview' ? (
                    <button
                      type="button"
                      className="btn btn--outline btn--sm"
                      onClick={() => {
                        if (isTransfer) {
                          setSelectedTransferReq(req);
                          setTransferModalOpen(true);
                        } else {
                          setSelectedDocReq(req);
                          setDocModalOpen(true);
                        }
                      }}
                    >
                      Xem đề xuất
                    </button>
                  ) : (
                    <span className="badge badge--muted">Đã đóng hồ sơ</span>
                  )}
                </div>
              </div>
            );
          })
        )}
      </div>

      {/* Requests Table */}
      <div
        className="desktop-table-wrap"
        style={{
          backgroundColor: '#FFFFFF',
          borderRadius: 16,
          border: 'var(--border-subtle)',
          boxShadow: 'var(--shadow-soft)',
          overflow: 'hidden',
        }}
      >
        <div tabIndex={0} role="region" aria-label="Danh sách đơn hành chính" style={{ overflowX: 'auto' }}>
          <table style={{ width: '100%', minWidth: 960, tableLayout: 'fixed', borderCollapse: 'collapse', textAlign: 'left' }}>
            {/* Fixed widths: the request details take what is left, long texts wrap inside their column */}
            <colgroup>
              <col style={{ width: 150 }} />
              <col style={{ width: '22%' }} />
              <col />
              <col style={{ width: 180 }} />
              <col style={{ width: 216 }} />
            </colgroup>
            <thead>
              <tr style={{ backgroundColor: '#F8FAFC', borderBottom: 'var(--border-subtle)' }}>
                <th style={{ padding: '12px 16px', fontSize: 'var(--type-label)', fontWeight: 800, color: 'var(--text-primary)' }}>MÃ ĐƠN & NGÀY</th>
                <th style={{ padding: '12px 16px', fontSize: 'var(--type-label)', fontWeight: 800, color: 'var(--text-primary)' }}>HỌC SINH & LỚP</th>
                <th style={{ padding: '12px 16px', fontSize: 'var(--type-label)', fontWeight: 800, color: 'var(--text-primary)' }}>LOẠI ĐƠN & CHI TIẾT</th>
                <th style={{ padding: '12px 16px', fontSize: 'var(--type-label)', fontWeight: 800, color: 'var(--text-primary)' }}>TRẠNG THÁI</th>
                <th style={{ padding: '12px 16px', fontSize: 'var(--type-label)', fontWeight: 800, color: 'var(--text-primary)', textAlign: 'right' }}>THAO TÁC</th>
              </tr>
            </thead>
            <tbody>
              {loading ? (
                <tr>
                  <td colSpan={5} style={{ padding: '36px', textAlign: 'center', color: 'var(--text-secondary)', fontWeight: 600 }}>
                    ⏳ Đang tải danh sách đơn hành chính...
                  </td>
                </tr>
              ) : filteredRequests.length === 0 ? (
                <tr>
                  <td colSpan={5} style={{ padding: '36px', textAlign: 'center', color: 'var(--text-secondary)' }}>
                    Không có đơn hành chính nào phù hợp với bộ lọc hiện tại.
                  </td>
                </tr>
              ) : (
                filteredRequests.map((req) => {
                  const isTransfer = req.requestType === 'ClassTransfer';
                  const isOther = req.requestType === 'Other';
                  const isPendingExecution =
                    isTransfer && !!req.schoolBoardApprovedAt && !req.classTransfer?.isExecuted;

                  return (
                    <tr
                      key={req.id}
                      className="request-row-hover"
                      style={{
                        borderBottom: '1px solid var(--color-border)',
                        backgroundColor: isPendingExecution ? '#F0FDF4' : '#FFFFFF',
                      }}
                    >
                      {/* Cột 1: Mã đơn & Ngày */}
                      <td style={{ padding: '14px 16px', verticalAlign: 'top', overflowWrap: 'anywhere' }}>
                        <div style={{ fontWeight: 800, fontSize: 'var(--type-body)', color: 'var(--text-primary)' }}>
                          {req.requestNumber}
                        </div>
                        <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', marginTop: 2 }}>
                          {formatDDMMYYYYHHMM(req.submissionDate)}
                        </div>
                      </td>

                      {/* Cột 2: Học sinh & Lớp */}
                      <td style={{ padding: '14px 16px', verticalAlign: 'top', overflowWrap: 'anywhere' }}>
                        <div style={{ fontWeight: 800, fontSize: 'var(--type-body)', color: 'var(--text-primary)' }}>
                          {req.studentName}
                        </div>
                        <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', marginTop: 2 }}>
                          Mã: <strong>{req.studentCode}</strong> | Lớp hiện tại: <strong>{req.currentClassName || 'Chưa xếp'}</strong>
                        </div>
                        <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', marginTop: 2 }}>
                          PH: {req.requesterName}
                        </div>
                      </td>

                      {/* Column 3: request type and details */}
                      <td style={{ padding: '14px 16px', verticalAlign: 'top', overflowWrap: 'anywhere' }}>
                        <div style={{ display: 'flex', alignItems: 'center', gap: 6, marginBottom: 4 }}>
                          <span
                            style={{
                              padding: '2px 8px',
                              borderRadius: 6,
                              fontSize: 'var(--type-helper)',
                              fontWeight: 800,
                              backgroundColor: isTransfer ? '#D1FAE5' : isOther ? '#FEF3C7' : '#FCE7F3',
                              color: isTransfer ? 'var(--text-success)' : isOther ? 'var(--text-warning)' : 'var(--text-on-fill)',
                              border: '1px solid var(--color-input-border)',
                              whiteSpace: 'nowrap',
                            }}
                          >
                            {isTransfer ? 'Chuyển Lớp' : isOther ? 'Loại Đơn Khác' : 'Cấp Giấy Tờ'}
                          </span>
                        </div>

                        {isTransfer && req.classTransfer && (
                          <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-primary)' }}>
                            Xin chuyển sang:{' '}
                            <strong style={{ color: 'var(--text-success)' }}>{req.classTransfer.toClassName}</strong>
                            {req.classTransfer.effectiveDate && (
                              <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-warning)', marginTop: 2, fontWeight: 700 }}>
                                📅 Hiệu lực: {formatDDMMYYYY(req.classTransfer.effectiveDate)}
                              </div>
                            )}
                            <div style={{ ...THREE_LINES_STYLE, fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', marginTop: 2 }} title={req.classTransfer.transferReason}>
                              Lý do: "{req.classTransfer.transferReason}"
                            </div>
                          </div>
                        )}

                        {!isTransfer && req.documentRequest && (
                          <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-primary)' }}>
                            <strong>{req.documentRequest.documentType}</strong>
                            <div style={{ ...THREE_LINES_STYLE, fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', marginTop: 2 }} title={req.documentRequest.purpose}>
                              {isOther ? 'Nội dung:' : 'Mục đích:'} "{req.documentRequest.purpose}"
                            </div>
                          </div>
                        )}
                      </td>

                      {/* Column 4: status (a long status wraps inside its badge) */}
                      <td style={{ padding: '14px 16px', verticalAlign: 'top' }}>
                        {req.requiresAmendment ? (
                          <span
                            style={{
                              backgroundColor: '#FEF3C7',
                              color: 'var(--text-warning)',
                              border: '1px solid #F59E0B',
                              borderRadius: 16,
                              padding: '3px 10px',
                              fontSize: 'var(--type-helper)',
                              fontWeight: 800,
                              display: 'inline-flex',
                              alignItems: 'center',
                              gap: 4,
                            }}
                          >
                            <AlertCircle size={13} color="#D97706" /> Cần PH bổ sung
                          </span>
                        ) : isPendingExecution ? (
                          <span
                            style={{
                              backgroundColor: '#DCFCE7',
                              color: 'var(--text-success)',
                              border: '1px solid #86EFAC',
                              borderRadius: 16,
                              padding: '3px 10px',
                              fontSize: 'var(--type-helper)',
                              fontWeight: 800,
                              display: 'inline-flex',
                              alignItems: 'center',
                              gap: 4,
                            }}
                          >
                            <UserCheck size={13} /> BGH đã duyệt (Chờ thực thi)
                          </span>
                        ) : req.status === 'NeedMoreInfo' && req.requiresAmendment ? (
                          <span
                            style={{
                              backgroundColor: '#FEF3C7',
                              color: 'var(--text-warning)',
                              border: '1px solid #F59E0B',
                              borderRadius: 16,
                              padding: '3px 10px',
                              fontSize: 'var(--type-helper)',
                              fontWeight: 800,
                              display: 'inline-flex',
                              alignItems: 'center',
                              gap: 4,
                            }}
                          >
                            <AlertCircle size={13} color="#D97706" /> Cần bổ sung hồ sơ
                          </span>
                        ) : req.status === 'ReturnedToStaff' || req.status === 'NeedMoreInfo' ? (
                          <span
                            style={{
                              backgroundColor: '#FFF7ED',
                              color: 'var(--text-warning)',
                              border: '1px solid #FDBA74',
                              borderRadius: 16,
                              padding: '3px 10px',
                              fontSize: 'var(--type-helper)',
                              fontWeight: 800,
                              display: 'inline-flex',
                              alignItems: 'center',
                              gap: 4,
                            }}
                          >
                            <AlertCircle size={13} color="#EA580C" /> BGH yêu cầu trình lại
                          </span>
                        ) : req.status === 'Submitted' ? (
                          <span
                            style={{
                              backgroundColor: '#EFF6FF',
                              color: 'var(--text-link)',
                              border: '1px solid #93C5FD',
                              borderRadius: 16,
                              padding: '3px 10px',
                              fontSize: 'var(--type-helper)',
                              fontWeight: 700,
                              display: 'inline-flex',
                              alignItems: 'center',
                              gap: 4,
                            }}
                          >
                            <Clock size={13} /> Chờ thẩm định
                          </span>
                        ) : req.status === 'UnderReview' ? (
                          <span
                            style={{
                              backgroundColor: '#F3E8FF',
                              color: 'var(--text-link)',
                              border: '1px solid #D8B4FE',
                              borderRadius: 16,
                              padding: '3px 10px',
                              fontSize: 'var(--type-helper)',
                              fontWeight: 700,
                              display: 'inline-flex',
                              alignItems: 'center',
                              gap: 4,
                            }}
                          >
                            <Info size={13} /> Đang trình BGH duyệt
                          </span>
                        ) : req.status === 'Completed' || (req.status === 'Approved' && (req.requestType !== 'ClassTransfer' || req.classTransfer?.isExecuted)) ? (
                          <span
                            style={{
                              backgroundColor: '#DCFCE7',
                              color: 'var(--text-success)',
                              border: '1px solid #86EFAC',
                              borderRadius: 16,
                              padding: '3px 10px',
                              fontSize: 'var(--type-helper)',
                              fontWeight: 800,
                              display: 'inline-flex',
                              alignItems: 'center',
                              gap: 4,
                            }}
                          >
                            <CheckCircle2 size={13} />{' '}
                            {req.requestType === 'ClassTransfer'
                              ? 'Đã chuyển lớp'
                              : isOther
                                ? 'Đã giải quyết'
                                : 'Đã phát hành'}
                          </span>
                        ) : req.status === 'Approved' ? (
                          <span
                            style={{
                              backgroundColor: '#E0E7FF',
                              color: 'var(--text-link)',
                              border: '1px solid #A5B4FC',
                              borderRadius: 16,
                              padding: '3px 10px',
                              fontSize: 'var(--type-helper)',
                              fontWeight: 800,
                              display: 'inline-flex',
                              alignItems: 'center',
                              gap: 4,
                            }}
                          >
                            <CheckCircle2 size={13} /> BGH đã duyệt
                          </span>
                        ) : req.status === 'Cancelled' ? (
                          <span
                            style={{
                              backgroundColor: '#F1F5F9',
                              color: 'var(--text-secondary)',
                              border: '1px solid var(--color-input-border)',
                              borderRadius: 16,
                              padding: '3px 10px',
                              fontSize: 'var(--type-helper)',
                              fontWeight: 700,
                              display: 'inline-flex',
                              alignItems: 'center',
                              gap: 4,
                            }}
                          >
                            <XCircle size={13} /> Đã hủy đơn
                          </span>
                        ) : (
                          <span
                            style={{
                              backgroundColor: '#FEE2E2',
                              color: 'var(--text-error)',
                              border: '1px solid #FCA5A5',
                              borderRadius: 16,
                              padding: '3px 10px',
                              fontSize: 'var(--type-helper)',
                              fontWeight: 800,
                              display: 'inline-flex',
                              alignItems: 'center',
                              gap: 4,
                            }}
                          >
                            <XCircle size={13} /> Không được duyệt
                          </span>
                        )}
                      </td>

                      {/* Column 5: actions, one under the other so they fit the column */}
                      <td style={{ padding: '14px 16px', verticalAlign: 'top', textAlign: 'right' }}>
                        <div style={{ display: 'flex', flexDirection: 'column', alignItems: 'flex-end', gap: 6, width: '100%' }}>
                          <button
                            type="button"
                            onClick={() => {
                              setSelectedHistoryRequest({ id: req.id, requestNumber: req.requestNumber });
                              setHistoryModalOpen(true);
                            }}
                            style={{
                              fontSize: 'var(--type-helper)',
                              fontWeight: 600,
                              padding: '6px 10px',
                              borderRadius: 8,
                              border: '1px solid #CBD5E1',
                              backgroundColor: '#FFFFFF',
                              color: 'var(--text-primary)',
                              cursor: 'pointer',
                              display: 'inline-flex',
                              alignItems: 'center',
                              justifyContent: 'center',
                              gap: 4,
                              whiteSpace: 'normal',
                              maxWidth: '100%',
                              textAlign: 'center',
                              lineHeight: 1.3,
                            }}
                            title="Xem toàn bộ lịch sử tiến trình xử lý đơn này"
                          >
                            <History size={13} style={{ flexShrink: 0 }} /> Lịch sử
                          </button>

                          {/* Nếu là đơn chuyển lớp đã được BGH duyệt -> Nút ÁP DỤNG CHUYỂN LỚP (khóa nếu chưa đến ngày hiệu lực) */}
                          {isPendingExecution ? (
                            renderExecuteTransferButton(req)
                          ) : req.requiresAmendment ? (
                            <button
                              type="button"
                              className="btn btn--outline"
                              onClick={() => {
                                if (isTransfer) {
                                  setSelectedTransferReq(req);
                                  setTransferModalOpen(true);
                                } else {
                                  setSelectedDocReq(req);
                                  setDocModalOpen(true);
                                }
                              }}
                              style={{
                                fontSize: 'var(--type-helper)',
                                fontWeight: 700,
                                padding: '6px 11px',
                                borderRadius: 8,
                                borderColor: '#F59E0B',
                                backgroundColor: '#FFFBEB',
                                color: 'var(--text-warning)',
                                display: 'inline-flex',
                                alignItems: 'center',
                                justifyContent: 'center',
                                gap: 5,
                                whiteSpace: 'normal',
                                maxWidth: '100%',
                                textAlign: 'center',
                                lineHeight: 1.3,
                              }}
                            >
                              <AlertCircle size={13} color="#D97706" style={{ flexShrink: 0 }} /> Chờ bổ sung
                            </button>
                          ) : req.status === 'Submitted' || req.status === 'ReturnedToStaff' || req.status === 'NeedMoreInfo' ? (
                            <button
                              type="button"
                              className="btn btn--primary"
                              onClick={() => {
                                if (isTransfer) {
                                  setSelectedTransferReq(req);
                                  setTransferModalOpen(true);
                                } else {
                                  setSelectedDocReq(req);
                                  setDocModalOpen(true);
                                }
                              }}
                              style={{
                                fontSize: 'var(--type-helper)',
                                fontWeight: 700,
                                padding: '6px 11px',
                                borderRadius: 8,
                                backgroundColor: req.status === 'ReturnedToStaff' || req.status === 'NeedMoreInfo' ? '#EA580C' : undefined,
                                borderColor: req.status === 'ReturnedToStaff' || req.status === 'NeedMoreInfo' ? '#C2410C' : '#1E293B',
                                boxShadow: 'none',
                                display: 'inline-flex',
                                alignItems: 'center',
                                justifyContent: 'center',
                                gap: 5,
                                whiteSpace: 'normal',
                                maxWidth: '100%',
                                textAlign: 'center',
                                lineHeight: 1.3,
                              }}
                            >
                              <FileCheck size={13} style={{ flexShrink: 0 }} /> {req.status === 'ReturnedToStaff' || req.status === 'NeedMoreInfo' ? 'Sửa & Trình lại' : 'Thẩm định hồ sơ'}
                            </button>
                          ) : (req.status === 'Approved' || req.status === 'Completed') && !isTransfer && !!req.documentRequest?.issuedDocumentUrl ? (
                            <button
                              type="button"
                              className="btn btn--outline"
                              onClick={() => handleDownloadDoc(req)}
                              style={{
                                fontSize: 'var(--type-helper)',
                                fontWeight: 700,
                                padding: '6px 11px',
                                borderRadius: 8,
                                display: 'inline-flex',
                                alignItems: 'center',
                                justifyContent: 'center',
                                gap: 5,
                                whiteSpace: 'normal',
                                maxWidth: '100%',
                                textAlign: 'center',
                                lineHeight: 1.3,
                              }}
                            >
                              <Download size={13} style={{ flexShrink: 0 }} /> Tải văn bản
                            </button>
                          ) : req.status === 'UnderReview' ? (
                            <button
                              type="button"
                              className="btn btn--outline"
                              onClick={() => {
                                if (isTransfer) {
                                  setSelectedTransferReq(req);
                                  setTransferModalOpen(true);
                                } else {
                                  setSelectedDocReq(req);
                                  setDocModalOpen(true);
                                }
                              }}
                              style={{
                                fontSize: 'var(--type-helper)',
                                fontWeight: 600,
                                padding: '6px 11px',
                                borderRadius: 8,
                                color: 'var(--text-link)',
                                whiteSpace: 'normal',
                                maxWidth: '100%',
                                textAlign: 'center',
                                lineHeight: 1.3,
                              }}
                            >
                              Xem đề xuất
                            </button>
                          ) : (
                            <span style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', whiteSpace: 'normal', textAlign: 'right' }}>Đã đóng hồ sơ</span>
                          )}
                        </div>
                      </td>
                    </tr>
                  );
                })
              )}
            </tbody>
          </table>
        </div>
      </div>

      <PaginationBar
        pageIndex={pageIndex}
        pageSize={pageSize}
        totalCount={totalCount}
        onPageChange={setPageIndex}
        onPageSizeChange={(s) => {
          setPageSize(s);
          setPageIndex(1);
        }}
        itemLabel="đơn hành chính"
      />

      {/* Modal thẩm định Chuyển lớp */}
      <StaffReviewTransferModal
        open={transferModalOpen}
        onClose={() => setTransferModalOpen(false)}
        request={selectedTransferReq}
        activeSchoolYear={activeSchoolYear}
        onSuccess={fetchRequests}
      />

      {/* Modal thẩm định Giấy tờ */}
      <StaffReviewDocumentModal
        open={docModalOpen}
        onClose={() => setDocModalOpen(false)}
        request={selectedDocReq}
        onSuccess={fetchRequests}
      />

      {/* Modal xem lịch sử tiến trình đơn (BR-35 / UC-44) */}
      <RequestHistoryModal
        isOpen={historyModalOpen}
        onClose={() => setHistoryModalOpen(false)}
        requestId={selectedHistoryRequest?.id ?? 0}
        requestNumber={selectedHistoryRequest?.requestNumber ?? ''}
      />
    </div>
  );
}
