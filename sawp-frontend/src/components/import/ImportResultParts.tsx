import React from 'react';
import { Download } from 'lucide-react';
import type { ImportMessageDto, ImportRowOutcome } from '../../types/import.types';
import { OUTCOME_META, OUTCOME_ORDER, type OutcomeFilter } from '../../utils/importResult';

// Import workflow: planned redesign, see docs/import-workflow-redesign.md. Do not change the import flow, its
// validation messages or its result model unless the team agreed on the task; keep the rules listed there.

export const OutcomeBadge: React.FC<{ outcome: ImportRowOutcome }> = ({ outcome }) => (
  <span className={OUTCOME_META[outcome].badge}>{OUTCOME_META[outcome].label}</span>
);

/** One counter per outcome; clicking a counter shows only those rows ("Tất cả" shows every row). */
export const OutcomeFilterBar: React.FC<{
  outcomes: ImportRowOutcome[];
  value: OutcomeFilter;
  onChange: (next: OutcomeFilter) => void;
}> = ({ outcomes, value, onChange }) => {
  const counts = OUTCOME_ORDER.map((o) => ({ outcome: o, count: outcomes.filter((x) => x === o).length })).filter(
    (c) => c.count > 0,
  );
  const button = (key: OutcomeFilter, label: string, count: number, className: string) => (
    <button
      key={key}
      type="button"
      className={`${className} import-filter`}
      aria-pressed={value === key}
      onClick={() => onChange(key)}
      style={{ cursor: 'pointer', outline: value === key ? '2px solid var(--color-fg)' : undefined }}
    >
      {label}: <strong>{count}</strong>
    </button>
  );
  return (
    <div role="group" aria-label="Lọc theo kết quả" style={{ display: 'flex', gap: 8, flexWrap: 'wrap' }}>
      {button('All', 'Tất cả', outcomes.length, 'badge badge--muted')}
      {counts.map((c) => button(c.outcome, OUTCOME_META[c.outcome].label, c.count, OUTCOME_META[c.outcome].badge))}
    </div>
  );
};

/**
 * The result files of an import, the same in every import dialog. Before confirming: the check result (every row and
 * what the import will do) and, when rows are refused, the refused rows to fix and import again. After confirming: the
 * import result (every row and what was done). Each file is the import template with a "Kết quả" column.
 */
export const ImportDownloads: React.FC<{
  confirmed: boolean;
  refusedCount: number;
  busy?: boolean;
  onCheck: () => void;
  onRefused: () => void;
  onResult: () => void;
}> = ({ confirmed, refusedCount, busy = false, onCheck, onRefused, onResult }) => {
  const button = (label: string, onClick: () => void) => (
    <button type="button" className="btn btn--secondary btn--sm" onClick={onClick} disabled={busy}>
      <Download size={14} /> {label}
    </button>
  );
  return (
    <div role="group" aria-label="Tải tệp kết quả" style={{ display: 'flex', gap: 8, flexWrap: 'wrap', alignItems: 'center' }}>
      {confirmed ? (
        <>
          {button('Tải kết quả nhập (.xlsx)', onResult)}
          <span style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
            Mọi dòng của tệp kèm cột "Kết quả": đã nhập, hoặc lý do không nhập.
          </span>
        </>
      ) : (
        <>
          {button('Tải kết quả kiểm tra (.xlsx)', onCheck)}
          {refusedCount > 0 && button(`Tải các dòng lỗi (.xlsx)`, onRefused)}
          <span style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
            Kết quả kiểm tra: mọi dòng và việc sẽ làm. Các dòng lỗi: sửa rồi nhập lại chính tệp đó.
          </span>
        </>
      )}
    </div>
  );
};

/** Every message of a row: "Lỗi – Cột: nội dung" / "Cảnh báo – …", one per line. */
export const RowMessageList: React.FC<{ messages: ImportMessageDto[] }> = ({ messages }) => (
  <ul style={{ margin: '2px 0 0', paddingLeft: 16 }}>
    {messages.map((m, i) => (
      <li key={i} data-severity={m.severity}>
        <span style={{ fontWeight: 600 }}>{m.severity === 'Error' ? 'Lỗi' : m.severity === 'Warning' ? 'Cảnh báo' : 'Ghi chú'}</span>
        {m.column ? ` – ${m.column}` : ''}: {m.text}
        {/* The value as typed, when the text does not already quote it */}
        {m.value && !m.text.includes(m.value) && (
          <span style={{ color: 'var(--text-secondary)' }}>{` (giá trị: '${m.value}')`}</span>
        )}
      </li>
    ))}
  </ul>
);
