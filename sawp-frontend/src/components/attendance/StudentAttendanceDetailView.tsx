import React, { useMemo, useState } from 'react';
import { CalendarDays, ChevronDown, ChevronUp, Filter, Phone } from 'lucide-react';
import type { AttendanceDay, AttendanceStatus, StudentAttendanceHistory } from '../../types/attendance.types';
import { AttendanceSummaryBar } from './AttendanceSummaryBar';
import { SYSTEM_MESSAGES } from '../../constants/messages';
import { PhoneContact } from '../common/PhoneContact';

const TONE: Record<AttendanceStatus, string> = {
  Present: 'var(--status-present)',
  Late: 'var(--status-late)',
  ExcusedAbsence: 'var(--status-excused)',
  UnexcusedAbsence: 'var(--status-unexcused)',
};

const SEVERITY: Record<AttendanceStatus, number> = {
  Present: 0,
  Late: 1,
  ExcusedAbsence: 2,
  UnexcusedAbsence: 3,
};

const STATUS_LABEL: Record<AttendanceStatus, string> = {
  Present: 'Có mặt',
  Late: 'Đi muộn',
  ExcusedAbsence: 'Vắng có phép',
  UnexcusedAbsence: 'Vắng K.phép',
};

const STATUS_BADGE_STYLE: Record<AttendanceStatus, { bg: string; color: string }> = {
  Present: { bg: '#D1FAE5', color: 'var(--text-success)' },
  Late: { bg: '#FEF3C7', color: 'var(--text-warning)' },
  ExcusedAbsence: { bg: '#EDE9FE', color: 'var(--text-link)' },
  UnexcusedAbsence: { bg: '#FCE7F3', color: 'var(--text-on-fill)' },
};

const WEEKDAY_VI = ['CN', 'T2', 'T3', 'T4', 'T5', 'T6', 'T7'] as const;

const formatViDate = (iso: string): string => {
  const [y, m, d] = iso.slice(0, 10).split('-');
  return d && m && y ? `${d}/${m}/${y}` : iso;
};

const weekdayLabel = (iso: string): string => {
  const [y, m, d] = iso.slice(0, 10).split('-').map(Number);
  if (!y || !m || !d) return '';
  return WEEKDAY_VI[new Date(y, m - 1, d).getDay()];
};

function StatusChip({ status }: { status?: AttendanceStatus }) {
  if (!status) {
    return <span style={{ color: 'var(--text-secondary)', fontSize: 'var(--type-helper)' }}>—</span>;
  }
  const st = STATUS_BADGE_STYLE[status];
  return (
    <span
      className="badge"
      style={{
        background: st.bg,
        color: st.color,
        border: '1px solid rgba(30, 41, 59, 0.18)',
        fontWeight: 700,
        fontSize: 'var(--type-helper)',
      }}
    >
      {STATUS_LABEL[status]}
    </span>
  );
}

interface DayGroup {
  date: string;
  morning?: AttendanceDay;
  afternoon?: AttendanceDay;
  hasIssue: boolean;
}

interface Props {
  data: StudentAttendanceHistory;
  /** Optional YYYY-MM to render the monthly calendar grid above the daily log table. */
  month?: string;
  /** Homeroom teacher name & phone for quick contact on unexcused absences (parent view). */
  teacherName?: string | null;
  teacherPhone?: string | null;
}

