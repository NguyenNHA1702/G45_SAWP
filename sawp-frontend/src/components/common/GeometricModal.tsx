import React, { createContext, useContext, useEffect, useRef, useState } from 'react';
import { createPortal } from 'react-dom';
import { ArrowLeft, X } from 'lucide-react';

/**
 * How a GeometricModal is shown. 'page' renders it inside the page (a form page with its own address, e.g.
 * /students/new) with a back button instead of an overlay. Wrap a form component in
 * <ModalPresentation.Provider value="page"> to show it as a page; modals opened from inside it stay modals.
 */
export type ModalPresentationMode = 'modal' | 'page';
export const ModalPresentation = createContext<ModalPresentationMode>('modal');

interface GeometricModalProps {
  open: boolean;
  onClose: () => void;
  title: string;
  subtitle?: string;
  badgeText?: string;
  badgeColor?: 'mint' | 'amber' | 'violet' | 'pink';
  icon?: React.ReactNode;
  iconBg?: string;
  children: React.ReactNode;
  /** 'full' fills the window (large forms and tables that belong to a page's workflow). */
  maxWidth?: 'sm' | 'md' | 'lg' | 'xl' | 'full';
  /**
   * Optional: whether the form inside holds input that is not saved yet. Pass it from a form that stays open after
   * saving (e.g. the contact notes, which list the saved note and empty the form for the next one), so Esc and X stop
   * asking once the input is saved or cleared. Without it, any typing or change inside the modal counts as unsaved
   * input until the modal is closed.
   */
  hasUnsavedInput?: boolean;
}

/**
 * The app's modal (docs/ui-guidelines.md, "Modals and pages").
 * - A click outside the modal never closes it: a stray click must not throw away what the user typed.
 * - Esc and the X button close it, but once the user has typed or changed a field inside, they first ask
 *   whether to discard the changes. The modal's own buttons (Hủy, Lưu …) are explicit and close it directly.
 * - A form that stays open after saving passes `hasUnsavedInput` itself, so the question stops after the save.
 */
