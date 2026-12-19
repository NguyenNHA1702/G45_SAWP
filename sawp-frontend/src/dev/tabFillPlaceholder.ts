/**
 * Development only (docs/dev-only-features.md): Tab fills an empty text box with its example value, so a tester does
 * not type sample data by hand. Loaded from main.tsx only while Vite runs in development; a production build leaves
 * this file out.
 *
 * - A text box whose placeholder is an example ("Ví dụ: Cháu bị sốt nhẹ…", "VD: HS2026001") gets the example without
 *   its prefix and its trailing dots.
 * - A text box with data-dev-fill="<value>" gets that value instead (e.g. the YouTube link of the contact book).
 * - data-dev-fill="off" turns it off for one box.
 * - Only an empty box is filled, once: after that the box has a value, and Tab moves to the next field as usual.
 *   Shift+Tab and Tab with another modifier are never changed.
 * - Every empty box that Tab would fill shows a small "Tab" key icon at its right edge, so a tester sees which boxes
 *   can be filled. The icon is a background picture set by a style sheet this module adds, so it never covers or
 *   moves the box's own content, and production has neither the style sheet nor the marks.
 */

/** Placeholder prefixes that mark an example value. */
const EXAMPLE_PREFIXES = ['Ví dụ:', 'ví dụ:', 'VD:', 'Vd:', 'vd:'];
/** Attribute that gives a box its own fill value, or "off". */
const FILL_ATTRIBUTE = 'data-dev-fill';
/** Value of FILL_ATTRIBUTE that turns the fill off. */
const FILL_OFF = 'off';
/** Input types that hold free text; other inputs (dates, numbers, checkboxes) are never filled. */
const TEXT_INPUT_TYPES = ['text', 'url', 'search', 'email', 'tel', ''];

/** The example in a placeholder, or null when the placeholder is not an example. */
function exampleOf(placeholder: string): string | null {
  for (const prefix of EXAMPLE_PREFIXES) {
    if (placeholder.startsWith(prefix)) {
      let example = placeholder.slice(prefix.length).trim();
      while (example.endsWith('.') || example.endsWith('…')) {
        example = example.slice(0, -1).trimEnd();
      }
      return example === '' ? null : example;
    }
  }
  return null;
}

/** The value Tab puts into this box, or null when it is not filled. */
function fillValueOf(box: HTMLInputElement | HTMLTextAreaElement): string | null {
  const own = box.getAttribute(FILL_ATTRIBUTE);
  if (own === FILL_OFF) return null;
  if (own !== null && own !== '') return own;
  return exampleOf(box.placeholder ?? '');
}

/** Sets the value as typing would, so React's onChange sees it. */
function typeValue(box: HTMLInputElement | HTMLTextAreaElement, value: string) {
  const prototype = box instanceof HTMLTextAreaElement ? HTMLTextAreaElement.prototype : HTMLInputElement.prototype;
  const valueSetter = Object.getOwnPropertyDescriptor(prototype, 'value')?.set;
  let text = value;
  if (box.maxLength > 0 && text.length > box.maxLength) {
    text = text.slice(0, box.maxLength);
  }
  valueSetter?.call(box, text);
  box.dispatchEvent(new Event('input', { bubbles: true }));
}

function onKeyDown(event: KeyboardEvent) {
  if (event.key !== 'Tab' || event.shiftKey || event.altKey || event.ctrlKey || event.metaKey) return;
  const box = event.target;
  const isTextArea = box instanceof HTMLTextAreaElement;
  const isTextInput = box instanceof HTMLInputElement && TEXT_INPUT_TYPES.includes(box.getAttribute('type') ?? '');
  if (!isTextArea && !isTextInput) return;
  if (box.value !== '' || box.readOnly || box.disabled) return;
  const value = fillValueOf(box);
  if (value === null) return;
  event.preventDefault();
  typeValue(box, value);
}

/** Attribute set on a box that Tab would fill now; the style sheet below draws the icon for it. */
const FILLABLE_MARK = 'data-dev-fillable';

/**
 * The icon: a small key cap with the word "Tab", as an SVG picture in the style sheet.
 * Drawn at the right edge of the box, with room kept free for it so typed text never runs under it.
 */
const TAB_ICON_SVG =
  "<svg xmlns='http://www.w3.org/2000/svg' width='30' height='16' viewBox='0 0 30 16'>" +
  "<rect x='0.5' y='0.5' width='29' height='15' rx='3' fill='%23EEF2FF' stroke='%236366F1'/>" +
  "<text x='15' y='11.5' font-family='sans-serif' font-size='9' font-weight='700' fill='%234338CA' text-anchor='middle'>Tab</text>" +
  '</svg>';

const FILLABLE_STYLE = `
[${FILLABLE_MARK}] {
  background-image: url("data:image/svg+xml,${TAB_ICON_SVG}");
  background-repeat: no-repeat;
  background-position: right 8px top 50%;
  background-size: 30px 16px;
  padding-right: 44px !important;
}
textarea[${FILLABLE_MARK}] {
  background-position: right 8px top 8px;
}
`;

/** Text that a screen reader or a mouse pointer shows on a marked box that has no title of its own. */
const FILLABLE_TITLE = 'Development: press Tab to fill in the example value';

/** Whether Tab would fill this box right now. */
function isFillableNow(box: HTMLInputElement | HTMLTextAreaElement): boolean {
  if (box.value !== '' || box.readOnly || box.disabled) return false;
  if (box instanceof HTMLInputElement && !TEXT_INPUT_TYPES.includes(box.getAttribute('type') ?? '')) return false;
  return fillValueOf(box) !== null;
}

/** Adds or removes the icon mark of one box. */
function updateMark(box: HTMLInputElement | HTMLTextAreaElement) {
  if (isFillableNow(box)) {
    if (!box.hasAttribute(FILLABLE_MARK)) {
      box.setAttribute(FILLABLE_MARK, '');
      if (!box.title) {
        box.title = FILLABLE_TITLE;
      }
    }
  } else if (box.hasAttribute(FILLABLE_MARK)) {
    box.removeAttribute(FILLABLE_MARK);
    if (box.title === FILLABLE_TITLE) {
      box.title = '';
    }
  }
}

let markScanQueued = false;

/** Marks every box on the page, at most once per frame however many changes come in. */
function queueMarkScan() {
  if (markScanQueued) return;
  markScanQueued = true;
  requestAnimationFrame(() => {
    markScanQueued = false;
    const boxes = document.querySelectorAll<HTMLInputElement | HTMLTextAreaElement>('input[placeholder], textarea[placeholder], input[data-dev-fill], textarea[data-dev-fill]');
    for (const box of boxes) {
      updateMark(box);
    }
  });
}

/** Starts listening for Tab on the whole page and shows the icon on fillable boxes (once). */
export function installTabFillPlaceholder() {
  document.addEventListener('keydown', onKeyDown, true);

  const style = document.createElement('style');
  style.setAttribute('data-dev-helper', 'tab-fill');
  style.textContent = FILLABLE_STYLE;
  document.head.appendChild(style);

  // Typing and React's re-renders change which boxes are empty; new screens add boxes
  document.addEventListener('input', queueMarkScan, true);
  // React may also empty a box without an input event (a form reset): check again whenever the focus moves
  document.addEventListener('focusin', queueMarkScan, true);
  new MutationObserver(queueMarkScan).observe(document.body, {
    childList: true,
    subtree: true,
    attributes: true,
    attributeFilter: ['placeholder', 'disabled', 'readonly', 'value', FILL_ATTRIBUTE],
  });
  queueMarkScan();
}
