import { useEffect, useRef, useState } from 'react';
import { Calendar } from 'lucide-react';
import { parseDDMMYYYYToIso } from '../../utils/date';

/** What the typed text of a DateInput is: a real date, nothing, or text that is not a date. */
export type DateTextState = 'valid' | 'empty' | 'invalid';

/**
 * "2026-09-01" -> "01/09/2026", the way the app writes dates; any other value is shown as it is.
 * A browser's own date box shows the date in the device's format (09/01/2026 on an English computer), so the
 * app types its dates in this text box instead.
 */
function toDisplayText(isoDate: string): string {
  if (!isoDate) return '';
  const parts = isoDate.slice(0, 10).split('-');
  if (parts.length !== 3) return isoDate;
  const [year, month, day] = parts;
  return `${day}/${month}/${year}`;
}

interface DateInputProps {
  id?: string;
  value: string; // yyyy-MM-dd
  onChange: (isoDate: string) => void;
  min?: string;
  max?: string;
  disabled?: boolean;
  className?: string;
  style?: React.CSSProperties;
  inputStyle?: React.CSSProperties;
  placeholder?: string;
  ariaLabel?: string;
  /** Marks the text box as wrong, for a form that shows its error under the field. */
  ariaInvalid?: boolean;
  /** The id of the error under the field, read by screen readers. */
  ariaDescribedBy?: string;
  /**
   * Called on every change of the typed text. When given, text that is not a date is kept as typed (the form shows
   * the error) instead of being put back to the last date, and an emptied box reports the date as ''.
   */
  onTextStateChange?: (state: DateTextState) => void;
  /**
   * Shows the box's own error under it: text that is not a date, or a date outside min / max. The text is kept as
   * typed and the date is reported as '' until it is right, so the form's own "required" check stops the save.
   * For forms that do not show date errors themselves.
   */
  showError?: boolean;
  /** Makes the box required for the browser's own form check. */
  required?: boolean;
}

/** The error of text that is not a date. */
const NOT_A_DATE_ERROR = 'Ngày không hợp lệ: hãy nhập theo dạng DD/MM/YYYY.';

/** The error of a date outside the allowed range, or null when the date is inside it. */
function rangeError(isoDate: string, min?: string, max?: string): string | null {
  const tooEarly = min !== undefined && min !== '' && isoDate < min;
  const tooLate = max !== undefined && max !== '' && isoDate > max;
  if (!tooEarly && !tooLate) return null;
  if (min && max) return `Ngày phải từ ${toDisplayText(min)} đến ${toDisplayText(max)}.`;
  if (min) return `Ngày phải từ ${toDisplayText(min)} trở đi.`;
  return `Ngày không được sau ${toDisplayText(max ?? '')}.`;
}

/**
 * A date typed and shown as dd/mm/yyyy (dd-mm-yyyy is read too), with a calendar button that opens the browser's date
 * picker, whatever the language of the browser or the device.
 */
