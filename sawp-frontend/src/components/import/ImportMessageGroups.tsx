// The errors, the warnings or the notes (changes) of an import preview, grouped by the sheet and the column they are about (OVR-53).
//
// A file can refuse hundreds of rows, e.g. 300 students without a student code. A list with one line per row filled
// the page. This box shows one line per column with its number of rows, and the rows under it in a box that scrolls.
// When every row of a group has the same text, the text is shown once on the group's line. A group opens on a click;
// small files start open. Used by the class, student and staff imports.
import React from 'react';
import { AlertTriangle, Download, Info, XCircle } from 'lucide-react';
import { TextWithKeys } from './TextWithKeys';
import { KeyValue } from './KeyValue';
import { isTextSelected, rowCountText } from '../../utils/textSelection';
import type { ImportMessageDto, ImportTextKey } from '../../types/import.types';

// A file with at most this many rows in the box shows every group open; a larger file starts with the groups closed.
const MAX_ROWS_SHOWN_OPEN = 5;
// A group lists at most this many rows; the rest are counted on a last line. Every error of every row is in the
// marked file to download, so a file with thousands of wrong rows does not fill the page with thousands of lines.
const MAX_ROWS_LISTED_PER_GROUP = 300;

/** One row of the file with its messages. */
export interface ImportRowMessages {
  /** The sheet of the row; none for a file of one sheet (student and staff imports). */
  sheet?: string | null;
  row: number;
  /** What identifies the row, as typed: e.g. the student code, the class name, the email. */
  identifier: string;
  /** The column of the identifier, e.g. "Mã học sinh". */
  identifierColumn: string;
  /** The person's name as typed, shown in plain text after the identifier. */
  name?: string | null;
  /** The row's messages; only those of the box's severity are shown. */
  messages: ImportMessageDto[];
}

// Info: the notes of a row, e.g. the changes an update will save ("'A' → 'B'") or the guardian record it reuses.
export type ImportMessageSeverity = 'Error' | 'Warning' | 'Info';

interface MessageOfRow {
  row: number;
  identifier: string;
  /** True when the message is about the identifier's own cell: the text already quotes it. */
  isAboutIdentifier: boolean;
  name: string;
  text: string;
  /** The value the message is about, as typed; none for an empty cell. */
  value: string | null;
  /** Where the server put the values in the text; none for an older answer (then the values are searched). */
  keys: ImportTextKey[] | null;
}

interface MessageGroup {
  key: string;
  sheet: string | null;
  column: string | null;
  messages: MessageOfRow[];
}

// Groups the messages of the given severity by sheet and column, in the order the sheets and columns first appear.
function groupMessages(rows: ImportRowMessages[], severity: ImportMessageSeverity): MessageGroup[] {
  const groups: MessageGroup[] = [];
  for (const fileRow of rows) {
    for (const message of fileRow.messages) {
      if (message.severity !== severity) {
        continue;
      }
      const sheet = fileRow.sheet ?? null;
      const column = message.column ?? null;
      const key = `${sheet ?? ''}|${column ?? ''}`;
      let group = groups.find((g) => g.key === key);
      if (group === undefined) {
        group = { key, sheet, column, messages: [] };
        groups.push(group);
      }
      const identifier = fileRow.identifier.trim();
      // The identifier is left out of the row line only when the text already quotes it (a message about its own cell)
      const textQuotesIdentifier = identifier.length > 0 && message.text.includes(identifier);
      group.messages.push({
        row: fileRow.row,
        identifier,
        isAboutIdentifier: column === fileRow.identifierColumn && textQuotesIdentifier,
        name: (fileRow.name ?? '').trim(),
        // The text as sent: it is shown as it is, with the values in it marked
        text: message.text,
        value: message.value ?? null,
        keys: message.keys ?? null,
      });
    }
  }
  for (const group of groups) {
    group.messages.sort((a, b) => a.row - b.row);
  }
  return groups;
}

// The number of file rows in a group: a row with two messages about the same column (e.g. the student's and the
// guardian's address) counts once.
function rowCountOf(group: MessageGroup): number {
  const rows = new Set<number>();
  for (const message of group.messages) {
    rows.add(message.row);
  }
  return rows.size;
}

// The one text of a group, or null when its rows have different texts.
function sharedTextOf(group: MessageGroup): string | null {
  const firstText = group.messages[0].text;
  for (const message of group.messages) {
    if (message.text !== firstText) {
      return null;
    }
  }
  return firstText;
}

