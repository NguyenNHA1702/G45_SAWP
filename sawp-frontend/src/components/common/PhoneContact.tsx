import { Check, Copy, Phone } from 'lucide-react';
import { useState } from 'react';
import toast from 'react-hot-toast';

/**
 * Zalo opens a chat with a Vietnamese phone number at this address followed by the number's digits.
 * Known limitation: SAWP builds the Zalo link from the phone number only. A user cannot set another Zalo profile link
 * (for example a Zalo account under a different number); that was left out for lack of time.
 */
const ZALO_CHAT_URL = 'https://zalo.me/';
/** How long the copy button shows its tick after copying, in milliseconds. */
const COPIED_TICK_MS = 1500;

/** The digits of a phone number, without spaces, dots or dashes ("0912 345 678" → "0912345678"). */
function digitsOf(phone: string): string {
  let digits = '';
  for (const character of phone) {
    if (character >= '0' && character <= '9') {
      digits += character;
    }
  }
  return digits;
}

interface PhoneContactProps {
  phone: string;
  /** Whose number it is, for the screen reader labels (e.g. "phụ huynh Trần Văn Nam"). */
  ownerLabel?: string;
  /**
   * Smaller buttons for a table cell or a list row (32 px high with a mouse). On a touch screen the buttons stay 44 px
   * high, the touch target of docs/ui-guidelines.md.
   */
  compact?: boolean;
}

/**
 * A phone number with the ways school staff reach a family from a phone: press the number to call it, the copy icon to
 * copy it, or Zalo to open a chat. Shared by every screen that shows a guardian's number.
 */
export function PhoneContact({ phone, ownerLabel, compact = false }: PhoneContactProps) {
  const [copied, setCopied] = useState(false);
  const digits = digitsOf(phone);
  const owner = ownerLabel ? ` của ${ownerLabel}` : '';

  const copyNumber = async () => {
    try {
      await navigator.clipboard.writeText(digits);
      setCopied(true);
      toast.success('Đã sao chép số điện thoại.');
      window.setTimeout(() => setCopied(false), COPIED_TICK_MS);
    } catch {
      // The clipboard needs a secure page and the user's permission; the number stays on screen to copy by hand
      toast.error('Không sao chép được, vui lòng chép số điện thoại thủ công.');
    }
  };

  // Three clear buttons (Carbon button kinds, styles/components.css): the number calls (filled), the icon copies
  // (outlined, icon only), Zalo opens a chat (Zalo blue)
  const iconSize = compact ? 14 : 16;
  const copyIconSize = compact ? 16 : 18;
  const className = compact ? 'phone-contact phone-contact--compact' : 'phone-contact';
  return (
    <span
      data-testid="phone-contact"
      className={className}
      style={{ display: 'inline-flex', alignItems: 'center', gap: compact ? 6 : 8, flexWrap: 'wrap' }}
    >
      <a className="btn btn--filled" href={`tel:${digits}`} aria-label={`Gọi ${phone}${owner}`} style={{ textDecoration: 'none' }}>
        <Phone size={iconSize} aria-hidden="true" />
        <span style={{ fontVariantNumeric: 'tabular-nums' }}>{phone}</span>
      </a>
      <button
        type="button"
        className="btn btn--outline btn--icon-only"
        onClick={copyNumber}
        aria-label={`Sao chép số điện thoại${owner}`}
        title="Sao chép số điện thoại"
      >
        {copied ? <Check size={copyIconSize} aria-hidden="true" /> : <Copy size={copyIconSize} aria-hidden="true" />}
      </button>
      <a
        className="btn btn--zalo"
        href={`${ZALO_CHAT_URL}${digits}`}
        target="_blank"
        rel="noopener noreferrer"
        aria-label={`Nhắn Zalo${owner}`}
        style={{ textDecoration: 'none' }}
      >
        Zalo
      </a>
    </span>
  );
}
