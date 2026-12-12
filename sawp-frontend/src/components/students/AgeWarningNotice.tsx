// OVR-23 (BR-79): shows the age warnings the API answered with (MSG98, MSG99, MSG324) and the tick box with which Office
// Staff acknowledge that they checked the school's records. The screen saves again with the acknowledgement only
// once the box is ticked.

import React from 'react';

interface AgeWarningNoticeProps {
  /** The warning texts, as the API wrote them. Nothing is shown when the list is empty. */
  warnings: string[];
  /** The tick box text. */
  acknowledgementText: string;
  acknowledged: boolean;
  onAcknowledgedChange: (acknowledged: boolean) => void;
  /** Distinguishes two notices on one page (and names the tick box for tests). */
  id: string;
}

export const AgeWarningNotice: React.FC<AgeWarningNoticeProps> = ({
  warnings,
  acknowledgementText,
  acknowledged,
  onAcknowledgedChange,
  id,
}) => {
  if (warnings.length === 0) {
    return null;
  }

  const checkboxId = `${id}-acknowledged`;
  return (
    <div
      className="banner banner--warning"
      role="alert"
      data-testid={id}
      style={{ display: 'flex', flexDirection: 'column', gap: 8, fontSize: 'var(--type-helper)' }}
    >
      <strong>Cảnh báo độ tuổi</strong>
      <ul style={{ margin: 0, paddingLeft: 18, display: 'flex', flexDirection: 'column', gap: 4, overflowWrap: 'anywhere' }}>
        {warnings.map((text) => (
          <li key={text}>{text}</li>
        ))}
      </ul>
      <label htmlFor={checkboxId} style={{ display: 'flex', alignItems: 'flex-start', gap: 8, cursor: 'pointer' }}>
        <input
          id={checkboxId}
          type="checkbox"
          checked={acknowledged}
          onChange={(event) => onAcknowledgedChange(event.target.checked)}
          style={{ marginTop: 2 }}
        />
        <span>{acknowledgementText}</span>
      </label>
    </div>
  );
};
