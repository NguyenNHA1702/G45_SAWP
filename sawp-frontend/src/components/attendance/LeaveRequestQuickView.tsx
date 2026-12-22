import { useEffect, useState } from 'react';
import { FileText, Paperclip, SquareArrowOutUpRight } from 'lucide-react';
import { useNavigate } from 'react-router';
import { GeometricModal } from '../common/GeometricModal';
import { leaveRequestApi, type LeaveRequestItem } from '../../services/implementations/leaveRequestApi';
import type { LeaveIndicator } from '../../types/attendance.types';
import { formatViDate } from '../../utils/date';
import { openProtectedFile } from '../../utils/fileViewer';
import { PhoneContact } from '../common/PhoneContact';

interface LeaveRequestQuickViewProps {
  /** The request to show; null keeps the dialog closed. */
  leave: LeaveIndicator | null;
  onClose: () => void;
  /**
   * The viewer may review leave requests (the homeroom Teacher, the School Board): shows [Xử lý đơn], which opens the
   * request on the leave request page. Office Staff only read it (OVR-60).
   */
  canHandle?: boolean;
}

/** The attachment links of a request: one string with the links separated by "|". */
function attachmentLinksOf(item: LeaveRequestItem): string[] {
  const links: string[] = [];
  for (const part of (item.doctorNoteAttachmentUrl ?? '').split('|')) {
    const link = part.trim();
    if (link.length > 0) {
      links.push(link);
    }
  }
  return links;
}

/** What happened to the lunch, in the Teacher's words (OVR-74: cancelled when the request is sent). */
function lunchTextOf(item: LeaveRequestItem): string {
  if (item.keepLunchService) return 'Phụ huynh giữ suất ăn bán trú.';
  if (item.isLunchCancelled) return 'Suất ăn bán trú đã được hủy.';
  return 'Không có suất ăn nào bị hủy.';
}

/**
 * OVR-74 (UC-22): the leave request of a student, opened from the attendance sheet. It is a dialog on the same page, so
 * the statuses the Teacher has chosen but not saved stay as they are.
 */
export function LeaveRequestQuickView({ leave, onClose, canHandle = false }: LeaveRequestQuickViewProps) {
  const navigate = useNavigate();
  const [item, setItem] = useState<LeaveRequestItem | null>(null);
  const [loading, setLoading] = useState(false);
  const [error, setError] = useState<string | null>(null);

  useEffect(() => {
    if (!leave) {
      setItem(null);
      setError(null);
      return;
    }
    let cancelled = false;
    setLoading(true);
    setError(null);
    leaveRequestApi
      .getDetails(leave.administrativeRequestId)
      .then((res) => {
        if (cancelled) return;
        if (res.success && res.data) {
          setItem(res.data);
        } else {
          setError('Không tải được đơn xin nghỉ.');
        }
      })
      .catch(() => {
        if (!cancelled) setError('Không tải được đơn xin nghỉ.');
      })
      .finally(() => {
        if (!cancelled) setLoading(false);
      });
    return () => {
      cancelled = true;
    };
  }, [leave]);

  const attachmentLinks = item ? attachmentLinksOf(item) : [];
  const rowStyle: React.CSSProperties = { margin: 0, overflowWrap: 'anywhere' };
  const labelStyle: React.CSSProperties = { color: 'var(--text-secondary)', fontWeight: 700 };

  return (
    <GeometricModal
      open={leave !== null}
      onClose={onClose}
      title="Đơn xin nghỉ học"
      subtitle={leave ? leave.requestNumber : undefined}
      icon={<FileText size={22} />}
      maxWidth="md"
    >
      <div data-testid="leave-quick-view" style={{ display: 'flex', flexDirection: 'column', gap: 10, fontSize: 'var(--type-body)' }}>
        {loading && <p style={rowStyle}>Đang tải đơn…</p>}
        {error && <p style={{ ...rowStyle, color: 'var(--text-error)' }}>{error}</p>}
        {item && !loading && (
          <>
            <p style={rowStyle}>
              <span style={labelStyle}>Học sinh: </span>
              {item.studentName} ({item.studentCode}) – lớp {item.className}
            </p>
            <p style={rowStyle}>
              <span style={labelStyle}>Trạng thái: </span>
              {item.statusName}
            </p>
            <p style={rowStyle}>
              <span style={labelStyle}>Thời gian: </span>
              {formatViDate(item.startDate)} → {formatViDate(item.endDate)} ({item.sessionName}, {item.totalDays} ngày học)
            </p>
            <p style={rowStyle}>
              <span style={labelStyle}>Lý do: </span>
              {item.reason}
            </p>
            <p style={rowStyle}>
              <span style={labelStyle}>Bán trú: </span>
              {lunchTextOf(item)}
            </p>
            <p style={rowStyle}>
              <span style={labelStyle}>Người gửi: </span>
              {item.requesterName}
            </p>
            {item.requesterPhone && <PhoneContact phone={item.requesterPhone} ownerLabel={`phụ huynh ${item.requesterName}`} />}
            {item.reviewerNotes && (
              <p style={rowStyle}>
                <span style={labelStyle}>Ý kiến xử lý: </span>
                {item.reviewerNotes}
              </p>
            )}
            {attachmentLinks.length > 0 && (
              <div style={{ display: 'flex', flexWrap: 'wrap', gap: 8 }}>
                {attachmentLinks.map((link, index) => (
                  <button
                    key={link}
                    type="button"
                    className="btn btn--outline"
                    onClick={() => openProtectedFile(link)}
                    style={{ minHeight: 44 }}
                  >
                    <Paperclip size={14} />
                    {attachmentLinks.length > 1 ? `Xem minh chứng (${index + 1})` : 'Xem minh chứng'}
                  </button>
                ))}
              </div>
            )}
          </>
        )}
        {/* The dialog closes with its X (or Esc); the one action here is to handle the request on its own page */}
        <div style={{ display: 'flex' }}>
          {canHandle && leave && (
            <button
              type="button"
              className="btn btn--primary btn--full"
              style={{ minHeight: 48 }}
              onClick={() => navigate('/teacher/leave-requests', { state: { requestId: leave.administrativeRequestId } })}
            >
              Xử lý đơn <SquareArrowOutUpRight size={15} aria-hidden="true" />
            </button>
          )}
        </div>
      </div>
    </GeometricModal>
  );
}
