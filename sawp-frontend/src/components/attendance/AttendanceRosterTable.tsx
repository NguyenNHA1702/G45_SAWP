import { MessageSquareText, PencilLine, Utensils } from 'lucide-react';
import type { AttendanceSheetEntry, AttendanceStatus, LeaveIndicator } from '../../types/attendance.types';
import type { DraftMap } from '../../hooks/useAttendanceSheet';
import { AttendanceStatusToggle } from './AttendanceStatusToggle';
import { LeaveBadge } from './LeaveBadge';
import { ATTENDANCE_STATUS, LEAVE_REQUEST_STATUS, LUNCH_CANCELLATION_SOURCE } from '../../constants/attendance';

interface Props {
  entries: AttendanceSheetEntry[];
  draft: DraftMap;
  disabled: boolean;
  onStatusChange: (studentId: number, status: AttendanceStatus) => void;
  onRemarksChange: (studentId: number, remarks: string) => void;
  onCorrect?: (entry: AttendanceSheetEntry) => void;
  /** School staff (OVR-10, UC-24 A1): shows the family contact column and opens the contact notes of a record. */
  onOpenContactNotes?: (entry: AttendanceSheetEntry) => void;
  /** Disables the contact note buttons, e.g. while the sheet has unsaved changes. */
  contactNotesDisabled?: boolean;
  /** 0-based index offset for paginated STT (#) display. */
  rowOffset?: number;
  /** OVR-74: opens a student's leave request on the same page from its badge. */
  onOpenLeave?: (leave: LeaveIndicator) => void;
}

/** A saved unexcused absence, or a record that still has contact notes as history (BR-62). */
const hasContactColumn = (e: AttendanceSheetEntry) =>
  e.recordId !== null && (e.status === ATTENDANCE_STATUS.UnexcusedAbsence || (e.contactNotes?.length ?? 0) > 0);

/** Whether a phone card needs its row of actions (correct the record, contact notes). */
function hasMobileActions(e: AttendanceSheetEntry, canCorrect: boolean, showContact: boolean): boolean {
  const canCorrectThis = canCorrect && e.recordId != null;
  const hasContactNotes = showContact && hasContactColumn(e);
  return canCorrectThis || hasContactNotes;
}

const notesInEffect = (e: AttendanceSheetEntry) => (e.contactNotes ?? []).filter((n) => !n.isSuperseded).length;

function renderContactStatus(e: AttendanceSheetEntry) {
  const count = notesInEffect(e);
  if (count > 0) {
    return (
      <span className="badge badge--mint" style={{ fontWeight: 700 }}>
        Đã liên hệ ({count})
      </span>
    );
  }
  if (e.status === ATTENDANCE_STATUS.UnexcusedAbsence) {
    return (
      <span className="badge badge--pink" style={{ fontWeight: 700 }}>
        Chưa liên hệ
      </span>
    );
  }
  return null;
}

const initials = (name: string) => {
  const parts = name.trim().split(/\s+/);
  return (parts.at(-1)?.[0] ?? '?').toUpperCase();
};

function renderLunchBadge(e: AttendanceSheetEntry) {
  if (e.hasLunch) {
    return (
      <span className="badge badge--mint" style={{ fontWeight: 700 }}>
        <Utensils size={12} aria-hidden="true" /> Có ăn
      </span>
    );
  }
  if (e.lunchCancelledBy === LUNCH_CANCELLATION_SOURCE.Attendance) {
    return (
      <span className="badge badge--pink" style={{ fontWeight: 700 }} title="Suất ăn đã trừ do học sinh vắng">
        Đã trừ
      </span>
    );
  }
  if (e.lunchCancelledBy === LUNCH_CANCELLATION_SOURCE.Leave || e.lunchCancelledBy === LUNCH_CANCELLATION_SOURCE.Parent || e.lunchCancelledBy === LUNCH_CANCELLATION_SOURCE.Staff) {
    return (
      <span
        className="badge"
        style={{
          fontWeight: 600,
          background: '#F1F5F9',
          color: 'var(--text-secondary)',
        }}
        title={
          e.lunchCancelledBy === LUNCH_CANCELLATION_SOURCE.Leave
            ? 'Không ăn (suất ăn đã hủy theo đơn xin nghỉ được duyệt)'
            : 'Không ăn (đã hủy suất ăn bán trú)'
        }
      >
        Không ăn
      </span>
    );
  }
  return <span style={{ color: 'var(--text-secondary)' }}>—</span>;
}

