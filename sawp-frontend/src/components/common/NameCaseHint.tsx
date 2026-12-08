import { nameCapitalisationSuggestion } from '../../utils/validation';

interface NameCaseHintProps {
  /** The name as the user typed it. */
  value: string;
  /** Called with the suggested spelling when the user clicks the button; the form puts it into the field. */
  onAccept: (suggestedName: string) => void;
}

/**
 * OVR-17: shown under a name field whose only problem is its letter case ("nguyễn văn an"). It offers the suggested
 * spelling ("Nguyễn Văn An"); the field changes only when the user clicks the button, never by itself.
 */
export default function NameCaseHint({ value, onAccept }: NameCaseHintProps) {
  const suggestedName = nameCapitalisationSuggestion(value);
  if (suggestedName === null) {
    return null;
  }

  return (
    <div
      className="name-case-hint"
      role="status"
      style={{ display: 'flex', flexWrap: 'wrap', alignItems: 'center', gap: 8, marginTop: 6, fontSize: 'var(--type-helper)' }}
    >
      <span>Họ tên cần viết hoa chữ cái đầu của mỗi từ.</span>
      <button type="button" className="btn btn--secondary btn--sm" onClick={() => onAccept(suggestedName)}>
        Dùng “{suggestedName}”
      </button>
    </div>
  );
}
