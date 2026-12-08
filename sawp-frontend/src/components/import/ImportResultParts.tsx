import React from 'react';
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
 * Body of the "leave out the rows with errors?" confirmation: the count and the choice only. The rows themselves stay in
 * the preview (table and error list), where the user can read and filter them; the dialog never repeats them.
 */
export const LeftOutRowsNotice: React.FC<{ count: number; importCount: number }> = ({ count, importCount }) => (
  <p style={{ margin: 0 }}>
    <strong>{count} dòng có lỗi sẽ KHÔNG được nhập</strong> (xem danh sách lỗi dưới bảng). Chọn{' '}
    <strong>Chỉ nhập {importCount} dòng hợp lệ</strong>, hoặc Hủy để sửa tệp Excel và tải lại.
  </p>
);

/** Every message of a row: "Lỗi – Cột: nội dung" / "Cảnh báo – …", one per line. */
export const RowMessageList: React.FC<{ messages: ImportMessageDto[] }> = ({ messages }) => (
  <ul style={{ margin: '2px 0 0', paddingLeft: 16 }}>
    {messages.map((m, i) => (
      <li key={i} data-severity={m.severity}>
        <span style={{ fontWeight: 600 }}>{m.severity === 'Error' ? 'Lỗi' : m.severity === 'Warning' ? 'Cảnh báo' : 'Ghi chú'}</span>
        {m.column ? ` – ${m.column}` : ''}: {m.text}
        {/* The value as typed, when the text does not already quote it */}
        {m.value && !m.text.includes(m.value) && (
          <span style={{ color: 'var(--color-muted-fg)' }}>{` (giá trị: '${m.value}')`}</span>
        )}
      </li>
    ))}
  </ul>
);
