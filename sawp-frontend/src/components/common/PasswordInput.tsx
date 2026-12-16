import { useLayoutEffect, useRef, useState } from 'react';
import type { InputHTMLAttributes, MouseEvent } from 'react';
import { Eye, EyeOff } from 'lucide-react';

/** Accessible name of the toggle while the password is hidden ("Show password"). */
const SHOW_PASSWORD_LABEL = 'Hiện mật khẩu';
/** Accessible name of the toggle while the password is shown ("Hide password"). */
const HIDE_PASSWORD_LABEL = 'Ẩn mật khẩu';

/** Size of the eye icon in pixels. */
const ICON_SIZE = 18;

/**
 * Every attribute of a normal input except `type`, which this component owns.
 * `id` is required, so a `<label htmlFor>` names the field and the toggle can point at it.
 */
type PasswordInputProps = Omit<InputHTMLAttributes<HTMLInputElement>, 'type'> & {
  id: string;
};

/** Caret or selected range of the input, kept across a toggle. */
interface SavedSelection {
  start: number | null;
  end: number | null;
}

/**
 * A password field with an eye button inside it on the right, so users can check what they typed.
 * The password starts hidden. The button switches the field between hidden and visible text; the
 * typed value, the caret and the focus stay where they were. All other props (value, onChange,
 * autoComplete, disabled, aria-describedby, className, style...) go to the input unchanged.
 */
export function PasswordInput(props: PasswordInputProps) {
  const { className, ...inputProps } = props;
  const [isVisible, setIsVisible] = useState(false);
  const inputRef = useRef<HTMLInputElement>(null);
  const selectionToRestore = useRef<SavedSelection | null>(null);

  // A click on the button would move the focus from the input to the button.
  // Cancelling the mouse-down keeps the focus (and the on-screen keyboard) in the input.
  // Keyboard users still reach the button with Tab and press it with Enter or Space.
  function keepFocusInInput(event: MouseEvent<HTMLButtonElement>) {
    event.preventDefault();
  }

  function toggleVisibility() {
    const input = inputRef.current;
    if (input !== null) {
      selectionToRestore.current = { start: input.selectionStart, end: input.selectionEnd };
    }
    setIsVisible(!isVisible);
  }

  // Changing the input type moves the caret in some browsers: put it back.
  // Chrome moves it once more after the change has been drawn, so it is put back again on the next frame.
  useLayoutEffect(() => {
    const input = inputRef.current;
    const saved = selectionToRestore.current;
    selectionToRestore.current = null;
    if (input === null || saved === null) {
      return;
    }
    const start = saved.start;
    const end = saved.end;
    if (start === null || end === null) {
      return;
    }

    function restoreCaret() {
      if (input !== null && document.activeElement === input) {
        input.setSelectionRange(start, end);
      }
    }

    restoreCaret();
    const frameId = requestAnimationFrame(restoreCaret);
    return () => cancelAnimationFrame(frameId);
  }, [isVisible]);

  let inputClassName = 'input password-field__input';
  if (className) {
    inputClassName = className + ' password-field__input';
  }

  let inputType = 'password';
  if (isVisible) {
    inputType = 'text';
  }

  let buttonLabel = SHOW_PASSWORD_LABEL;
  if (isVisible) {
    buttonLabel = HIDE_PASSWORD_LABEL;
  }

  return (
    <div className="password-field">
      <input {...inputProps} ref={inputRef} type={inputType} className={inputClassName} />
      <button
        type="button"
        className="password-field__toggle"
        aria-label={buttonLabel}
        aria-pressed={isVisible}
        aria-controls={props.id}
        onMouseDown={keepFocusInInput}
        onClick={toggleVisibility}
        disabled={props.disabled}
      >
        {isVisible ? <EyeOff size={ICON_SIZE} aria-hidden="true" /> : <Eye size={ICON_SIZE} aria-hidden="true" />}
      </button>
    </div>
  );
}
