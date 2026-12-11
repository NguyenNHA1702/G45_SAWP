import { SYSTEM_MESSAGES } from '../constants/messages';

// ---------------------------------------------------------------------------------------------------------------------
// Regular expressions. Each one says in words what it accepts, with examples that match and examples that do not.
// ---------------------------------------------------------------------------------------------------------------------

// Phone number: exactly 10 ASCII digits, the first one 0.
//   matches:        "0912345678"
//   does not match: "912345678" (9 digits), "1912345678" (does not start with 0), "0912 345 678" (spaces)
const PHONE_REGEX = /^0[0-9]{9}$/;

// An HTML tag: "<", then any characters except ">", then ">".
//   matches:        "<b>", "<script src=x>"
//   does not match: "a < b" (no closing ">")
const HTML_TAG_REGEX = /<[^>]*>/;

// Two or more whitespace characters in a row, or a single whitespace character that is not the ordinary space
// (a tab, a line break, a non-breaking space …).
//   matches:        "Nguyễn  Văn" (two spaces), "Nguyễn\tVăn" (tab), "Nguyễn\u00A0Văn" (non-breaking space)
//   does not match: "Nguyễn Văn An" (single ordinary spaces)
const REPEATED_OR_SPECIAL_SPACE_REGEX = /\s{2,}|[^\S ]/;

/**
 * Student code as typed: "HS" followed by 1 to 28 characters, each one an upper-case English letter (no accents), a
 * digit, "_" or "-" (the backend rule).
 *   matches:        "HS2026001", "HS-1A_02"
 *   does not match: "hs2026001" (lower case), "HS" (nothing after HS), "HS 2026" (space), "HSĐ01" (accent)
 */
export const STUDENT_CODE_REGEX = /^HS[A-Z0-9_-]{1,28}$/;
export const STUDENT_CODE_RULE = "bắt đầu bằng 'HS', 3–30 ký tự, chỉ gồm chữ in hoa không dấu, chữ số, '-' hoặc '_', không khoảng trắng";

export function containsHtmlTags(value: string): boolean {
  return value.includes('<') || value.includes('>') || HTML_TAG_REGEX.test(value);
}

// ---------------------------------------------------------------------------------------------------------------------
// OVR-16: the letters of the Vietnamese alphabet (the same list as the backend's StudentValidationHelper).
// ---------------------------------------------------------------------------------------------------------------------

// The letters that never carry a tone mark: the English alphabet (f, j, w, z included, as in names of ethnic groups)
// and the Vietnamese letters with a stroke, a breve, a circumflex or a horn.
const BASE_LETTERS = 'abcdefghijklmnopqrstuvwxyz' + 'đ' + 'ă' + 'â' + 'ê' + 'ô' + 'ơ' + 'ư';

// The twelve vowels; each one can also carry one of the five tone marks below.
const VOWELS = ['a', 'ă', 'â', 'e', 'ê', 'i', 'o', 'ô', 'ơ', 'u', 'ư', 'y'];

// The five Vietnamese tone marks as Unicode "combining" characters. A combining character is not a letter by itself:
// it is drawn on (or under) the letter just before it. "a" followed by U+0300 shows as "à" but is two characters; to
// get the single character "à" the pair is composed (NFC, see composeLetter below).
const TONE_MARKS = [
  '\u0300', // dấu huyền – combining grave accent: a → à
  '\u0301', // dấu sắc – combining acute accent:   a → á
  '\u0303', // dấu ngã – combining tilde:          a → ã
  '\u0309', // dấu hỏi – combining hook above:     a → ả
  '\u0323', // dấu nặng – combining dot below:     a → ạ
];

/** Joins a letter and its marks into one character, e.g. "ê" + dấu sắc ("ê\u0301", two characters) → "ế" (one). */
function composeLetter(letterWithMarks: string): string {
  return letterWithMarks.normalize('NFC');
}

function buildVietnameseLetters(): Set<string> {
  const letters = new Set<string>();

  for (const letter of BASE_LETTERS) {
    letters.add(letter);
    letters.add(letter.toUpperCase());
  }

  for (const vowel of VOWELS) {
    for (const toneMark of TONE_MARKS) {
      const vowelWithTone = composeLetter(vowel + toneMark); // e.g. "ơ" + dấu ngã → "ỡ"
      letters.add(vowelWithTone);
      letters.add(vowelWithTone.toUpperCase());
    }
  }

  return letters;
}

/** Every letter a person name may contain, lower and upper case, each as one composed character. */
const VIETNAMESE_LETTERS: ReadonlySet<string> = buildVietnameseLetters();

/** The first character of the name that is neither a Vietnamese letter nor a space, or null if there is none. */
function findCharacterNotAllowedInName(name: string): string | null {
  for (const character of name) {
    const isSpace = character === ' ';
    const isVietnameseLetter = VIETNAMESE_LETTERS.has(character);
    if (!isSpace && !isVietnameseLetter) {
      return character;
    }
  }
  return null;
}

