import { ChevronRight, FileText } from 'lucide-react';
import type { LeaveIndicator } from '../../types/attendance.types';
import { formatViDate } from '../../utils/date';

/**
 * OVR-74: what the Teacher reads about a student's leave request: who asked, and where the request stands. "Chưa xem
 * xét" tells the homeroom Teacher that the request waits for them.
 */
function leaveTextOf(leave: LeaveIndicator): string {
  if (leave.status === 'Approved') return 'Phụ huynh xin nghỉ – Đã duyệt';
  if (leave.status === 'Rejected') return 'Phụ huynh xin nghỉ – Không duyệt';
  if (leave.status === 'UnderReview') return 'Phụ huynh xin nghỉ – Chờ BGH duyệt';
  if (leave.status === 'NeedMoreInfo') return 'Phụ huynh xin nghỉ – Chờ bổ sung';
  return 'Phụ huynh xin nghỉ – Chưa xem xét';
}

/**
 * The colours of the button. A waiting request needs the Teacher's attention: amber (never the green of "done"). An
 * approved request is violet, a rejected one pink.
 */
function leaveColoursOf(leave: LeaveIndicator): { background: string; border: string } {
  if (leave.status === 'Approved') return { background: 'var(--color-accent-soft)', border: 'var(--color-accent)' };
  if (leave.status === 'Rejected') return { background: 'var(--color-secondary-soft)', border: 'var(--color-secondary)' };
  return { background: 'var(--color-tertiary-soft)', border: 'var(--color-tertiary)' };
}

interface LeaveBadgeProps {
  leave: LeaveIndicator | null;
  /** OVR-74: opens the request on the same page. Without it the state is shown as plain text. */
  onOpen?: (leave: LeaveIndicator) => void;
  /** Fills the width of its row (the phone card). */
  fullWidth?: boolean;
}

export function LeaveBadge({ leave, onOpen, fullWidth = false }: LeaveBadgeProps) {
  if (!leave) return <span className="badge badge--muted">—</span>;
  const text = leaveTextOf(leave);
  const tooltip = `${leave.requestNumber}: ${formatViDate(leave.startDate)} → ${formatViDate(leave.endDate)}\n${leave.reason}`;
  if (!onOpen) {
    return (
      <span className="badge badge--amber" title={tooltip}>
        {text}
      </span>
    );
  }
  const colours = leaveColoursOf(leave);
  return (
    <button
      type="button"
      className="btn btn--sm"
      title={tooltip}
      aria-label={`${text}: mở đơn ${leave.requestNumber}`}
      data-testid={`leave-badge-${leave.administrativeRequestId}`}
      onClick={() => onOpen(leave)}
      style={{
        display: 'inline-flex',
        alignItems: 'center',
        justifyContent: 'space-between',
        gap: 6,
        width: fullWidth ? '100%' : undefined,
        minHeight: 44,
        padding: '6px 10px',
        // A clear button (Carbon): a dark border and a shadow like the app's other buttons, the status colour as the fill
        borderRadius: 10,
        border: '1.5px solid var(--color-fg)',
        borderLeft: `6px solid ${colours.border}`,
        background: colours.background,
        color: 'var(--text-primary)',
        fontWeight: 700,
        fontSize: 'var(--type-helper)',
        boxShadow: '2px 2px 0 0 var(--color-fg)',
        cursor: 'pointer',
        textAlign: 'left',
      }}
    >
      <span style={{ display: 'inline-flex', alignItems: 'center', gap: 6 }}>
        <FileText size={15} aria-hidden="true" />
        {text}
      </span>
      <ChevronRight size={16} aria-hidden="true" />
    </button>
  );
}