// A change in a note: the old and the new value in quote marks with an arrow between them.
// Matches: "'0912345680' → '0919596118'", "Địa chỉ phụ huynh: 'Phường An Phú' → 'Số 11 Thôn Thượng'".
// Not: "'A' và 'B'" (no arrow), "A → B" (no quote marks).
const QUOTED_CHANGE = /'([^']*)' → '([^']*)'/g;

// The values to mark in a text: the value it is about, the row's identifier, the sheet names, and both sides of a change
function valuesOf(message: MessageOfRow, sheetNames: string[]): string[] {
  const values: string[] = [message.identifier, ...sheetNames];
  if (message.value !== null) {
    values.push(message.value);
  }
  for (const change of message.text.matchAll(QUOTED_CHANGE)) {
    values.push(change[1], change[2]);
  }
  return values;
}

// The rows that have at least one message of the severity
function countRowsWith(rows: ImportRowMessages[], severity: ImportMessageSeverity): number {
  let count = 0;
  for (const fileRow of rows) {
    if (fileRow.messages.some((m) => m.severity === severity)) {
      count = count + 1;
    }
  }
  return count;
}

// "Sheet Lop, column Class name", "Column Email", or the words for a message about no column
const GroupPlace: React.FC<{ group: MessageGroup; severity: ImportMessageSeverity }> = ({ group, severity }) => {
  if (group.sheet === null && group.column === null) {
    let label = 'Ghi chú khác';
    if (severity === 'Error') {
      label = 'Lỗi khác';
    } else if (severity === 'Warning') {
      label = 'Cảnh báo khác';
    }
    return <span className="import-errors__place">{label}</span>;
  }
  if (group.sheet === null) {
    return (
      <span className="import-errors__place">
        Column <span className="import-key">{group.column}</span>
      </span>
    );
  }
  return (
    <span className="import-errors__place">
      Sheet <span className="import-key">{group.sheet}</span>
      {group.column !== null && (
        <>
          , column <span className="import-key">{group.column}</span>
        </>
      )}
    </span>
  );
};

interface ImportMessageGroupsProps {
  rows: ImportRowMessages[];
  severity: ImportMessageSeverity;
  /** The line above the groups, e.g. "Lỗi ở 3 rows – chưa có dữ liệu nào được nhập…". */
  title: React.ReactNode;
  /** Errors only: downloads the whole file with its errors marked, the file to fix and import again. */
  onDownloadMarkedFile?: () => void;
  busy?: boolean;
  /** Test ids of the box and of each group. */
  testId: string;
  groupTestId: string;
}

export const ImportMessageGroups: React.FC<ImportMessageGroupsProps> = ({
  rows,
  severity,
  title,
  onDownloadMarkedFile,
  busy = false,
  testId,
  groupTestId,
}) => {
  const groups = groupMessages(rows, severity);
  if (groups.length === 0) {
    return null;
  }

  const sheetNames: string[] = [];
  for (const fileRow of rows) {
    if (fileRow.sheet && !sheetNames.includes(fileRow.sheet)) {
      sheetNames.push(fileRow.sheet);
    }
  }
  const groupsStartOpen = countRowsWith(rows, severity) <= MAX_ROWS_SHOWN_OPEN;
  const isError = severity === 'Error';
  let boxClass = 'import-errors';
  let icon = <XCircle size={16} aria-hidden="true" />;
  let rowsLabel = 'Rows lỗi';
  if (severity === 'Warning') {
    boxClass = 'import-errors import-errors--warning';
    icon = <AlertTriangle size={16} aria-hidden="true" />;
    rowsLabel = 'Rows cảnh báo';
  } else if (severity === 'Info') {
    boxClass = 'import-errors import-errors--info';
    icon = <Info size={16} aria-hidden="true" />;
    rowsLabel = 'Rows có ghi chú';
  }

  return (
    <div className={boxClass} data-testid={testId}>
      <div className="import-errors__title">
        {icon} {title}
      </div>
      {isError && onDownloadMarkedFile !== undefined && (
        <div className="import-errors__download">
          <button type="button" className="btn btn--secondary btn--sm" onClick={onDownloadMarkedFile} disabled={busy}>
            <Download size={14} aria-hidden="true" /> Tải Excel file đã đánh dấu lỗi (.xlsx)
          </button>
          <span>
            Toàn bộ Excel file, mỗi ô lỗi được đánh dấu và column <span className="import-key">Kết quả</span> ghi lỗi của từng row.
            Sửa ngay trong Excel file này rồi nhập lại toàn bộ Excel file.
          </span>
        </div>
      )}
      {groups.map((group) => {
        const sharedText = sharedTextOf(group);
        let regionLabel = rowsLabel;
        if (group.sheet !== null) {
          regionLabel = `${regionLabel}: Sheet ${group.sheet}`;
        }
        if (group.column !== null) {
          regionLabel = `${regionLabel}, column ${group.column}`;
        }
        return (
          <details key={group.key} className="import-errors__group" open={groupsStartOpen} data-testid={groupTestId}>
            <summary
              onClick={(e) => {
                // Selecting the text to copy it does not open or close the group
                if (isTextSelected()) {
                  e.preventDefault();
                }
              }}
            >
              <GroupPlace group={group} severity={severity} />
              {sharedText !== null && (
                <>
                  :{' '}
                  <span className="import-errors__text">
                    <TextWithKeys text={sharedText} values={valuesOf(group.messages[0], sheetNames)} keys={group.messages[0].keys} />
                  </span>
                </>
              )}{' '}
              <strong className="import-errors__count">({rowCountText(rowCountOf(group))})</strong>
            </summary>
            <div className="import-errors__rows" tabIndex={0} role="region" aria-label={regionLabel}>
              <ul className="import-errors__list">
                {group.messages.slice(0, MAX_ROWS_LISTED_PER_GROUP).map((message, index) => (
                  <li key={`${message.row}-${index}`}>
                    <strong>Row {message.row}</strong>
                    {/* The identifier only when the message is about another cell: otherwise the text quotes it */}
                    {message.identifier.length > 0 && !message.isAboutIdentifier && (
                      <>
                        {' '}
                        <KeyValue value={message.identifier} />
                      </>
                    )}
                    {message.name.length > 0 && ` ${message.name}`}
                    {sharedText === null && (
                      <>
                        :{' '}
                        <span className="import-errors__text">
                          <TextWithKeys text={message.text} values={valuesOf(message, sheetNames)} keys={message.keys} />
                        </span>
                      </>
                    )}
                  </li>
                ))}
                {group.messages.length > MAX_ROWS_LISTED_PER_GROUP && (
                  <li className="import-errors__more" data-testid="import-group-more">
                    … và {rowCountText(group.messages.length - MAX_ROWS_LISTED_PER_GROUP)} khác
                    {isError ? ': xem Excel file đã đánh dấu lỗi' : ''}
                  </li>
                )}
              </ul>
            </div>
          </details>
        );
      })}
    </div>
  );
};