/** The checks of OVR-16 (everything except letter case), on the trimmed, composed (NFC) name. */
function findNameFormatError(name: string, label: string): string | null {
  if (name === '') {
    return `Vui lòng nhập ${label.toLowerCase()}.`;
  }

  // At most 100 characters; no character minimum (the two-word rule below sets the shortest name, e.g. "Lê Y")
  if (name.length > 100) {
    return `${label} không được dài quá 100 ký tự.`;
  }

  if (containsHtmlTags(name)) {
    return `${label} không được chứa thẻ HTML.`;
  }

  if (REPEATED_OR_SPECIAL_SPACE_REGEX.test(name)) {
    return `${label} không được chứa nhiều khoảng trắng liền nhau, dấu tab hoặc xuống dòng.`;
  }

  const characterNotAllowed = findCharacterNotAllowedInName(name);
  if (characterNotAllowed !== null) {
    return `${label} chỉ được chứa chữ cái tiếng Việt và khoảng trắng, không được chứa chữ số hoặc ký tự đặc biệt (ký tự '${characterNotAllowed}' không hợp lệ).`;
  }

  // A family name and a given name at least (Civil Code art. 26); a word may be a single letter
  const words = name.split(' ');
  if (words.length < 2) {
    return `${label} phải gồm ít nhất họ và tên (ít nhất 2 từ).`;
  }

  return null;
}

/**
 * OVR-17: the name with each word's first letter in upper case and the rest in lower case, e.g.
 * "nguyễn văn AN" → "Nguyễn Văn An", "lê y" → "Lê Y" (the same as the backend's SuggestNameCapitalisation).
 * Only a suggestion: a form uses it only when the user accepts it.
 */
export function suggestNameCapitalisation(name: string): string {
  const words = name.split(' ');
  const capitalisedWords: string[] = [];
  for (const word of words) {
    const firstLetter = word.charAt(0).toUpperCase();
    const restOfWord = word.slice(1).toLowerCase();
    capitalisedWords.push(firstLetter + restOfWord);
  }
  return capitalisedWords.join(' ');
}

/**
 * OVR-17: the suggested spelling of a name whose only problem is its letter case, or null when there is nothing to
 * suggest (the name is empty, breaks another rule, or is already written correctly). Used by NameCaseHint.
 */
export function nameCapitalisationSuggestion(fullName: string): string | null {
  const name = fullName.trim().normalize('NFC');
  if (findNameFormatError(name, 'Họ và tên') !== null) {
    return null;
  }

  const suggestedName = suggestNameCapitalisation(name);
  if (suggestedName === name) {
    return null;
  }
  return suggestedName;
}

/**
 * Person name, checked as typed (only leading/trailing spaces ignored), the same rule as the backend
 * (StudentValidationHelper.ValidateFullName): OVR-16 – at most 100 characters, Vietnamese letters, at least 2 words
 * separated by single spaces; OVR-17 – each word starts with a capital letter, the rest is lower case.
 * The check reads the composed form (NFC), so a name typed with separate accent marks passes too.
 */
export function validatePersonFullName(fullName: string, label = 'Họ và tên'): string | null {
  const name = fullName.trim().normalize('NFC');

  const formatError = findNameFormatError(name, label);
  if (formatError !== null) {
    return formatError;
  }

  // OVR-17: refused with the suggested form; the name is never capitalised here (NameCaseHint offers the fix)
  const suggestedName = suggestNameCapitalisation(name);
  if (suggestedName !== name) {
    return `${label} phải viết hoa chữ cái đầu của mỗi từ (gợi ý: ${suggestedName}).`;
  }

  return null;
}

// The longest email address the backend accepts (the SMTP path limit).
const EMAIL_MAX_LENGTH = 254;

/**
 * Quick format check of an email address while the user types; the backend (EmailValidation library) has the final
 * word. The format itself is checked by the browser, with the same rule it uses for <input type="email"> (HTML
 * standard, "valid e-mail address"). That rule also accepts a domain without a dot ("an@school"), which the backend
 * refuses, so a dot after the "@" is checked here too.
 *   accepted: "an@example.com", "lan.nguyen+1@school.edu.vn"
 *   refused:  "an@school" (no dot), "an @example.com" (space), "a@b@example.com" (two @), "nguyễn@example.com" (accent)
 */
export function isEmailFormatValid(email: string): boolean {
  if (email.length > EMAIL_MAX_LENGTH) {
    return false;
  }

  const emailInput = document.createElement('input');
  emailInput.type = 'email';
  emailInput.value = email;
  const browserAcceptsFormat = emailInput.checkValidity();
  if (!browserAcceptsFormat) {
    return false;
  }

  const domain = email.substring(email.lastIndexOf('@') + 1);
  const domainHasDot = domain.includes('.');
  return domainHasDot;
}

