// What an import screen shows while the server reads and checks the Excel file: a turning spinner and the words
// "Đang đọc và kiểm tra Excel file…". A large file takes a few seconds; without it the screen looked frozen.
// The text is a live status, so a screen reader announces it; with reduced motion the spinner stands still
// (base.css), and the words still say what is happening.
import React from 'react';
import { Loader2 } from 'lucide-react';

interface ImportProgressProps {
  /** What the server is doing, e.g. "Đang đọc và kiểm tra Excel file…". */
  text: string;
}

export const ImportProgress: React.FC<ImportProgressProps> = ({ text }) => (
  <div className="import-progress" role="status" aria-live="polite" data-testid="import-progress">
    <Loader2 size={20} className="animate-spin" aria-hidden="true" />
    <span>{text}</span>
  </div>
);

/** The words while the server reads and checks a file. */
export const CHECKING_FILE_TEXT = 'Đang đọc và kiểm tra Excel file…';
/** The words while the server saves a confirmed import. */
export const SAVING_IMPORT_TEXT = 'Đang nhập dữ liệu…';
