import toast from 'react-hot-toast';

/**
 * One id for every validation message: a new one replaces the old one. The old one is out of date after the next
 * submit, and two long ones together covered the save button.
 */
const VALIDATION_TOAST_ID = 'validation-errors';
/** How long a short message stays on screen (the library's own time for errors). */
const SHORT_MESSAGE_DURATION_MS = 4000;

/** A single message longer than this (about one sentence) stays on screen longer. */
const LONG_MESSAGE_CHARACTERS = 100;
/** Time to read a long message, such as one that explains what to change. */
const LONG_MESSAGE_DURATION_MS = 12000;

/**
 * Shows every validation error at once (one line each), so the user can correct them all instead of finding them
 * one submit at a time. Falls back to `fallback` when the list is empty.
 */
export function toastErrors(errors: (string | null | undefined)[], fallback?: string) {
  const list = errors.filter((e): e is string => !!e && e.trim().length > 0);
  if (list.length === 0) {
    if (fallback) toast.error(fallback, { id: VALIDATION_TOAST_ID, duration: SHORT_MESSAGE_DURATION_MS });
    return;
  }
  if (list.length === 1) {
    const isLongMessage = list[0].length > LONG_MESSAGE_CHARACTERS;
    const duration = isLongMessage ? LONG_MESSAGE_DURATION_MS : SHORT_MESSAGE_DURATION_MS;
    toast.error(list[0], { id: VALIDATION_TOAST_ID, duration });
    return;
  }
  toast.error(
    <div>
      <strong>Có {list.length} lỗi cần sửa:</strong>
      <ul style={{ margin: '4px 0 0', paddingLeft: 18 }}>
        {list.map((e, i) => (
          <li key={i}>{e}</li>
        ))}
      </ul>
    </div>,
    { id: VALIDATION_TOAST_ID, duration: 4000 + 1500 * list.length },
  );
}