export const GeometricModal: React.FC<GeometricModalProps> = ({
  open,
  onClose,
  title,
  subtitle,
  badgeText,
  badgeColor = 'violet',
  icon,
  iconBg = 'var(--color-tertiary)',
  children,
  maxWidth = 'md',
  hasUnsavedInput: unsavedInputFromForm,
}) => {
  const presentation = useContext(ModalPresentation);
  const isPage = presentation === 'page';
  const boxRef = useRef<HTMLElement | null>(null);
  const [typedSinceOpened, setTypedSinceOpened] = useState(false);
  const [askingToDiscard, setAskingToDiscard] = useState(false);

  // The form's own answer wins when it gives one; otherwise any typing since the modal opened counts
  let hasUnsavedInput = typedSinceOpened;
  if (unsavedInputFromForm !== undefined) {
    hasUnsavedInput = unsavedInputFromForm;
  }

  // A newly opened modal starts with nothing typed.
  useEffect(() => {
    if (open) {
      setTypedSinceOpened(false);
      setAskingToDiscard(false);
    }
  }, [open]);

  // Once the form says its input is saved or cleared, a pending "discard?" question no longer applies
  useEffect(() => {
    if (unsavedInputFromForm === false) {
      setAskingToDiscard(false);
    }
  }, [unsavedInputFromForm]);

  // Any typing or change of a field inside the modal counts as unsaved input. These are React handlers on purpose, not
  // addEventListener: a listener of the browser runs before the field's own onChange, and the redraw it starts could
  // put the field's old value back, so that the first typed text was lost.
  const markAsChanged = (event: React.SyntheticEvent) => {
    // Events of a modal opened from inside this one also arrive here, although its box is elsewhere in the page
    const isInsideThisBox = boxRef.current !== null && boxRef.current.contains(event.target as Node);
    if (isInsideThisBox) {
      setTypedSinceOpened(true);
    }
  };

  useEffect(() => {
    if (!isPage || !hasUnsavedInput) return;
    const warnBeforeLeaving = (event: BeforeUnloadEvent) => {
      event.preventDefault();
    };
    window.addEventListener('beforeunload', warnBeforeLeaving);
    return () => window.removeEventListener('beforeunload', warnBeforeLeaving);
  }, [isPage, hasUnsavedInput]);

  const requestClose = () => {
    if (hasUnsavedInput) {
      setAskingToDiscard(true);
      return;
    }
    onClose();
  };

  useEffect(() => {
    const handleKeyDown = (e: KeyboardEvent) => {
      if (e.key !== 'Escape' || !open) return;
      if (askingToDiscard) {
        setAskingToDiscard(false);
        return;
      }
      if (hasUnsavedInput) {
        setAskingToDiscard(true);
        return;
      }
      onClose();
    };
    window.addEventListener('keydown', handleKeyDown);
    return () => window.removeEventListener('keydown', handleKeyDown);
  }, [open, onClose, hasUnsavedInput, askingToDiscard]);

  if (!open) return null;

  const discardBar = (
    askingToDiscard && (
      <div
        role="alertdialog"
        aria-label="Bỏ các thay đổi chưa lưu?"
        style={{
          margin: '0 0 12px',
          padding: '12px 14px',
          border: '2px solid var(--color-fg)',
          borderRadius: 'var(--radius-md)',
          background: 'var(--color-tertiary-soft, #fef3c7)',
          color: 'var(--text-on-fill)',
          fontSize: 'var(--type-helper)',
          fontWeight: 600,
          display: 'flex',
          flexWrap: 'wrap',
          alignItems: 'center',
          justifyContent: 'space-between',
          gap: 10,
        }}
      >
        <span>Bạn đã nhập thông tin chưa lưu. Thoát bây giờ sẽ bỏ các thay đổi này.</span>
        <span style={{ display: 'flex', gap: 8 }}>
          <button type="button" className="btn btn--secondary btn--sm" onClick={() => setAskingToDiscard(false)}>
            Tiếp tục chỉnh sửa
          </button>
          <button type="button" className="btn btn--danger btn--sm" onClick={onClose}>
            Bỏ thay đổi và thoát
          </button>
        </span>
      </div>
    )
  );

  // Modals opened from inside a page form are normal modals again.
  const content = <ModalPresentation.Provider value="modal">{children}</ModalPresentation.Provider>;

  if (isPage) {
    return (
      <section
        ref={(element) => {
          boxRef.current = element;
        }}
        onInput={markAsChanged}
        onChange={markAsChanged}
        className="form-page"
        aria-label={title}
      >
        <div className="form-page__header">
          <button type="button" className="btn btn--secondary btn--sm" onClick={requestClose}>
            <ArrowLeft size={16} aria-hidden="true" /> Quay lại
          </button>
          <div>
            {badgeText && <span className={`badge badge--${badgeColor}`}>{badgeText}</span>}
            <h1 className="form-page__title">{title}</h1>
            {subtitle && <p className="form-page__subtitle">{subtitle}</p>}
          </div>
        </div>
        {discardBar}
        <div className="form-page__body">{content}</div>
      </section>
    );
  }

  const isFullscreen = maxWidth === 'full';
  let maxWidthPx = 580;
  if (maxWidth === 'sm') maxWidthPx = 440;
  if (maxWidth === 'lg') maxWidthPx = 860;
  if (maxWidth === 'xl') maxWidthPx = 1040;

  return createPortal(
    <div className="modal-overlay" role="dialog" aria-modal="true" aria-label={title}>
      <div
        ref={(element) => {
          boxRef.current = element;
        }}
        onInput={markAsChanged}
        onChange={markAsChanged}
        className={`modal-box${icon ? ' modal-box--with-icon' : ''}${isFullscreen ? ' modal-box--full' : ''}`}
        style={{
          maxWidth: isFullscreen ? undefined : maxWidthPx,
          position: 'relative',
          paddingTop: icon ? 36 : undefined,
          overflow: 'visible',
        }}
      >
        {/* Floating Circle Icon */}
        {icon && (
          <div
            className="modal-float-icon"
            style={{
              position: 'absolute',
              top: -24,
              left: 28,
              width: 50,
              height: 50,
              borderRadius: '50%',
              background: iconBg,
              border: '1.5px solid var(--color-fg)',
              boxShadow: '2px 2px 0 0 var(--color-fg)',
              display: 'grid',
              placeItems: 'center',
              zIndex: 10,
            }}
          >
            {icon}
          </div>
        )}

        <div className="modal-header">
          <div>
            {badgeText && (
              <span
                className={`badge badge--${badgeColor}`}
                style={{
                  marginBottom: 6,
                  border: '1.5px solid var(--color-fg)',
                  fontWeight: 800,
                  padding: '3px 10px',
                }}
              >
                {badgeText}
              </span>
            )}
            <h2 className="modal-title" style={{ fontFamily: 'var(--font-heading)', fontWeight: 800, margin: '2px 0 0' }}>
              {title}
            </h2>
            {subtitle && (
              <p style={{ margin: '4px 0 0', fontSize: 'var(--type-helper)', color: 'var(--text-secondary)' }}>
                {subtitle}
              </p>
            )}
          </div>
          <button
            type="button"
            className="modal-close-btn"
            onClick={requestClose}
            aria-label="Đóng hộp thoại"
            style={{
              width: 40,
              height: 40,
              borderRadius: '50%',
              border: '1.5px solid var(--color-input-border)',
              background: 'var(--color-card)',
              display: 'grid',
              placeItems: 'center',
              cursor: 'pointer',
              transition: 'all 0.15s ease',
              flexShrink: 0,
            }}
          >
            <X size={18} strokeWidth={2.5} />
          </button>
        </div>

        {discardBar}
        <div className="modal-content-body">{content}</div>
      </div>
    </div>,
    document.body
  );
};
