import toast from 'react-hot-toast';

/**
 * Shows every validation error at once (one line each), so the user can correct them all instead of finding them
 * one submit at a time. Falls back to `fallback` when the list is empty.
 */
export function toastErrors(errors: (string | null | undefined)[], fallback?: string) {
  const list = errors.filter((e): e is string => !!e && e.trim().length > 0);
  if (list.length === 0) {
    if (fallback) toast.error(fallback);
    return;
  }
  if (list.length === 1) {
    toast.error(list[0]);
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
    { duration: 4000 + 1500 * list.length },
  );
}
