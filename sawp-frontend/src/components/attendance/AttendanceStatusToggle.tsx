import { Check, Clock, FileCheck, UserX } from 'lucide-react';
import type { LucideIcon } from 'lucide-react';
import { AttendanceStatus } from '../../types/attendance.types';

interface Option {
  value: AttendanceStatus;
  label: string;
  tone: 'present' | 'late' | 'excused' | 'unexcused';
  icon: LucideIcon;
}

const OPTIONS: Option[] = [
  { value: AttendanceStatus.Present, label: 'Có mặt', tone: 'present', icon: Check },
  { value: AttendanceStatus.Late, label: 'Đi muộn', tone: 'late', icon: Clock },
  { value: AttendanceStatus.ExcusedAbsence, label: 'Vắng có phép', tone: 'excused', icon: FileCheck },
  { value: AttendanceStatus.UnexcusedAbsence, label: 'Vắng K.phép', tone: 'unexcused', icon: UserX },
];

interface Props {
  label: string;
  value: AttendanceStatus | null;
  excusedAllowed: boolean;
  disabled?: boolean;
  onChange: (value: AttendanceStatus) => void;
}

export function AttendanceStatusToggle({ label, value, excusedAllowed, disabled = false, onChange }: Props) {
  return (
    <div
      className="status-toggle"
      role="radiogroup"
      aria-label={label}
      style={{
        display: 'inline-flex',
        alignItems: 'center',
        background: '#F8FAFC',
        padding: 3,
        borderRadius: 'var(--radius-full)',
        border: '1.5px solid var(--color-input-border)',
        gap: 3,
        userSelect: 'none',
      }}
    >
      {OPTIONS.map((o) => {
        const isExcused = o.value === AttendanceStatus.ExcusedAbsence;
        const isUnexcused = o.value === AttendanceStatus.UnexcusedAbsence;
        const off = disabled || (isUnexcused && excusedAllowed);
        const Icon = o.icon;
        const isSelected = value === o.value;

        let bg = 'transparent';
        let color = '#475569';
        let border = '1.5px solid transparent';

        if (isSelected) {
          if (o.tone === 'present') {
            bg = '#D1FAE5';
            color = '#065F46';
            border = '1.5px solid #10B981';
          } else if (o.tone === 'late') {
            bg = '#FEF3C7';
            color = '#92400E';
            border = '1.5px solid #F59E0B';
          } else if (o.tone === 'excused') {
            bg = '#EDE9FE';
            color = '#5B21B6';
            border = '1.5px solid #8B5CF6';
          } else if (o.tone === 'unexcused') {
            bg = '#FCE7F3';
            color = '#9D174D';
            border = '1.5px solid #EC4899';
          }
        }

        return (
          <button
            key={o.value}
            type="button"
            role="radio"
            aria-checked={isSelected}
            disabled={off}
            className="status-toggle__btn"
            title={
              isExcused && !excusedAllowed
                ? 'Chưa có đơn trên hệ thống — tự động ghi chú "Xin phép ngoài hệ thống"'
                : isUnexcused && excusedAllowed
                ? 'Học sinh đã có đơn xin nghỉ được duyệt, không thể đánh dấu Vắng không phép'
                : o.label
            }
            onClick={() => onChange(o.value)}
            style={{
              display: 'inline-flex',
              alignItems: 'center',
              gap: 4,
              padding: '5px 10px',
              borderRadius: 'var(--radius-full)',
              border,
              background: bg,
              color: isSelected ? color : 'var(--text-primary)',
              fontSize: 'var(--type-helper)',
              fontWeight: isSelected ? 800 : 700,
              whiteSpace: 'nowrap',
              flexShrink: 0,
              cursor: off ? 'not-allowed' : 'pointer',
              opacity: off ? 0.35 : 1,
              transition: 'background-color 140ms ease, border-color 140ms ease, color 140ms ease',
            }}
          >
            <Icon size={14} strokeWidth={isSelected ? 2.5 : 2} />
            <span>{o.label}</span>
          </button>
        );
      })}
    </div>
  );
}
