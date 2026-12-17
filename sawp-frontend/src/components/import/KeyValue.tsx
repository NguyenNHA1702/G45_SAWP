// A name or value from an import file (a sheet, a column, a class name, a student code, a value as typed), styled as a
// key so it stands apart from the words around it.
//
// A value typed by mistake can be very long. Such a value is shortened in the middle, "fashfuoihqwe…hhhhhhhh", so it
// does not fill the line; the whole value shows on hover and stays in the downloaded file.
import React from 'react';

// Values up to this many characters are shown whole
const MAX_SHOWN_LENGTH = 30;
// A longer value keeps this many characters of its start and of its end
const KEPT_AT_START = 12;
const KEPT_AT_END = 8;
const ELLIPSIS = '…';

/** The value as shown: whole when short, its start and end around "…" when long. */
function shortenedValue(value: string): string {
  const characters = Array.from(value);
  if (characters.length <= MAX_SHOWN_LENGTH) {
    return value;
  }
  const start = characters.slice(0, KEPT_AT_START).join('');
  const end = characters.slice(characters.length - KEPT_AT_END).join('');
  return start + ELLIPSIS + end;
}

export const KeyValue: React.FC<{ value: string }> = ({ value }) => {
  const shown = shortenedValue(value);
  const isShortened = shown !== value;
  return (
    <span className="import-key" title={isShortened ? value : undefined} data-full-value={isShortened ? value : undefined}>
      {shown}
    </span>
  );
};
