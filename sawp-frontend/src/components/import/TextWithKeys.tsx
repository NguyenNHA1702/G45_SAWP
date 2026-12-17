// A message of an import with the values from the file (a class name, a student code, a value as typed) styled as keys,
// so they stand out from the words around them: "Lớp [1A] chưa có học sinh nào."
//
// The server sends each message as one sentence. The values to mark are given by the caller (the value an error is
// about, the class names of the file, ...). A value is marked only where it stands as a whole word: "1A" is marked in
// "Lớp 1A." but not inside "11A" or "1AB".
//
// The text is shown as the server sent it, with one exception: a marked value already stands out, so the quote marks
// around it are left out ("Vai trò 'Teacher' không hợp lệ" shows "Vai trò [Teacher] không hợp lệ"). Only a pair of
// matching marks right around the value is left out; every other character is shown as sent.
import React from 'react';
import { KeyValue } from './KeyValue';
import type { ImportTextKey } from '../../types/import.types';

// One letter or digit of any language, e.g. "a", "Ễ", "7"; not a space, quote, bracket or punctuation mark
const LETTER_OR_DIGIT = /[\p{L}\p{N}]/u;

// The quote marks that may stand around a value, each opening mark with its closing mark
const QUOTE_PAIRS: Record<string, string> = {
  "'": "'",
  '"': '"',
  '\u2018': '\u2019', // ‘ … ’ (single curly quotes)
  '\u201C': '\u201D', // “ … ” (double curly quotes)
};

// True when the value at [start, end) of the text has an opening quote mark right before it and its closing mark right
// after it, e.g. 'Teacher' in "Vai trò 'Teacher' không hợp lệ".
function isQuoted(text: string, start: number, end: number): boolean {
  const before = text[start - 1];
  const after = text[end];
  if (before === undefined || after === undefined) {
    return false;
  }
  const closing = QUOTE_PAIRS[before];
  return closing !== undefined && closing === after;
}

function isLetterOrDigit(character: string | undefined): boolean {
  if (character === undefined) {
    return false;
  }
  return LETTER_OR_DIGIT.test(character);
}

interface TextPart {
  text: string;
  isKey: boolean;
}

// Splits the text into plain parts and value parts. Longer values are tried first, so "1A1" wins over "1A".
function splitByValues(text: string, values: string[]): TextPart[] {
  const usableValues: string[] = [];
  for (const value of values) {
    const trimmed = value.trim();
    if (trimmed.length > 0 && !usableValues.includes(trimmed)) {
      usableValues.push(trimmed);
    }
  }
  usableValues.sort((a, b) => b.length - a.length);

  const parts: TextPart[] = [];
  let plainStart = 0;
  let position = 0;
  while (position < text.length) {
    let matchedValue: string | null = null;
    for (const value of usableValues) {
      const startsHere = text.startsWith(value, position);
      const wholeWord = startsHere && !isLetterOrDigit(text[position - 1]) && !isLetterOrDigit(text[position + value.length]);
      if (wholeWord) {
        matchedValue = value;
        break;
      }
    }
    if (matchedValue === null) {
      position = position + 1;
      continue;
    }
    const end = position + matchedValue.length;
    // The quote marks around a marked value are left out: the key style already sets it apart
    const quoted = isQuoted(text, position, end) && position - 1 >= plainStart;
    const plainEnd = quoted ? position - 1 : position;
    if (plainEnd > plainStart) {
      parts.push({ text: text.slice(plainStart, plainEnd), isKey: false });
    }
    parts.push({ text: matchedValue, isKey: true });
    position = quoted ? end + 1 : end;
    plainStart = position;
  }
  if (plainStart < text.length) {
    parts.push({ text: text.slice(plainStart), isKey: false });
  }
  return parts;
}

// Splits the text at the places the server gave for its values: no search, so a value is marked exactly where the
// server put it, and nothing else is. A key that does not fit the text is left as plain text.
function splitByKeys(text: string, keys: ImportTextKey[]): TextPart[] {
  const sorted = keys.slice().sort((a, b) => a.start - b.start);
  const parts: TextPart[] = [];
  let plainStart = 0;
  for (const key of sorted) {
    const end = key.start + key.length;
    if (key.length <= 0 || key.start < plainStart || end > text.length) {
      continue;
    }
    // The quote marks around a marked value are left out: the key style already sets it apart
    const quoted = isQuoted(text, key.start, end) && key.start - 1 >= plainStart;
    const plainEnd = quoted ? key.start - 1 : key.start;
    if (plainEnd > plainStart) {
      parts.push({ text: text.slice(plainStart, plainEnd), isKey: false });
    }
    parts.push({ text: text.slice(key.start, end), isKey: true });
    plainStart = quoted ? end + 1 : end;
  }
  if (plainStart < text.length) {
    parts.push({ text: text.slice(plainStart), isKey: false });
  }
  return parts;
}

interface TextWithKeysProps {
  /** The message as the server sent it. */
  text: string;
  /** The values to mark where they appear in the text; used only when the server gave no `keys`. */
  values: string[];
  /** Where the server put the values in the text; when given, the text is not searched. */
  keys?: ImportTextKey[] | null;
}

export const TextWithKeys: React.FC<TextWithKeysProps> = ({ text, values, keys }) => {
  let parts: TextPart[];
  if (keys && keys.length > 0) {
    parts = splitByKeys(text, keys);
  } else {
    parts = splitByValues(text, values);
  }
  return (
    <>
      {parts.map((part, index) =>
        part.isKey ? (
          <KeyValue key={index} value={part.text} />
        ) : (
          <React.Fragment key={index}>{part.text}</React.Fragment>
        ),
      )}
    </>
  );
};
