// The refused rows of a class import preview (UC-21, OVR-13 all or nothing), grouped by sheet and column (OVR-53).
//
// The grouping is shared with the student and staff imports (components/import/ImportMessageGroups.tsx); this file
// turns the class import's refused rows into that box's rows.
import React from 'react';
import { ImportMessageGroups, type ImportRowMessages } from '../import/ImportMessageGroups';
import { rowCountText } from '../../utils/textSelection';
import type { ImportMessageDto } from '../../types/import.types';

/** One refused row of sheet "Lop" or "HocSinh". */
export interface ClassImportRefusedRow {
  sheet: string;
  row: number;
  /** What identifies the row, as typed: the student code on sheet HocSinh, the class name on sheet Lop. */
  identifier: string;
  /** The column of the identifier, e.g. "Student code". */
  identifierColumn: string;
  /** The student's name as typed, shown in plain text after the identifier; none on sheet Lop. */
  name?: string | null;
  errors?: string[];
  /** The same errors with the column each one is about; older answers of the API have none. */
  messages?: ImportMessageDto[];
}

// The row's errors with the column each one is about. A row from an older API answer has only error texts.
function messagesOf(refusedRow: ClassImportRefusedRow): ImportMessageDto[] {
  const errorMessages = (refusedRow.messages ?? []).filter((m) => m.severity === 'Error');
  if (errorMessages.length > 0) {
    return errorMessages;
  }
  const messages: ImportMessageDto[] = [];
  for (const text of refusedRow.errors ?? []) {
    messages.push({ severity: 'Error', text });
  }
  return messages;
}

interface ClassImportErrorsProps {
  refusedRows: ClassImportRefusedRow[];
  /** Downloads the whole file with its errors marked: the file to fix and import again. */
  onDownloadMarkedFile?: () => void;
  busy?: boolean;
}

export const ClassImportErrors: React.FC<ClassImportErrorsProps> = ({ refusedRows, onDownloadMarkedFile, busy = false }) => {
  if (refusedRows.length === 0) {
    return null;
  }
  const rows: ImportRowMessages[] = [];
  for (const refusedRow of refusedRows) {
    rows.push({
      sheet: refusedRow.sheet,
      row: refusedRow.row,
      identifier: refusedRow.identifier,
      identifierColumn: refusedRow.identifierColumn,
      name: refusedRow.name,
      messages: messagesOf(refusedRow),
    });
  }
  return (
    <ImportMessageGroups
      rows={rows}
      severity="Error"
      title={<>Lỗi ở {rowCountText(refusedRows.length)} – chưa có dữ liệu nào được nhập; sửa Excel file rồi nhập lại toàn bộ</>}
      onDownloadMarkedFile={onDownloadMarkedFile}
      busy={busy}
      testId="class-import-errors"
      groupTestId="class-import-error-group"
    />
  );
};