export function AttendanceRosterTable({
  entries,
  draft,
  disabled,
  onStatusChange,
  onRemarksChange,
  onCorrect,
  onOpenContactNotes,
  contactNotesDisabled = false,
  rowOffset = 0,
  onOpenLeave,
}: Props) {
  const showContact = onOpenContactNotes !== undefined;
  return (
    <>
      <div
        className="card roster-card roster-desktop-wrap"
        style={{
          border: 'var(--border-subtle)',
          boxShadow: 'var(--shadow-soft)',
          borderRadius: 'var(--radius-md)',
          background: 'var(--color-card)',
          padding: 0,
          overflow: 'hidden',
          marginBottom: 24,
        }}
      >
        <div style={{ overflowX: 'auto' }}>
        <table className="table roster-table" style={{ width: '100%', borderCollapse: 'collapse', fontSize: 'var(--type-helper)' }}>
          <thead>
            <tr style={{ borderBottom: 'var(--border-subtle)', background: '#F8FAFC' }}>
              <th scope="col" style={{ padding: '10px 6px', textAlign: 'center', width: 34, fontWeight: 800 }}>#</th>
              <th scope="col" style={{ padding: '10px 8px', textAlign: 'left', minWidth: 160, fontWeight: 800 }}>Học sinh</th>
              <th scope="col" style={{ padding: '10px 6px', textAlign: 'center', width: 62, fontWeight: 800 }}>Ăn trưa</th>
              <th scope="col" style={{ padding: '10px 8px', textAlign: 'center', minWidth: 216, fontWeight: 800 }}>Trạng thái buổi học</th>
              <th scope="col" style={{ padding: '10px 8px', textAlign: 'left', minWidth: 210, fontWeight: 800 }}>Đơn nghỉ / Ghi chú</th>
              {onCorrect && (
                <th scope="col" style={{ padding: '10px 6px', textAlign: 'center', width: 72, fontWeight: 800 }}>Sửa</th>
              )}
              {showContact && (
                <th scope="col" style={{ padding: '10px 6px', textAlign: 'center', width: 108, fontWeight: 800 }}>Liên hệ GĐ</th>
              )}
            </tr>
          </thead>
          <tbody>
            {entries.map((e, i) => {
              const row = draft[e.studentId];
              return (
                <tr
                  key={e.studentId}
                  className={row?.status ? '' : 'is-unmarked'}
                >
                  <td style={{ padding: '10px 6px', textAlign: 'center', fontWeight: 600 }}>{rowOffset + i + 1}</td>
                  <td style={{ padding: '10px 8px' }}>
                    <div className="student-cell" style={{ display: 'flex', alignItems: 'center', gap: 8 }}>
                      <span
                        className="avatar"
                        aria-hidden="true"
                        style={{
                          width: 30,
                          height: 30,
                          borderRadius: '50%',
                          border: '1px solid #C4B5FD',
                          display: 'grid',
                          placeItems: 'center',
                          fontWeight: 700,
                          fontSize: 'var(--type-helper)',
                          background: '#EDE9FE',
                          color: 'var(--text-link)',
                          flexShrink: 0,
                        }}
                      >
                        {initials(e.fullName)}
                      </span>
                      <div style={{ minWidth: 0 }}>
                        <strong style={{ display: 'block', fontSize: 'var(--type-helper)', color: 'var(--text-primary)' }}>{e.fullName}</strong>
                        <span style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', fontWeight: 600 }}>{e.studentCode}</span>
                      </div>
                    </div>
                  </td>
                  <td style={{ padding: '10px 6px', textAlign: 'center' }}>{renderLunchBadge(e)}</td>
                  <td style={{ padding: '8px 6px', textAlign: 'center' }}>
                    <AttendanceStatusToggle
                      label={`Trạng thái của ${e.fullName}`}
                      value={row?.status ?? null}
                      excusedAllowed={e.leave?.status === LEAVE_REQUEST_STATUS.Approved}
                      disabled={disabled}
                      onChange={(s) => onStatusChange(e.studentId, s)}
                    />
                  </td>
                  <td style={{ padding: '8px 8px' }}>
                    {/* OVR-74: a student with a leave request shows the request (a button) above the remark; the remark stays */}
                    <div style={{ display: 'flex', flexDirection: 'column', gap: 6 }}>
                      {e.leave && <LeaveBadge leave={e.leave} onOpen={onOpenLeave} fullWidth />}
                      <input
                        id={`remarks-${e.studentId}`}
                        className="input input--sm"
                        maxLength={500}
                        placeholder="Ghi chú thêm…"
                        value={row?.remarks ?? ''}
                        disabled={disabled}
                        onChange={(ev) => onRemarksChange(e.studentId, ev.target.value)}
                        aria-label={`Ghi chú cho ${e.fullName}`}
                        style={{
                          borderRadius: 'var(--radius-sm)',
                          border: '1.5px solid var(--color-input-border)',
                          fontSize: 'var(--type-helper)',
                          padding: '6px 8px',
                          width: '100%',
                          boxSizing: 'border-box',
                        }}
                      />
                    </div>
                  </td>
                  {onCorrect && (
                    <td style={{ padding: '8px 6px', textAlign: 'center' }}>
                      {e.recordId != null ? (
                        <button
                          type="button"
                          className="btn btn--secondary btn--sm"
                          onClick={() => onCorrect(e)}
                          style={{
                            borderRadius: 'var(--radius-full)',
                            fontWeight: 600,
                            display: 'inline-flex',
                            alignItems: 'center',
                            gap: 4,
                            padding: '4px 10px',
                            whiteSpace: 'nowrap',
                          }}
                        >
                          <PencilLine size={13} />
                          Sửa
                        </button>
                      ) : (
                        <span style={{ color: 'var(--text-secondary)', fontSize: 'var(--type-helper)' }}>—</span>
                      )}
                    </td>
                  )}
                  {showContact && (
                    <td style={{ padding: '8px 6px', textAlign: 'center' }} data-testid={`contact-cell-${e.studentId}`}>
                      {hasContactColumn(e) ? (
                        <div style={{ display: 'flex', flexDirection: 'column', alignItems: 'center', gap: 4 }}>
                          {renderContactStatus(e)}
                          <button
                            type="button"
                            className="btn btn--secondary btn--sm"
                            onClick={() => onOpenContactNotes(e)}
                            disabled={contactNotesDisabled}
                            aria-label={`Ghi chú liên hệ của ${e.fullName}`}
                            style={{
                              borderRadius: 'var(--radius-full)',
                              fontWeight: 600,
                              fontSize: 'var(--type-helper)',
                              padding: '4px 10px',
                              display: 'inline-flex',
                              alignItems: 'center',
                              gap: 4,
                              whiteSpace: 'nowrap',
                            }}
                          >
                            <MessageSquareText size={13} aria-hidden="true" /> Liên hệ
                          </button>
                        </div>
                      ) : (
                        <span style={{ color: 'var(--text-secondary)' }}>—</span>
                      )}
                    </td>
                  )}
                </tr>
              );
            })}
          </tbody>
        </table>
      </div>
    </div>

    {/* Mobile Card List (<= 768px) */}
    <div className="roster-mobile-list">
      {entries.map((e, i) => {
        const row = draft[e.studentId];
        const unmarked = !row?.status;
        return (
          <div
            key={e.studentId}
            className={`card roster-mobile-card ${unmarked ? 'roster-mobile-card--unmarked' : ''}`}
          >
            <div className="roster-mobile-card__head">
              <div style={{ display: 'flex', alignItems: 'center', gap: 10, minWidth: 0, flex: 1 }}>
                <span className="roster-mobile-card__stt">{rowOffset + i + 1}</span>
                <span className="roster-mobile-card__avatar" aria-hidden="true">
                  {initials(e.fullName)}
                </span>
                <div style={{ minWidth: 0 }}>
                  <strong style={{ display: 'block', fontSize: 'var(--type-helper)', color: 'var(--text-primary)', overflow: 'hidden', textOverflow: 'ellipsis', whiteSpace: 'nowrap' }}>
                    {e.fullName}
                  </strong>
                  <span style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)', fontWeight: 600 }}>
                    {e.studentCode}
                  </span>
                </div>
              </div>
              <div style={{ display: 'flex', alignItems: 'center', gap: 6, flexWrap: 'wrap', justifyContent: 'flex-end' }}>
                {renderLunchBadge(e)}
              </div>
            </div>

            <AttendanceStatusToggle
              label={`Trạng thái của ${e.fullName}`}
              value={row?.status ?? null}
              excusedAllowed={e.leave?.status === LEAVE_REQUEST_STATUS.Approved}
              disabled={disabled}
              onChange={(s) => onStatusChange(e.studentId, s)}
            />

            {/* OVR-74: a student with a leave request shows the request (a button) on its own row; the remark stays */}
            {e.leave && <LeaveBadge leave={e.leave} onOpen={onOpenLeave} fullWidth />}

            <input
              className="input input--sm"
              maxLength={500}
              placeholder="Ghi chú thêm…"
              value={row?.remarks ?? ''}
              disabled={disabled}
              onChange={(ev) => onRemarksChange(e.studentId, ev.target.value)}
              aria-label={`Ghi chú cho ${e.fullName}`}
              style={{
                borderRadius: 'var(--radius-sm)',
                border: '1.5px solid var(--color-input-border)',
                fontSize: 'var(--type-helper)',
                padding: '6px 10px',
                width: '100%',
                boxSizing: 'border-box',
              }}
            />

            {hasMobileActions(e, onCorrect !== undefined, showContact) && (
              <div className="roster-mobile-card__actions">
                {onCorrect && e.recordId != null && (
                  <button type="button" className="btn btn--secondary btn--sm" onClick={() => onCorrect(e)}>
                    <PencilLine size={13} aria-hidden="true" /> Sửa
                  </button>
                )}
                {showContact && hasContactColumn(e) && (
                  <button
                    type="button"
                    className="btn btn--secondary btn--sm"
                    onClick={() => onOpenContactNotes(e)}
                    disabled={contactNotesDisabled}
                    aria-label={`Ghi chú liên hệ của ${e.fullName}`}
                  >
                    <MessageSquareText size={13} aria-hidden="true" /> Ghi chú liên hệ
                  </button>
                )}
              </div>
            )}
          </div>
        );
      })}
    </div>
    </>
  );
}