export function DateInput({
  id,
  value,
  onChange,
  min,
  max,
  disabled,
  className = 'input',
  style,
  inputStyle,
  placeholder = 'dd/mm/yyyy',
  ariaLabel,
  ariaInvalid,
  ariaDescribedBy,
  onTextStateChange,
  showError = false,
  required,
}: DateInputProps) {
  const [text, setText] = useState<string>(() => toDisplayText(value));
  const [ownError, setOwnError] = useState<string | null>(null);
  const pickerRef = useRef<HTMLInputElement>(null);
  // The value this box reported last from typing: when it comes back as `value`, the typed text stays as it is
  const reportedValue = useRef<string | null>(null);
  // A form that shows errors (its own, or this box's) gets wrong text as typed; other callers keep the last date
  const keepsInvalidText = onTextStateChange !== undefined || showError;
  const errorId = id ? `${id}-date-error` : undefined;

  useEffect(() => {
    if (reportedValue.current !== null && reportedValue.current === value) return;
    reportedValue.current = null;
    setText(toDisplayText(value));
    setOwnError(null);
  }, [value]);

  /** Reports a date typed in the box, remembering it so the typed text is not replaced. */
  const reportTyped = (isoDate: string) => {
    reportedValue.current = isoDate;
    onChange(isoDate);
  };

  const handleTextChange = (raw: string) => {
    setText(raw);
    const parsed = parseDDMMYYYYToIso(raw);
    if (showError) {
      if (raw.trim() === '') {
        setOwnError(null);
        onTextStateChange?.('empty');
        reportTyped('');
        return;
      }
      if (!parsed) {
        setOwnError(NOT_A_DATE_ERROR);
        onTextStateChange?.('invalid');
        reportTyped('');
        return;
      }
      const outside = rangeError(parsed, min, max);
      setOwnError(outside);
      onTextStateChange?.(outside ? 'invalid' : 'valid');
      reportTyped(outside ? '' : parsed);
      return;
    }
    if (onTextStateChange) {
      if (raw.trim() === '') {
        onTextStateChange('empty');
        reportTyped('');
        return;
      }
      if (!parsed) {
        onTextStateChange('invalid');
        return;
      }
      onTextStateChange('valid');
    }
    if (parsed) {
      if (min && parsed < min) return;
      if (max && parsed > max) return;
      onChange(parsed);
    }
  };

  const handleBlur = () => {
    if (keepsInvalidText) {
      // Leave the text as typed; a real date is shown in the app's own form
      const typedDate = parseDDMMYYYYToIso(text);
      if (typedDate) setText(toDisplayText(typedDate));
      return;
    }
    const parsed = parseDDMMYYYYToIso(text);
    if (parsed) {
      if (min && parsed < min) {
        setText(toDisplayText(value));
        return;
      }
      if (max && parsed > max) {
        setText(toDisplayText(value));
        return;
      }
      onChange(parsed);
      setText(toDisplayText(parsed));
    } else {
      setText(toDisplayText(value));
    }
  };

  const describedBy = ownError ? errorId : ariaDescribedBy;
  return (
    <div style={style}>
      <div style={{ position: 'relative', display: 'flex', alignItems: 'center' }}>
        <input
          id={id}
          type="text"
          inputMode="numeric"
          className={className}
          style={{ width: '100%', paddingRight: 34, ...inputStyle }}
          value={text}
          disabled={disabled}
          placeholder={placeholder}
          aria-label={ariaLabel}
          aria-invalid={ownError ? true : ariaInvalid}
          aria-describedby={describedBy}
          required={required}
          maxLength={10}
          onChange={(e) => handleTextChange(e.target.value)}
          onBlur={handleBlur}
        />
        <div
          style={{
            position: 'absolute',
            right: 10,
            top: '50%',
            transform: 'translateY(-50%)',
            width: 22,
            height: 22,
            display: 'grid',
            placeItems: 'center',
            color: 'var(--text-secondary)',
          }}
        >
          <Calendar size={16} aria-hidden="true" />
          <input
            ref={pickerRef}
            type="date"
            tabIndex={-1}
            aria-hidden="true"
            value={value}
            min={min}
            max={max}
            disabled={disabled}
            onChange={(e) => {
              if (e.target.value) {
                reportedValue.current = null;
                onChange(e.target.value);
                setText(toDisplayText(e.target.value));
                setOwnError(null);
                onTextStateChange?.('valid');
              }
            }}
            onClick={() => {
              try {
                pickerRef.current?.showPicker?.();
              } catch {
                // ignore when browser handles native click directly
              }
            }}
            style={{
              position: 'absolute',
              inset: 0,
              opacity: 0,
              cursor: disabled ? 'not-allowed' : 'pointer',
              width: '100%',
              height: '100%',
            }}
          />
        </div>
      </div>
      {showError && ownError && errorId && (
        <div id={errorId} className="field-error" role="alert" style={{ color: 'var(--text-error)', fontSize: 'var(--type-helper)', fontWeight: 600, marginTop: 4 }}>
          {ownError}
        </div>
      )}
    </div>
  );
}
