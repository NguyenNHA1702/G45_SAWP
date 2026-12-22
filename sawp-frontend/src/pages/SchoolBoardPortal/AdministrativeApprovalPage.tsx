import { useState, useEffect, useCallback } from 'react';
import {
  ArrowRight,
  CheckCircle2,
  Clock,
  Download,
  Eye,
  History,
  RefreshCw,
  Search,
  ShieldCheck,
  Users,
  XCircle,
} from 'lucide-react';
import toast from 'react-hot-toast';
import { administrativeRequestApi } from '../../services/implementations/administrativeRequestApi';
import { classApi } from '../../services/implementations/classApi';
import { BoardDecisionModal } from '../../components/requests/BoardDecisionModal';
import { RequestHistoryModal } from '../../components/requests/RequestHistoryModal';
import { PaginationBar } from '../../components/common/PaginationBar';
import { formatDDMMYYYYHHMM } from '../../utils/date';
import { openProtectedFile } from '../../utils/fileViewer';
import type { AdministrativeRequestStats, AdministrativeRequestSummary } from '../../types/request.types';
import type { SchoolYearDto } from '../../types/class.types';
import { CustomSelect } from '../../components/common/CustomSelect';

export default function AdministrativeApprovalPage() {
  const [requests, setRequests] = useState<AdministrativeRequestSummary[]>([]);
  const [totalCount, setTotalCount] = useState(0);
  const [pageIndex, setPageIndex] = useState(1);
  const [pageSize, setPageSize] = useState(15);
  const [serverStats, setServerStats] = useState<AdministrativeRequestStats | null>(null);
  const [loading, setLoading] = useState(false);
  const [searchTerm, setSearchTerm] = useState('');
  const [debouncedSearch, setDebouncedSearch] = useState('');
  const [typeFilter, setTypeFilter] = useState<string>('ALL');
  const [statusFilter, setStatusFilter] = useState<string>('UnderReview');

  const [selectedReq, setSelectedReq] = useState<AdministrativeRequestSummary | null>(null);
  const [decisionModalOpen, setDecisionModalOpen] = useState(false);
  const [historyModalOpen, setHistoryModalOpen] = useState(false);
  const [selectedHistoryReq, setSelectedHistoryReq] = useState<{ id: number; requestNumber: string } | null>(null);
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
      const res = await administrativeRequestApi.getBoardRequestsPaged({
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
      toast.error('Không thể tải danh sách đề xuất trình Ban Giám Hiệu.');
    } finally {
      setLoading(false);
    }
  }, [typeFilter, statusFilter, debouncedSearch, pageIndex, pageSize]);

  useEffect(() => {
    fetchRequests();
  }, [fetchRequests]);

  // Thống kê nhanh (server-aggregated across all pages)
  const stats = {
    total: serverStats?.totalCount ?? totalCount,
    pending: serverStats?.underReviewCount ?? 0,
    returnedToStaff: serverStats?.returnedToStaffCount ?? 0,
    approved: serverStats?.approvedCount ?? 0,
    rejected: serverStats?.rejectedCount ?? 0,
  };

  // Tải văn bản phát hành (nếu có)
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

  const filteredRequests = requests;

  return (
    <div style={{ maxWidth: 1200, margin: '0 auto', padding: '16px 20px 48px' }}>
      {/* Header */}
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
                backgroundColor: '#F3E8FF',
                color: 'var(--text-link)',
                borderRadius: 12,
                border: 'var(--border-subtle)',
                boxShadow: 'var(--shadow-soft)',
              }}
            >
              🏛️
            </span>
            Phê Duyệt Đơn Hành Chính (Ban Giám Hiệu)
          </h1>
          <p style={{ margin: 0, color: 'var(--text-secondary)', fontSize: 'var(--type-helper)' }}>
            Xem xét các đề xuất chuyển lớp và cấp văn bản xác nhận từ bộ phận Giáo vụ; theo dõi lịch sử các đơn đã được duyệt hoặc từ chối.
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
          gridTemplateColumns: 'repeat(auto-fit, minmax(220px, 1fr))',
          gap: 16,
          marginBottom: 20,
        }}
      >
        <div
          onClick={() => setStatusFilter('UnderReview')}
          style={{
            backgroundColor: statusFilter === 'UnderReview' ? '#F3E8FF' : '#FFFFFF',
            border: statusFilter === 'UnderReview' ? '1.5px solid #7E22CE' : 'var(--border-subtle)',
            borderRadius: 14,
            padding: 16,
            boxShadow: 'var(--shadow-soft)',
            display: 'flex',
            alignItems: 'center',
            gap: 14,
            cursor: 'pointer',
            transition: 'all 0.15s ease',
          }}
        >
          <div
            style={{
              width: 44,
              height: 44,
              borderRadius: 12,
              backgroundColor: '#F3E8FF',
              color: 'var(--text-link)',
              display: 'flex',
              alignItems: 'center',
              justifyContent: 'center',
              border: 'var(--border-subtle)',
            }}
          >
            <Clock size={22} />
          </div>
          <div>
            <div style={{ fontSize: 'var(--type-helper)', fontWeight: 700, color: 'var(--text-secondary)' }}>ĐƠN CHỜ BGH DUYỆT</div>
            <div style={{ fontSize: 'var(--type-display)', fontWeight: 900, color: 'var(--text-primary)' }}>{stats.pending}</div>
          </div>
        </div>

        <div
          onClick={() => setStatusFilter('Approved')}
          style={{
            backgroundColor: statusFilter === 'Approved' ? '#D1FAE5' : '#ECFDF5',
            border: statusFilter === 'Approved' ? '1.5px solid #059669' : 'var(--border-subtle)',
            borderRadius: 14,
            padding: 16,
            boxShadow: 'var(--shadow-soft)',
            display: 'flex',
            alignItems: 'center',
            gap: 14,
            cursor: 'pointer',
            transition: 'all 0.15s ease',
          }}
        >
          <div
            style={{
              width: 44,
              height: 44,
              borderRadius: 12,
              backgroundColor: '#D1FAE5',
              color: 'var(--text-success)',
              display: 'flex',
              alignItems: 'center',
              justifyContent: 'center',
              border: 'var(--border-subtle)',
            }}
          >
            <CheckCircle2 size={22} />
          </div>
          <div>
            <div style={{ fontSize: 'var(--type-helper)', fontWeight: 700, color: 'var(--text-success)' }}>ĐÃ PHÊ DUYỆT</div>
            <div style={{ fontSize: 'var(--type-display)', fontWeight: 900, color: 'var(--text-success)' }}>{stats.approved}</div>
          </div>
        </div>

        <div
          onClick={() => setStatusFilter('Rejected')}
          style={{
            backgroundColor: statusFilter === 'Rejected' ? '#FEE2E2' : '#FEF2F2',
            border: statusFilter === 'Rejected' ? '1.5px solid #DC2626' : 'var(--border-subtle)',
            borderRadius: 14,
            padding: 16,
            boxShadow: 'var(--shadow-soft)',
            display: 'flex',
            alignItems: 'center',
            gap: 14,
            cursor: 'pointer',
            transition: 'all 0.15s ease',
          }}
        >
          <div
            style={{
              width: 44,
              height: 44,
              borderRadius: 12,
              backgroundColor: '#FEE2E2',
              color: 'var(--text-error)',
              display: 'flex',
              alignItems: 'center',
              justifyContent: 'center',
              border: 'var(--border-subtle)',
            }}
          >
            <XCircle size={22} />
          </div>
          <div>
            <div style={{ fontSize: 'var(--type-helper)', fontWeight: 700, color: 'var(--text-error)' }}>ĐÃ TỪ CHỐI</div>
            <div style={{ fontSize: 'var(--type-display)', fontWeight: 900, color: 'var(--text-error)' }}>{stats.rejected}</div>
          </div>
        </div>

        <div
          onClick={() => setStatusFilter('ALL')}
          style={{
            backgroundColor: statusFilter === 'ALL' ? '#E2E8F0' : '#FFFFFF',
            border: statusFilter === 'ALL' ? '1.5px solid #475569' : 'var(--border-subtle)',
            borderRadius: 14,
            padding: 16,
            boxShadow: 'var(--shadow-soft)',
            display: 'flex',
            alignItems: 'center',
            gap: 14,
            cursor: 'pointer',
            transition: 'all 0.15s ease',
          }}
        >
          <div
            style={{
              width: 44,
              height: 44,
              borderRadius: 12,
              backgroundColor: '#E2E8F0',
              color: 'var(--text-primary)',
              display: 'flex',
              alignItems: 'center',
              justifyContent: 'center',
              border: 'var(--border-subtle)',
            }}
          >
            <ShieldCheck size={22} />
          </div>
          <div>
            <div style={{ fontSize: 'var(--type-helper)', fontWeight: 700, color: 'var(--text-secondary)' }}>TỔNG SỐ HỒ SƠ</div>
            <div style={{ fontSize: 'var(--type-display)', fontWeight: 900, color: 'var(--text-primary)' }}>{stats.total}</div>
          </div>
        </div>
      </div>

      {/* Filter Tabs as Playful Pills */}
      <div style={{ display: 'flex', gap: 10, marginBottom: 18, flexWrap: 'wrap' }}>
        {[
          { key: 'UnderReview', label: 'Chờ BGH duyệt', count: stats.pending },
          { key: 'ReturnedToStaff', label: 'Đã trả Giáo vụ sửa', count: stats.returnedToStaff },
          { key: 'Approved', label: 'Đã phê duyệt', count: stats.approved },
          { key: 'Rejected', label: 'Đã từ chối', count: stats.rejected },
          { key: 'ALL', label: 'Tất cả hồ sơ', count: stats.total },
        ].map((tab) => {
          const isActive = statusFilter === tab.key;
          return (
            <button
              key={tab.key}
              type="button"
              className={isActive ? 'btn btn--primary btn--sm' : 'btn btn--secondary btn--sm'}
              aria-pressed={isActive}
              onClick={() => setStatusFilter(tab.key)}
              style={{
                display: 'inline-flex',
                alignItems: 'center',
                gap: 8,
                fontWeight: isActive ? 800 : 600,
                padding: '6px 14px',
              }}
            >
              <span>{tab.label}</span>
              <span
                style={{
                  fontSize: 'var(--type-helper)',
                  padding: '2px 7px',
                  borderRadius: 10,
                  // On the active (accent) tab the count is accent text on a white chip (5.7:1); white text on a 30 % white
                  // chip gave only 3.28:1 (WCAG 1.4.3 needs 4.5:1)
                  backgroundColor: isActive ? 'var(--color-accent-fg)' : 'var(--color-muted, #E2E8F0)',
                  color: isActive ? 'var(--color-accent)' : 'var(--text-primary)',
                  fontWeight: 800,
                }}
              >
                {tab.count}
              </span>
            </button>
          );
        })}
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

        <div style={{ minWidth: 200 }}>
          <CustomSelect
            className="input"
            style={{ width: '100%', borderRadius: 10, padding: '9px 12px', fontSize: 'var(--type-helper)', fontWeight: 600 }}
            value={typeFilter}
            onChange={(e) => setTypeFilter(e.target.value)}
          >
            <option value="ALL">Tất cả loại đề xuất</option>
            <option value="ClassTransfer">Đề xuất Chuyển lớp</option>
            <option value="Document">Đề xuất Cấp giấy tờ</option>
            <option value="Other">Loại đơn khác</option>
          </CustomSelect>
        </div>
      </div>

      {/* Requests List */}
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
          ⏳ Đang tải danh sách hồ sơ trình Ban Giám Hiệu...
        </div>
      ) : filteredRequests.length === 0 ? (
        <div
          style={{
            backgroundColor: '#FFFFFF',
            borderRadius: 16,
            border: '1.5px dashed var(--color-input-border)',
            padding: '48px 24px',
            textAlign: 'center',
          }}
        >
          <div style={{ fontSize: 'var(--type-display)', marginBottom: 12 }}>✨</div>
          <h3 style={{ fontSize: 'var(--type-heading-2)', fontWeight: 800, color: 'var(--text-primary)', margin: '0 0 6px' }}>
            {statusFilter === 'Approved'
              ? 'Chưa có hồ sơ nào đã phê duyệt'
              : statusFilter === 'Rejected'
              ? 'Không có hồ sơ nào bị từ chối'
              : statusFilter === 'UnderReview'
              ? 'Không có hồ sơ nào đang chờ Ban Giám Hiệu phê duyệt'
              : 'Không tìm thấy hồ sơ nào phù hợp'}
          </h3>
          <p style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', maxWidth: 440, margin: '0 auto' }}>
            {statusFilter === 'UnderReview'
              ? 'Tất cả các đề xuất từ bộ phận Giáo vụ đã được xem xét và ra quyết định hoàn tất.'
              : 'Hãy thay đổi bộ lọc tìm kiếm hoặc trạng thái để xem các đơn khác.'}
          </p>
        </div>
      ) : (
        <div style={{ display: 'flex', flexDirection: 'column', gap: 16 }}>
          {filteredRequests.map((req) => {
            const isTransfer = req.requestType === 'ClassTransfer';
            const transfer = req.classTransfer;
            const doc = req.documentRequest;
            const isApproved = req.schoolBoardApprovedAt != null || req.status === 'Approved';
            const isRejected = req.status === 'Rejected';
            const isPending = req.status === 'UnderReview';
            const isReturnedToStaff = req.status === 'ReturnedToStaff' || req.status === 'NeedMoreInfo';

            return (
              <div
                key={req.id}
                className="request-card-hover"
                style={{
                  backgroundColor: '#FFFFFF',
                  borderRadius: 16,
                  border: isApproved
                    ? '1.5px solid #86EFAC'
                    : isReturnedToStaff
                    ? '1.5px solid #FDBA74'
                    : isRejected
                    ? '1.5px solid #FCA5A5'
                    : 'var(--border-subtle)',
                  boxShadow: 'var(--shadow-soft)',
                  padding: 22,
                  display: 'flex',
                  flexDirection: 'column',
                  gap: 16,
                }}
              >
                {/* Header card */}
                <div
                  style={{
                    display: 'flex',
                    justifyContent: 'space-between',
                    alignItems: 'center',
                    flexWrap: 'wrap',
                    gap: 12,
                    paddingBottom: 12,
                    borderBottom: '1px dashed var(--color-border)',
                  }}
                >
                  <div style={{ display: 'flex', alignItems: 'center', gap: 10, flexWrap: 'wrap', flex: '1 1 320px', minWidth: 0 }}>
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
                      {isTransfer ? 'Đề xuất Chuyển Lớp' : req.requestType === 'Other' ? 'Loại Đơn Khác' : 'Đề xuất Cấp Giấy Tờ'}
                    </span>
                    <span style={{ fontWeight: 800, fontSize: 'var(--type-body)', color: 'var(--text-primary)' }}>
                      {req.requestNumber}
                    </span>
                    <span style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
                      (Ngày trình: {formatDDMMYYYYHHMM(req.submissionDate)})
                    </span>

                    {/* Status Badge */}
                    {isApproved && (
                      <span className="badge badge--mint" style={{ display: 'inline-flex', alignItems: 'center', gap: 4 }}>
                        <CheckCircle2 size={13} /> Ban Giám Hiệu đã phê duyệt
                      </span>
                    )}
                    {isRejected && (
                      <span className="badge badge--pink" style={{ display: 'inline-flex', alignItems: 'center', gap: 4 }}>
                        <XCircle size={13} /> Ban Giám Hiệu đã từ chối
                      </span>
                    )}
                    {isPending && (
                      <span className="badge badge--violet" style={{ display: 'inline-flex', alignItems: 'center', gap: 4 }}>
                        <Clock size={13} /> Chờ BGH phê duyệt
                      </span>
                    )}
                    {isReturnedToStaff && (
                      <span className="badge badge--amber" style={{ display: 'inline-flex', alignItems: 'center', gap: 4 }}>
                        <Clock size={13} /> Đã trả Giáo vụ chỉnh sửa
                      </span>
                    )}
                  </div>

                  <div style={{ display: 'flex', gap: 8, alignItems: 'center', flex: '0 1 auto', maxWidth: '100%', flexWrap: 'wrap', marginLeft: 'auto' }}>
                    {/* View history button */}
                    <button
                      type="button"
                      className="btn btn--outline"
                      onClick={() => {
                        setSelectedHistoryReq({ id: req.id, requestNumber: req.requestNumber });
                        setHistoryModalOpen(true);
                      }}
                      style={{
                        padding: '7px 12px',
                        fontSize: 'var(--type-helper)',
                        display: 'inline-flex',
                        alignItems: 'center',
                        gap: 6,
                      }}
                      title="Xem toàn bộ lịch sử tiến trình xử lý đơn này"
                    >
                      <History size={15} /> Lịch sử
                    </button>

                    {/* View details button for non-pending requests (pending already has Phê duyệt / Từ chối) */}
                    {!isPending && (
                      <button
                        type="button"
                        className="btn btn--outline"
                        onClick={() => {
                          setSelectedReq(req);
                          setDecisionModalOpen(true);
                        }}
                        style={{
                          padding: '7px 14px',
                          fontSize: 'var(--type-helper)',
                          display: 'inline-flex',
                          alignItems: 'center',
                          gap: 6,
                        }}
                        title="Xem toàn bộ hồ sơ chi tiết và ý kiến thẩm định"
                      >
                        <Eye size={15} /> Xem chi tiết
                      </button>
                    )}

                    {/* Action buttons */}
                    {isPending && (
                      <button
                        type="button"
                        className="btn btn--primary"
                        onClick={() => {
                          setSelectedReq(req);
                          setDecisionModalOpen(true);
                        }}
                        style={{
                          padding: '8px 18px',
                          fontSize: 'var(--type-helper)',
                          display: 'inline-flex',
                          alignItems: 'center',
                          gap: 6,
                        }}
                      >
                        <ShieldCheck size={16} /> Phê duyệt / Từ chối
                      </button>
                    )}

                    {/* Download button for approved document request when file exists */}
                    {isApproved && !isTransfer && !!req.documentRequest?.issuedDocumentUrl && (
                      <button
                        type="button"
                        className="btn btn--outline"
                        onClick={() => handleDownloadDoc(req)}
                        style={{
                          padding: '7px 14px',
                          fontSize: 'var(--type-helper)',
                          display: 'inline-flex',
                          alignItems: 'center',
                          gap: 6,
                          borderColor: '#059669',
                          color: 'var(--text-success)',
                        }}
                      >
                        <Download size={14} /> Tải văn bản chính thức
                      </button>
                    )}
                  </div>
                </div>

                {/* Body info */}
                <div style={{ display: 'grid', gridTemplateColumns: 'repeat(auto-fit, minmax(280px, 1fr))', gap: 18 }}>
                  <div>
                    <div style={{ fontSize: 'var(--type-helper)', fontWeight: 800, color: 'var(--text-secondary)' }}>HỌC SINH:</div>
                    <div style={{ fontSize: 'var(--type-body)', fontWeight: 800, color: 'var(--text-primary)', marginTop: 2 }}>
                      {req.studentName} ({req.studentCode})
                    </div>
                    <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', marginTop: 4 }}>
                      Lớp hiện tại: <strong>{req.currentClassName || 'Chưa xếp lớp'}</strong> | Phụ huynh: <strong>{req.requesterName}</strong>
                    </div>
                  </div>

                  <div>
                    <div style={{ fontSize: 'var(--type-helper)', fontWeight: 800, color: 'var(--text-secondary)' }}>
                      {isTransfer ? 'LỘ TRÌNH CHUYỂN:' : req.requestType === 'Other' ? 'NỘI DUNG ĐƠN / KIẾN NGHỊ:' : 'VĂN BẢN ĐỀ NGHỊ:'}
                    </div>

                    {isTransfer && transfer && (
                      <div>
                        <div style={{ display: 'flex', alignItems: 'center', gap: 8, marginTop: 4 }}>
                          <span style={{ padding: '3px 8px', backgroundColor: '#F1F5F9', borderRadius: 6, fontWeight: 700, fontSize: 'var(--type-helper)' }}>
                            Lớp cũ: {transfer.fromClassName}
                          </span>
                          <ArrowRight size={16} color="#64748B" />
                          <span style={{ padding: '3px 8px', backgroundColor: '#D1FAE5', color: 'var(--text-success)', borderRadius: 6, fontWeight: 800, fontSize: 'var(--type-helper)', border: '1px solid #059669' }}>
                            Lớp mới: {transfer.toClassName}
                          </span>
                        </div>
                        <div style={{ marginTop: 6, display: 'inline-flex', alignItems: 'center', gap: 6, fontSize: 'var(--type-helper)', fontWeight: 700, color: 'var(--text-success)' }}>
                          <Users size={14} /> Sĩ số lớp đích: {transfer.targetClassCapacity ?? 0}/{transfer.targetClassMaxCapacity ?? 35} học sinh
                        </div>
                        {transfer.transferReason && (
                          <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-primary)', marginTop: 4, lineHeight: 1.45 }}>
                            <strong>Lý do phụ huynh:</strong> {transfer.transferReason}
                          </div>
                        )}
                        {transfer.isExecuted && (
                          <div style={{ marginTop: 4, fontSize: 'var(--type-helper)', fontWeight: 700, color: 'var(--text-success)' }}>
                            ✓ Giáo vụ đã thực thi phân lớp cho học sinh.
                          </div>
                        )}
                        {!transfer.isExecuted && isApproved && (
                          <div style={{ marginTop: 4, fontSize: 'var(--type-helper)', fontWeight: 600, color: 'var(--text-warning)' }}>
                            ⏳ BGH đã duyệt. Đang chờ Giáo vụ thực thi chuyển lớp.
                          </div>
                        )}
                      </div>
                    )}

                    {!isTransfer && doc && (
                      <div>
                        <div style={{ fontSize: 'var(--type-helper)', fontWeight: 800, color: 'var(--text-on-fill)', marginTop: 4 }}>
                          {doc.documentType}
                        </div>
                        <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-primary)', marginTop: 2 }}>
                          {req.requestType === 'Other' ? 'Nội dung:' : 'Mục đích:'} {doc.purpose}
                        </div>
                      </div>
                    )}
                  </div>
                </div>

                {/* Ý kiến thẩm định của Giáo vụ */}
                <div
                  style={{
                    backgroundColor: '#EFF6FF',
                    border: '1.5px solid #93C5FD',
                    borderRadius: 12,
                    padding: '12px 16px',
                  }}
                >
                  <div style={{ fontSize: 'var(--type-helper)', fontWeight: 800, color: 'var(--text-link)', marginBottom: 2 }}>
                    Ý KIẾN ĐỀ XUẤT CỦA BỘ PHẬN GIÁO VỤ:
                  </div>
                  <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-link)', fontStyle: 'italic', lineHeight: 1.5 }}>
                    "{isTransfer ? transfer?.staffRecommendation : doc?.staffEndorsement}"
                  </div>
                </div>

                {/* Quyết định / Chỉ đạo của Ban Giám Hiệu */}
                {(isApproved || isRejected || isReturnedToStaff) && (
                  <div
                    style={{
                      backgroundColor: isApproved ? '#ECFDF5' : isReturnedToStaff ? '#FFF7ED' : '#FEF2F2',
                      border: `1.5px solid ${isApproved ? '#86EFAC' : isReturnedToStaff ? '#FDBA74' : '#FCA5A5'}`,
                      borderRadius: 12,
                      padding: '12px 16px',
                    }}
                  >
                    <div style={{ fontSize: 'var(--type-helper)', fontWeight: 800, color: isApproved ? 'var(--text-success)' : isReturnedToStaff ? 'var(--text-warning)' : 'var(--text-error)', marginBottom: 2 }}>
                      {isApproved
                        ? 'QUYẾT ĐỊNH PHÊ DUYỆT CỦA BAN GIÁM HIỆU:'
                        : isReturnedToStaff
                          ? 'YÊU CẦU CHỈNH SỬA GỬI BỘ PHẬN GIÁO VỤ (CHỜ TRÌNH LẠI):'
                          : 'LÝ DO TỪ CHỐI CỦA BAN GIÁM HIỆU:'}
                    </div>
                    <div style={{ fontSize: 'var(--type-helper)', color: isApproved ? 'var(--text-success)' : isReturnedToStaff ? 'var(--text-warning)' : 'var(--text-error)', fontWeight: 600, lineHeight: 1.5 }}>
                      &quot;{req.schoolBoardNotes || req.reviewerNotes || (isApproved ? 'Đồng ý phê duyệt đề xuất.' : 'Không đủ điều kiện phê duyệt.')}&quot;
                    </div>
                    {req.schoolBoardApprovedAt && (
                      <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', marginTop: 6 }}>
                        Thời gian phê duyệt: {formatDDMMYYYYHHMM(req.schoolBoardApprovedAt)}
                      </div>
                    )}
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
        itemLabel="đề xuất"
      />

      {/* Modal xét duyệt & quyết định */}
      <BoardDecisionModal
        open={decisionModalOpen}
        onClose={() => setDecisionModalOpen(false)}
        request={selectedReq}
        activeSchoolYear={activeSchoolYear}
        onSuccess={fetchRequests}
      />

      {/* Modal xem lịch sử tiến trình đơn (BR-35 / UC-44) */}
      <RequestHistoryModal
        isOpen={historyModalOpen}
        onClose={() => setHistoryModalOpen(false)}
        requestId={selectedHistoryReq?.id ?? 0}
        requestNumber={selectedHistoryReq?.requestNumber ?? ''}
      />
    </div>
  );
}
