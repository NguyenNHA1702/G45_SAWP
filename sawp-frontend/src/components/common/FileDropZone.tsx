// A box to choose one file: drag the file onto it, or click it (or its button) to open the file picker.
//
// Used by the Excel imports (classes, students, staff). The file input stays in the page, hidden, with its own label,
// so screen readers and tests can still reach it. A dropped file goes through the same checks as a chosen one: one
// file only, with one of the accepted extensions, and not larger than `maxBytes` (checked before any upload).
import React, { useRef, useState } from 'react';
import { UploadCloud } from 'lucide-react';
import toast from 'react-hot-toast';
import { isTextSelected } from '../../utils/textSelection';

interface FileDropZoneProps {
  /** The label of the hidden file input, e.g. "Excel file dữ liệu xếp lớp". */
  inputLabel: string;
  /** The accepted extensions, comma separated as in the input's `accept`, e.g. ".xlsx". */
  accept: string;
  /** Shown when a dropped file has another extension. */
  wrongTypeMessage: string;
  /** The largest file taken, in bytes; a larger one is refused with `tooLargeMessage` before it is uploaded. */
  maxBytes?: number;
  /** Shown when the file is larger than `maxBytes`. */
  tooLargeMessage?: string;
  /** The chosen file's name, shown in the box. */
  fileName?: string | null;
  /** Grey and unusable, e.g. while a file is being checked. */
  disabled?: boolean;
  /** When set, a click or a drop only shows this text (e.g. "choose the import mode first"). */
  blockedMessage?: string | null;
  /** Called with the file that was chosen or dropped. */
  onFile: (file: File) => void;
  /** Extra lines under the box's title. */
  children?: React.ReactNode;
}

// The extensions of the `accept` text, lower case: ".xlsx, .xls" gives [".xlsx", ".xls"]
function acceptedExtensionsOf(accept: string): string[] {
  const extensions: string[] = [];
  for (const part of accept.split(',')) {
    const extension = part.trim().toLowerCase();
    if (extension.startsWith('.')) {
      extensions.push(extension);
    }
  }
  return extensions;
}

function hasAcceptedExtension(fileName: string, accept: string): boolean {
  const lowerName = fileName.toLowerCase();
  for (const extension of acceptedExtensionsOf(accept)) {
    if (lowerName.endsWith(extension)) {
      return true;
    }
  }
  return false;
}

export const FileDropZone: React.FC<FileDropZoneProps> = ({
  inputLabel,
  accept,
  wrongTypeMessage,
  maxBytes,
  tooLargeMessage,
  fileName,
  disabled = false,
  blockedMessage,
  onFile,
  children,
}) => {
  const inputRef = useRef<HTMLInputElement>(null);
  const [isDragging, setIsDragging] = useState(false);
  // dragenter and dragleave also fire when the pointer moves over the box's own children; counting them keeps the
  // highlight steady until the pointer really leaves the box
  const dragDepth = useRef(0);

  const openPicker = () => {
    if (disabled) {
      return;
    }
    if (blockedMessage) {
      toast.error(blockedMessage);
      return;
    }
    inputRef.current?.click();
  };

  const takeFile = (file: File) => {
    if (!hasAcceptedExtension(file.name, accept)) {
      toast.error(wrongTypeMessage);
      return;
    }
    if (maxBytes !== undefined && file.size > maxBytes) {
      toast.error(tooLargeMessage ?? wrongTypeMessage);
      return;
    }
    onFile(file);
  };

  const handleInputChange = (e: React.ChangeEvent<HTMLInputElement>) => {
    const file = e.target.files?.[0];
    // Reset the input so that choosing the same file again (after fixing it in Excel) checks it again
    e.target.value = '';
    if (file) {
      takeFile(file);
    }
  };

  const handleDragEnter = (e: React.DragEvent<HTMLDivElement>) => {
    e.preventDefault();
    dragDepth.current = dragDepth.current + 1;
    if (!disabled) {
      setIsDragging(true);
    }
  };

  const handleDragOver = (e: React.DragEvent<HTMLDivElement>) => {
    // Without preventDefault the browser does not allow a drop here and opens the file itself instead
    e.preventDefault();
    e.dataTransfer.dropEffect = disabled ? 'none' : 'copy';
  };

  const handleDragLeave = (e: React.DragEvent<HTMLDivElement>) => {
    e.preventDefault();
    dragDepth.current = Math.max(0, dragDepth.current - 1);
    if (dragDepth.current === 0) {
      setIsDragging(false);
    }
  };

  const handleDrop = (e: React.DragEvent<HTMLDivElement>) => {
    e.preventDefault();
    dragDepth.current = 0;
    setIsDragging(false);
    if (disabled) {
      return;
    }
    if (blockedMessage) {
      toast.error(blockedMessage);
      return;
    }
    const files = e.dataTransfer.files;
    if (files.length === 0) {
      return;
    }
    if (files.length > 1) {
      toast.error('Vui lòng kéo thả một Excel file.');
      return;
    }
    takeFile(files[0]);
  };

  let className = 'file-drop';
  if (isDragging) {
    className = className + ' file-drop--dragging';
  }
  if (disabled) {
    className = className + ' file-drop--disabled';
  }

  return (
    <div
      className={className}
      data-testid="file-drop-zone"
      onClick={() => {
        // Selecting the box's text to copy it does not open the file picker
        if (!isTextSelected()) {
          openPicker();
        }
      }}
      onDragEnter={handleDragEnter}
      onDragOver={handleDragOver}
      onDragLeave={handleDragLeave}
      onDrop={handleDrop}
    >
      <input
        ref={inputRef}
        type="file"
        accept={accept}
        hidden
        aria-label={inputLabel}
        onChange={handleInputChange}
        disabled={disabled}
      />
      <UploadCloud size={32} aria-hidden="true" className="file-drop__icon" />
      <div className="file-drop__title">
        {isDragging ? 'Thả Excel file vào đây' : 'Kéo thả Excel file vào đây, hoặc'}
      </div>
      {!isDragging && (
        <button
          type="button"
          className="btn btn--secondary btn--sm"
          disabled={disabled}
          onClick={(e) => {
            // The box itself also opens the picker on a click; open it once
            e.stopPropagation();
            openPicker();
          }}
        >
          Chọn Excel file ({accept})
        </button>
      )}
      {fileName && (
        <div className="file-drop__file" data-testid="file-drop-file-name">
          Đã chọn: <strong>{fileName}</strong>
        </div>
      )}
      {children}
    </div>
  );
};
