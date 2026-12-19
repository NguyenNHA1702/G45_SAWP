/** The error shown under a form field. The input points to it with aria-describedby, so screen readers read it too. */
export default function FieldError({ id, message }: { id: string; message?: string }) {
  if (!message) return null;
  return (
    <div id={id} className="field-error" role="alert" style={{ color: 'var(--text-error)', fontSize: 'var(--type-helper)', fontWeight: 600, marginTop: 4 }}>
      {message}
    </div>
  );
}