export function StudentAttendanceDetailView({ data, month, teacherName, teacherPhone }: Props) {
  // Whose number the phone buttons call, for screen readers
  const teacherOwnerLabel = teacherName ? `giáo viên chủ nhiệm ${teacherName}` : 'giáo viên chủ nhiệm';
  const [filterMode, setFilterMode] = useState<'all' | 'issues'>('all');
  const [selectedDate, setSelectedDate] = useState<string | null>(null);

  const byDate = useMemo(() => {
    const map = new Map<string, AttendanceDay[]>();
    for (const d of data.days ?? []) {
      const key = d.date.slice(0, 10);
      map.set(key, [...(map.get(key) ?? []), d]);
    }
    return map;
  }, [data.days]);

  const dayRows = useMemo<DayGroup[]>(() => {
    const entries = Array.from(byDate.entries()).sort((a, b) => b[0].localeCompare(a[0]));
    return entries.map(([date, list]) => {
      const morning = list.find((x) => x.session === 'Morning');
      const afternoon = list.find((x) => x.session === 'Afternoon');
      const hasIssue = list.some((x) => x.status !== 'Present');
      return { date, morning, afternoon, hasIssue };
    });
  }, [byDate]);

  const filteredRows = useMemo(() => {
    if (filterMode === 'issues') return dayRows.filter((r) => r.hasIssue);
    return dayRows;
  }, [dayRows, filterMode]);

  const issueCount = useMemo(() => dayRows.filter((r) => r.hasIssue).length, [dayRows]);

  let calendarGrid: React.ReactNode = null;
  if (month) {
    const [y, m] = month.split('-').map(Number);
    if (y && m) {
      const daysInMonth = new Date(y, m, 0).getDate();
      const offset = (new Date(y, m - 1, 1).getDay() + 6) % 7;
      calendarGrid = (
        <div
          className="card"
          style={{
            marginTop: 16,
            border: 'var(--border-subtle)',
            boxShadow: 'var(--shadow-soft)',
            borderRadius: 'var(--radius-md)',
          }}
        >
          {/* minmax(0, 1fr): the seven columns share the width and may shrink below their content, so the month fits a
              320 px screen (docs/ui-guidelines.md, no sideways scroll); the gap shrinks with the screen too */}
          <div style={{ display: 'grid', gridTemplateColumns: 'repeat(7, minmax(0, 1fr))', gap: 'clamp(3px, 1.5vw, 8px)' }}>
            {['T2', 'T3', 'T4', 'T5', 'T6', 'T7', 'CN'].map((d) => (
              <div
                key={d}
                style={{
                  textAlign: 'center',
                  fontWeight: 800,
                  padding: '4px 0',
                  color: 'var(--text-secondary)',
                  fontSize: 'var(--type-helper)',
                }}
              >
                {d}
              </div>
            ))}
            {Array.from({ length: offset }).map((_, i) => (
              <span key={`e${i}`} />
            ))}
            {Array.from({ length: daysInMonth }).map((_, i) => {
              const iso = `${month}-${String(i + 1).padStart(2, '0')}`;
              const sessions = byDate.get(iso) ?? [];
              const rec = sessions.reduce<AttendanceDay | undefined>(
                (worst, d) => (!worst || SEVERITY[d.status] > SEVERITY[worst.status] ? d : worst),
                undefined,
              );
              const isDarkBg = rec && (rec.status === 'ExcusedAbsence' || rec.status === 'UnexcusedAbsence');
              const isSelected = selectedDate === iso;
              return (
                <button
                  key={iso}
                  type="button"
                  // A day without a record has nothing to show: it is not a button that does nothing
                  disabled={!rec}
                  aria-pressed={rec ? isSelected : undefined}
                  onClick={() => {
                    if (!rec) return;
                    setFilterMode('all');
                    setSelectedDate(iso);
                    document.getElementById(`att-row-${iso}`)?.scrollIntoView({ behavior: 'smooth', block: 'center' });
                  }}
                  title={sessions
                    .map((d) => `${d.session === 'Morning' ? 'Sáng' : 'Chiều'}: ${STATUS_LABEL[d.status]}${d.remarks ? ' – ' + d.remarks : ''}`)
                    .join('\n')}
                  style={{
                    aspectRatio: '1',
                    minWidth: 0,
                    padding: 0,
                    display: 'grid',
                    placeItems: 'center',
                    fontWeight: 700,
                    fontSize: 'var(--type-body)',
                    border: isSelected ? '2.5px solid var(--color-accent)' : '1px solid rgba(30, 41, 59, 0.18)',
                    borderRadius: 10,
                    boxShadow: isSelected ? '0 0 0 2px var(--color-accent-soft)' : 'none',
                    background: rec ? TONE[rec.status] : 'var(--color-muted)',
                    color: isDarkBg ? 'var(--text-inverse)' : 'var(--text-primary)',
                    cursor: rec ? 'pointer' : 'default',
                  }}
                >
                  {i + 1}
                </button>
              );
            })}
          </div>

          <div
            style={{
              display: 'flex',
              flexWrap: 'wrap',
              gap: 16,
              marginTop: 20,
              paddingTop: 16,
              borderTop: '1px dashed var(--color-border)',
              fontSize: 'var(--type-helper)',
            }}
          >
            <div style={{ display: 'flex', alignItems: 'center', gap: 6 }}>
              <span style={{ width: 14, height: 14, borderRadius: 4, border: '1.5px solid var(--color-fg)', background: 'var(--status-present)' }} />
              <span>Có mặt</span>
            </div>
            <div style={{ display: 'flex', alignItems: 'center', gap: 6 }}>
              <span style={{ width: 14, height: 14, borderRadius: 4, border: '1.5px solid var(--color-fg)', background: 'var(--status-late)' }} />
              <span>Đi muộn</span>
            </div>
            <div style={{ display: 'flex', alignItems: 'center', gap: 6 }}>
              <span style={{ width: 14, height: 14, borderRadius: 4, border: '1.5px solid var(--color-fg)', background: 'var(--status-excused)' }} />
              <span>Vắng có phép</span>
            </div>
            <div style={{ display: 'flex', alignItems: 'center', gap: 6 }}>
              <span style={{ width: 14, height: 14, borderRadius: 4, border: '1.5px solid var(--color-fg)', background: 'var(--status-unexcused)' }} />
              <span>Vắng không phép</span>
            </div>
            <div style={{ display: 'flex', alignItems: 'center', gap: 6 }}>
              <span style={{ width: 14, height: 14, borderRadius: 4, border: '1.5px solid var(--color-fg)', background: 'var(--color-muted)' }} />
              <span>Chưa có dữ liệu / Ngày nghỉ</span>
            </div>
          </div>
        </div>
      );
    }
  }

  return (
    <div>
      <AttendanceSummaryBar summary={data.summary} totalLabel="Tổng số buổi" />

      {data.days.length === 0 ? (
        <div className="card empty-state" style={{ marginTop: 16 }}>
          {SYSTEM_MESSAGES.MSG43.content}
        </div>
      ) : (
        <>
          {calendarGrid}

          {/* Nhật ký chi tiết: Đi ngày nào – Nghỉ ngày nào */}
          <div
            className="card"
            style={{
              marginTop: 20,
              padding: 0,
              overflow: 'hidden',
              border: 'var(--border-subtle)',
              boxShadow: 'var(--shadow-soft)',
              borderRadius: 'var(--radius-md)',
            }}
          >
            <div
              style={{
                display: 'flex',
                flexWrap: 'wrap',
                alignItems: 'center',
                justifyContent: 'space-between',
                gap: 12,
                padding: '14px 18px',
                borderBottom: 'var(--border-subtle)',
                background: '#F8FAFC',
              }}
            >
              <div style={{ display: 'flex', alignItems: 'center', gap: 8, fontWeight: 700, fontSize: 'var(--type-helper)' }}>
                <CalendarDays size={18} />
                <span>Nhật ký chuyên cần từng ngày</span>
              </div>

              <div style={{ display: 'flex', flexWrap: 'wrap', alignItems: 'center', gap: 8 }}>
                <button
                  type="button"
                  className={`btn btn--sm ${filterMode === 'all' ? 'btn--primary' : 'btn--secondary'}`}
                  aria-pressed={filterMode === 'all'}
                  onClick={() => setFilterMode('all')}
                >
                  <Filter size={13} /> Tất cả ({dayRows.length} ngày)
                </button>
                <button
                  type="button"
                  className={`btn btn--sm ${filterMode === 'issues' ? 'btn--primary' : 'btn--secondary'}`}
                  aria-pressed={filterMode === 'issues'}
                  onClick={() => setFilterMode('issues')}
                >
                  Nghỉ / Muộn ({issueCount})
                </button>
              </div>
            </div>

            {filteredRows.length === 0 ? (
              <div style={{ padding: 28, textAlign: 'center', color: 'var(--text-secondary)', fontSize: 'var(--type-helper)' }}>
                Không có ngày nghỉ hay đi muộn nào trong khoảng thời gian này.
              </div>
            ) : (
              <>
                <div className="desktop-only-table table-scroll-cue">
                  <table className="table" style={{ width: '100%', minWidth: 620, borderCollapse: 'collapse', fontSize: 'var(--type-helper)' }}>
                    <thead>
                      <tr style={{ borderBottom: 'var(--border-subtle)', background: '#FFFFFF', whiteSpace: 'nowrap' }}>
                        <th scope="col" style={{ padding: '10px 14px', textAlign: 'left', fontWeight: 700 }}>Ngày</th>
                        <th scope="col" style={{ padding: '10px 12px', textAlign: 'center', fontWeight: 700 }}>Thứ</th>
                        <th scope="col" style={{ padding: '10px 14px', textAlign: 'center', fontWeight: 700 }}>Buổi sáng</th>
                        <th scope="col" style={{ padding: '10px 14px', textAlign: 'center', fontWeight: 700 }}>Buổi chiều</th>
                        <th scope="col" style={{ padding: '10px 14px', textAlign: 'center', minWidth: 100, fontWeight: 700 }}>Đơn nghỉ</th>
                        <th scope="col" style={{ padding: '10px 14px', textAlign: 'left', minWidth: 160, fontWeight: 700 }}>Ghi chú</th>
                      </tr>
                    </thead>
                  <tbody>
                    {filteredRows.map((r) => {
                      const leave = r.morning?.leaveRequestNumber || r.afternoon?.leaveRequestNumber;
                      const remarks = [
                        r.morning?.remarks ? `Sáng: ${r.morning.remarks}` : '',
                        r.afternoon?.remarks ? `Chiều: ${r.afternoon.remarks}` : '',
                      ]
                        .filter(Boolean)
                        .join(' · ');
                      const hasUnexcused =
                        r.morning?.status === 'UnexcusedAbsence' || r.afternoon?.status === 'UnexcusedAbsence';
                      const canContactTeacher = hasUnexcused && !!teacherPhone;
                      const isExpanded = selectedDate === r.date;
                      return (
                        <React.Fragment key={r.date}>
                          <tr
                            id={`att-row-${r.date}`}
                            onClick={() => {
                              if (canContactTeacher) {
                                setSelectedDate(isExpanded ? null : r.date);
                              }
                            }}
                            style={{
                              borderBottom: isExpanded && canContactTeacher ? 'none' : '1px solid var(--color-border)',
                              background: isExpanded ? '#EDE9FE' : r.hasIssue ? '#FFFBEB' : 'transparent',
                              cursor: canContactTeacher ? 'pointer' : 'default',
                            }}
                          >
                            <td style={{ padding: '10px 14px', fontWeight: 700, whiteSpace: 'nowrap' }}>
                              {formatViDate(r.date)}
                            </td>
                            <td style={{ padding: '10px 12px', textAlign: 'center', fontWeight: 600 }}>
                              {weekdayLabel(r.date)}
                            </td>
                            <td style={{ padding: '10px 14px', textAlign: 'center' }}>
                              <StatusChip status={r.morning?.status} />
                            </td>
                            <td style={{ padding: '10px 14px', textAlign: 'center' }}>
                              <StatusChip status={r.afternoon?.status} />
                            </td>
                            <td style={{ padding: '10px 14px', textAlign: 'center', fontWeight: 600, fontSize: 'var(--type-helper)' }}>
                              {leave || '—'}
                            </td>
                            <td style={{ padding: '10px 14px', color: 'var(--text-primary)', fontSize: 'var(--type-helper)' }}>
                              <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 8, flexWrap: 'wrap' }}>
                                <span>{remarks || '—'}</span>
                                {canContactTeacher && (
                                  <button
                                    type="button"
                                    className="btn btn--secondary btn--sm"
                                    onClick={(e) => {
                                      e.stopPropagation();
                                      setSelectedDate(isExpanded ? null : r.date);
                                    }}
                                    style={{ padding: '2px 8px', fontSize: 'var(--type-helper)', minHeight: 24, borderRadius: 'var(--radius-full)' }}
                                  >
                                    <Phone size={11} /> Liên hệ GVCN
                                    {isExpanded ? <ChevronUp size={12} /> : <ChevronDown size={12} />}
                                  </button>
                                )}
                              </div>
                            </td>
                          </tr>
                          {isExpanded && canContactTeacher && (
                            <tr style={{ borderBottom: '1px solid var(--color-border)', background: '#F5F3FF' }}>
                              <td colSpan={6} style={{ padding: '10px 16px' }}>
                                <div style={{ display: 'flex', alignItems: 'center', justifyContent: 'space-between', gap: 12, flexWrap: 'wrap' }}>
                                  <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-primary)' }}>
                                    <strong>Vắng không phép ngày {formatViDate(r.date)}</strong>
                                    {teacherName ? ` — Liên hệ GVCN ${teacherName}:` : ' — Liên hệ GVCN:'}
                                  </div>
                                  <PhoneContact phone={teacherPhone} ownerLabel={teacherOwnerLabel} compact />
                                </div>
                              </td>
                            </tr>
                          )}
                        </React.Fragment>
                      );
                    })}
                  </tbody>
                </table>
              </div>

                {/* Mobile Daily Cards (<= 768px) */}
                <div className="mobile-only-cards" style={{ padding: 12 }}>
                  {filteredRows.map((r) => {
                    const leave = r.morning?.leaveRequestNumber || r.afternoon?.leaveRequestNumber;
                    const remarks = [
                      r.morning?.remarks ? `Sáng: ${r.morning.remarks}` : '',
                      r.afternoon?.remarks ? `Chiều: ${r.afternoon.remarks}` : '',
                    ]
                      .filter(Boolean)
                      .join(' · ');
                    const hasUnexcused =
                      r.morning?.status === 'UnexcusedAbsence' || r.afternoon?.status === 'UnexcusedAbsence';
                    const canContactTeacher = hasUnexcused && !!teacherPhone;
                    const isExpanded = selectedDate === r.date;
                    return (
                      <div
                        key={`mob-${r.date}`}
                        style={{
                          padding: 12,
                          borderRadius: 'var(--radius-sm)',
                          border: '1px solid var(--color-border)',
                          background: isExpanded ? '#F5F3FF' : r.hasIssue ? '#FFFBEB' : '#FFFFFF',
                          display: 'flex',
                          flexDirection: 'column',
                          gap: 8,
                        }}
                      >
                        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', gap: 8 }}>
                          <strong style={{ fontSize: 'var(--type-helper)' }}>
                            {weekdayLabel(r.date)}, {formatViDate(r.date)}
                          </strong>
                          {leave && <span className="badge badge--violet">Đơn {leave}</span>}
                        </div>
                        <div style={{ display: 'flex', flexWrap: 'wrap', gap: 10, alignItems: 'center', fontSize: 'var(--type-helper)' }}>
                          <span>Sáng: <StatusChip status={r.morning?.status} /></span>
                          <span>Chiều: <StatusChip status={r.afternoon?.status} /></span>
                        </div>
                        {remarks && (
                          <div style={{ fontSize: 'var(--type-helper)', color: 'var(--text-primary)', lineHeight: 1.4 }}>{remarks}</div>
                        )}
                        {canContactTeacher && (
                          <div>
                            <button
                              type="button"
                              className="btn btn--secondary btn--sm"
                              onClick={() => setSelectedDate(isExpanded ? null : r.date)}
                              style={{ width: '100%' }}
                            >
                              <Phone size={13} /> Liên hệ GVCN {teacherName || ''}
                              {isExpanded ? <ChevronUp size={13} /> : <ChevronDown size={13} />}
                            </button>
                            {isExpanded && (
                              <div style={{ marginTop: 8 }}>
                                <PhoneContact phone={teacherPhone} ownerLabel={teacherOwnerLabel} compact />
                              </div>
                            )}
                          </div>
                        )}
                      </div>
                    );
                  })}
                </div>
              </>
            )}
          </div>
        </>
      )}
    </div>
  );
}