export function validateEmailAddress(email: string, required = true): string | null {
  const trimmed = email.trim();

  if (trimmed === '') {
    if (required) {
      return 'Vui lòng nhập địa chỉ email.';
    }
    return null;
  }

  if (!isEmailFormatValid(trimmed)) {
    return 'Email không hợp lệ.';
  }

  return null;
}


export function validatePhoneNumber(phone: string): string | null {
  const trimmed = phone.trim();
  if (!trimmed) return null;
  if (!PHONE_REGEX.test(trimmed)) {
    return 'Số điện thoại không hợp lệ (cần gồm 10 chữ số và bắt đầu bằng số 0).';
  }
  return null;
}

/**
 * An optional text field (for example a staff code): empty is allowed; otherwise no HTML and at most `maxLength`
 * characters after trimming. The same rule and messages as the backend's TextValidationHelper.ValidateOptionalText.
 */
export function validateOptionalText(value: string, fieldLabel: string, maxLength: number): string | null {
  const trimmed = value.trim();
  if (!trimmed) return null;
  const label = fieldLabel.charAt(0).toUpperCase() + fieldLabel.slice(1);
  if (containsHtmlTags(trimmed)) {
    return `${label} không được chứa thẻ HTML, ký tự '<', '>' hoặc mã kịch bản.`;
  }
  if (trimmed.length > maxLength) {
    return `${label} không được vượt quá ${maxLength} ký tự.`;
  }
  return null;
}

/** OVR-54: the optional staff profile fields and their longest values (the column lengths, StaffProfileRules). */
export const STAFF_POSITION_MAX_LENGTH = 100;
export const STAFF_DEPARTMENT_MAX_LENGTH = 100;

/**
 * OVR-66 (BR-83): a staff code as typed: 3 to 30 characters, an upper-case letter A–Z first, then upper-case letters
 * A–Z, digits, "-" or "_". The same rule as the backend's StaffCodeValidation.
 * Matches: "GV001", "NV-12", "GV_TOAN_01". Does not match: "gv001" (lower case), "GV 01" (space), "001GV" (starts
 * with a digit), "GV" (too short), "GVĐ01" (accented letter).
 */
const STAFF_CODE_FORMAT = /^[A-Z][A-Z0-9_-]{2,29}$/;

/** MSG342: the staff code breaks the format. MSG343: a Teacher account without a staff code. */
const STAFF_CODE_FORMAT_MESSAGE = SYSTEM_MESSAGES.MSG342.content;
const TEACHER_STAFF_CODE_MISSING_MESSAGE = SYSTEM_MESSAGES.MSG343.content;

/**
 * OVR-66 (BR-83): a Teacher account needs a staff code; for the other roles it is optional. Any code given has the
 * fixed format. Returns the message to show, or null when the code is valid.
 */
export function validateStaffCode(staffCode: string, isTeacher: boolean): string | null {
  const trimmed = staffCode.trim();
  if (!trimmed) {
    if (isTeacher) {
      return TEACHER_STAFF_CODE_MISSING_MESSAGE;
    }
    return null;
  }
  if (!STAFF_CODE_FORMAT.test(trimmed)) {
    return STAFF_CODE_FORMAT_MESSAGE;
  }
  return null;
}

/** OVR-15: the messages of the backend (StudentValidationHelper) for a missing guardian field. */
export const GUARDIAN_NAME_MISSING = 'Vui lòng nhập Họ tên phụ huynh.';
export const GUARDIAN_ADDRESS_MISSING = 'Vui lòng nhập Địa chỉ của phụ huynh.';
export const GUARDIAN_CONTACT_MISSING = 'Vui lòng nhập SĐT hoặc Email của phụ huynh (ít nhất một).';

/**
 * Every error of the guardian fields of a form (the same checks as the backend), so they are shown together.
 * OVR-15: a guardian always has a name, an address and a phone number or an email (at least one).
 */
export function guardianFieldErrors(guardian: { fullName: string; phoneNumber: string; email: string; address: string }): string[] {
  const errors: string[] = [];
  const name = guardian.fullName.trim();
  const phone = guardian.phoneNumber.trim();
  const email = guardian.email.trim();
  const address = guardian.address.trim();

  if (name === '') {
    errors.push(GUARDIAN_NAME_MISSING);
  } else {
    const nameError = validatePersonFullName(name, 'Họ tên phụ huynh');
    if (nameError !== null) {
      errors.push(nameError);
    }
  }

  if (address === '') {
    errors.push(GUARDIAN_ADDRESS_MISSING);
  }

  if (phone === '' && email === '') {
    errors.push(GUARDIAN_CONTACT_MISSING);
  }

  if (phone !== '' && !PHONE_REGEX.test(phone)) {
    errors.push(SYSTEM_MESSAGES.MSG122.content);
  }

  if (email !== '' && !isEmailFormatValid(email)) {
    errors.push(SYSTEM_MESSAGES.MSG123.content);
  }

  return errors;
}
