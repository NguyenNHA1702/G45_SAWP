import type { ImportMessageDto, ImportRowOutcome } from '../types/import.types';

// Import workflow: planned redesign, see docs/import-workflow-redesign.md. Do not change the import flow, its
// validation messages or its result model unless the team agreed on the task; keep the rules listed there.

/** Label and badge of each row outcome, shared by every import dialog (design A). */
export const OUTCOME_META: Record<ImportRowOutcome, { label: string; badge: string }> = {
  Create: { label: 'Tạo mới', badge: 'badge badge--mint' },
  Reuse: { label: 'Dùng hồ sơ có sẵn', badge: 'badge badge--violet' },
  Warning: { label: 'Cảnh báo', badge: 'badge badge--amber' },
  Duplicate: { label: 'Trùng', badge: 'badge badge--pink' },
  Error: { label: 'Lỗi', badge: 'badge import-badge--error' },
  Update: { label: 'Cập nhật', badge: 'badge badge--violet' },
  NoChange: { label: 'Không đổi', badge: 'badge badge--muted' },
};

export const OUTCOME_ORDER: ImportRowOutcome[] = ['Create', 'Reuse', 'Update', 'NoChange', 'Warning', 'Duplicate', 'Error'];

export type OutcomeFilter = 'All' | ImportRowOutcome;

/** Rows that are refused (not imported): errors and duplicates. */
export const isRefused = (outcome: ImportRowOutcome) => outcome === 'Error' || outcome === 'Duplicate';

/**
 * The check result of a preview row, as the last line of its "Kết quả" cell in the check-result file: what the import
 * will do with the row if the user confirms now. `detail` adds what is specific to the import (e.g. the guardian record).
 */
export const plannedNote = (outcome: ImportRowOutcome, detail?: string, fileHasErrors = false): ImportMessageDto => {
  // OVR-13 all or nothing: while any row of the file is refused, no row is imported
  const later = fileHasErrors ? ' khi đã sửa hết các dòng lỗi của tệp' : '';
  const text = isRefused(outcome)
    ? 'Kiểm tra: dòng lỗi – sửa rồi nhập lại toàn bộ tệp.'
    : outcome === 'NoChange'
      ? 'Kiểm tra: không có thay đổi.'
      : outcome === 'Update'
        ? `Kiểm tra: hợp lệ, sẽ cập nhật${later}.`
        : outcome === 'Warning'
          ? `Kiểm tra: hợp lệ, sẽ nhập${detail ? ` (${detail})` : ''}${later}; xem cảnh báo trước khi xác nhận.`
          : `Kiểm tra: hợp lệ, sẽ nhập${detail ? ` (${detail})` : ''}${later}.`;
  return { severity: 'Info', text };
};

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
