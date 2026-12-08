import React, { useCallback, useState } from 'react';
import { Check, Copy, MessageCircle, Phone } from 'lucide-react';

export interface ContactActionsProps {
  /** The phone number to display and link. */
  phone: string;
  /** Optional label shown before the phone number (e.g. the person's name). */
  label?: string;
  /** Visual size: 'sm' fits inside table cells, 'md' (default) for cards / modals. */
  size?: 'sm' | 'md';
}

/**
 * Quick-contact pill: tap to call, open Zalo chat, or copy the phone number.
 *
 * Links:
 *   - Call:  tel:<phone>
 *   - Zalo:  https://zalo.me/<phone>  (opens the Zalo app or web client)
 *   - Copy:  writes the phone number to the clipboard
 */
export const ContactActions: React.FC<ContactActionsProps> = ({ phone, label, size = 'md' }) => {
  const [copied, setCopied] = useState(false);

  const handleCopy = useCallback(async () => {
    try {
      await navigator.clipboard.writeText(phone);
      setCopied(true);
      setTimeout(() => setCopied(false), 1800);
    } catch {
      // Fallback for older browsers / insecure context
      const ta = document.createElement('textarea');
      ta.value = phone;
      ta.style.position = 'fixed';
      ta.style.opacity = '0';
      document.body.appendChild(ta);
      ta.select();
      document.execCommand('copy');
      document.body.removeChild(ta);
      setCopied(true);
      setTimeout(() => setCopied(false), 1800);
    }
  }, [phone]);

  const isSm = size === 'sm';
  const iconSize = isSm ? 11 : 13;
  const fontSize = isSm ? 'var(--fs-xs)' : 'var(--fs-sm)';
  const gap = isSm ? 3 : 6;
  const btnPad = isSm ? '2px 6px' : '3px 8px';

  return (
    <span
      style={{
        display: 'inline-flex',
        alignItems: 'center',
        gap,
        flexWrap: 'wrap',
        fontSize,
      }}
    >
      {label && (
        <span style={{ fontWeight: 600, marginRight: 2 }}>{label}</span>
      )}

      {/* Call */}
      <a
        href={`tel:${phone}`}
        title={`Gọi ${phone}`}
        style={{
          display: 'inline-flex',
          alignItems: 'center',
          gap: 3,
          padding: btnPad,
          background: '#EDE9FE',
          borderRadius: 'var(--radius-full)',
          border: '1px solid var(--color-fg)',
          color: 'var(--text-link)',
          textDecoration: 'none',
          fontWeight: 700,
          fontSize,
          lineHeight: 1.2,
        }}
      >
        <Phone size={iconSize} /> {phone}
      </a>

      {/* Zalo */}
      <a
        href={`https://zalo.me/${phone}`}
        target="_blank"
        rel="noopener noreferrer"
        title={`Nhắn Zalo ${phone}`}
        style={{
          display: 'inline-flex',
          alignItems: 'center',
          gap: 3,
          padding: btnPad,
          background: '#DBEAFE',
          borderRadius: 'var(--radius-full)',
          border: '1px solid var(--color-fg)',
          color: 'var(--text-link)',
          textDecoration: 'none',
          fontWeight: 700,
          fontSize,
          lineHeight: 1.2,
        }}
      >
        <MessageCircle size={iconSize} /> Zalo
      </a>

      {/* Copy */}
      <button
        type="button"
        title="Sao chép số điện thoại"
        onClick={handleCopy}
        style={{
          display: 'inline-flex',
          alignItems: 'center',
          gap: 3,
          padding: btnPad,
          background: copied ? '#D1FAE5' : '#F1F5F9',
          borderRadius: 'var(--radius-full)',
          border: '1px solid var(--color-fg)',
          color: copied ? 'var(--text-success)' : 'var(--text-secondary)',
          fontWeight: 700,
          fontSize,
          lineHeight: 1.2,
          cursor: 'pointer',
          transition: 'background 0.15s, color 0.15s',
        }}
      >
        {copied ? <Check size={iconSize} /> : <Copy size={iconSize} />}
        {copied ? 'Đã chép' : 'Chép'}
      </button>
    </span>
  );
};
