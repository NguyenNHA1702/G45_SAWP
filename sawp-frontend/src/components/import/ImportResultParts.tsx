import React from 'react';
import { Download } from 'lucide-react';
import type { ImportRowOutcome } from '../../types/import.types';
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
 * After confirming: the import result, every row of the file and what was done with it, in the import template with
 * a "Kết quả" column (IMP-R14). Before confirming there is one download only when rows are refused: the whole file
 * with its errors marked, in the errors box (ImportMessageGroups).
 */
export const ImportDownloads: React.FC<{
  busy?: boolean;
  onResult: () => void;
}> = ({ busy = false, onResult }) => (
  <div role="group" aria-label="Tải Excel file kết quả" style={{ display: 'flex', gap: 8, flexWrap: 'wrap', alignItems: 'center' }}>
    <button type="button" className="btn btn--secondary btn--sm" onClick={onResult} disabled={busy}>
      <Download size={14} /> Tải kết quả nhập (.xlsx)
    </button>
    <span style={{ fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
      Mọi row của Excel file kèm column "Kết quả": đã nhập, hoặc lý do không nhập.
    </span>
  </div>
);
