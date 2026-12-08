import type { ImportRowOutcome } from '../types/import.types';

// Import workflow: planned redesign, see docs/import-workflow-redesign.md. Do not change the import flow, its
// validation messages or its result model unless the team agreed on the task; keep the rules listed there.

/** Label and badge of each row outcome, shared by every import dialog (design A). */
export const OUTCOME_META: Record<ImportRowOutcome, { label: string; badge: string }> = {
  Create: { label: 'Tạo mới', badge: 'badge badge--mint' },
  Reuse: { label: 'Dùng hồ sơ có sẵn', badge: 'badge badge--violet' },
  Warning: { label: 'Cảnh báo', badge: 'badge badge--amber' },
  Duplicate: { label: 'Trùng', badge: 'badge badge--pink' },
  Error: { label: 'Lỗi', badge: 'badge import-badge--error' },
};

export const OUTCOME_ORDER: ImportRowOutcome[] = ['Create', 'Reuse', 'Warning', 'Duplicate', 'Error'];

export type OutcomeFilter = 'All' | ImportRowOutcome;

/** Rows that are refused (not imported): errors and duplicates. */
export const isRefused = (outcome: ImportRowOutcome) => outcome === 'Error' || outcome === 'Duplicate';

/** Saves a downloaded file under the given name. */
export const saveBlob = (blob: Blob, fileName: string) => {
  const url = window.URL.createObjectURL(blob);
  const a = document.createElement('a');
  a.href = url;
  a.download = fileName;
  document.body.appendChild(a);
  a.click();
  a.remove();
  window.URL.revokeObjectURL(url);
};
